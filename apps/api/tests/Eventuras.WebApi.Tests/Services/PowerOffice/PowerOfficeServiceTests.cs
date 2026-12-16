#nullable enable

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;
using Eventuras.Services.Organizations.Settings;
using Eventuras.Services.PowerOffice;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NodaTime;
using Xunit;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Tests.Services.PowerOffice;

public class PowerOfficeServiceTests
{
    private static PowerOfficeService Service(FakePowerOfficeHandler handler, string? subscriptionKey = "sub",
        string? defaultSalesAccount = null, string? environment = "Demo")
    {
        var settings = new Mock<IOrganizationSettingsAccessorService>();
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_APP_KEY")).ReturnsAsync("app");
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_CLIENT_KEY")).ReturnsAsync("client");
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_SUBSCRIPTION_KEY"))
            .ReturnsAsync(subscriptionKey!);
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_DEFAULT_SALES_ACCOUNT"))
            .ReturnsAsync(defaultSalesAccount!);
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_ENVIRONMENT"))
            .ReturnsAsync(environment!);

        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(PowerOfficeClient.HttpClientName)).Returns(() => new HttpClient(handler));

        return new PowerOfficeService(
            NullLogger<PowerOfficeService>.Instance,
            settings.Object,
            factory.Object,
            new PowerOfficeTokenCache());
    }

    private static InvoiceInfo Invoice() =>
        new()
        {
            OrderId = "101-102",
            OrderDate = new LocalDate(2026, 12, 1),
            CustomerName = "Firma AS",
            CustomerEmail = "faktura@firma.example",
            CustomerVatNumber = "974760673",
            CustomerInvoiceReference = "PO-7",
            ProjectCode = "P1",
            PaymentMethod = PaymentProvider.PowerOfficeEHFInvoice,
            Lines =
            [
                new InvoiceLine { Type = InvoiceLineType.Text, Description = "Deltakelse for Kari på Kurs" },
                new InvoiceLine
                {
                    ProductCode = "KURS", Description = "Kurs", Quantity = 2, Price = 1500m, SalesAccount = 3000
                },
                new InvoiceLine { ProductCode = "MAT", Description = "Lunsj", Quantity = 1, Price = 250m }
            ]
        };

    [Fact]
    public async Task Should_Create_Missing_Products_And_A_Draft_Sales_Order()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK,
                """[{"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","InvoiceEmailAddress":"faktura@firma.example","InvoiceDeliveryType":"EHF"}]""")
            .Respond(HttpStatusCode.OK, """[{"Id":1,"Code":"KURS","Name":"Kurs"}]""")
            .Respond(HttpStatusCode.OK, "[]")
            .Respond(HttpStatusCode.OK, """{"Id":2,"Code":"MAT","Name":"Lunsj"}""")
            .Respond(HttpStatusCode.Created,
                """{"Id":"0193f5a2-7b1c-7000-8000-000000000001","SalesOrderNo":5,"CustomerNo":10001}""");

        var result = await Service(handler, defaultSalesAccount: "3200").CreateInvoiceAsync(Invoice());

        Assert.Equal("0193f5a2-7b1c-7000-8000-000000000001", result.InvoiceId);
        Assert.False(result.CustomerSync.Created);

        var requests = handler.ApiRequests.ToList();
        Assert.Equal("/Demo/v2/Products?codes=KURS", requests[1].PathAndQuery);
        Assert.Equal("/Demo/v2/Products?codes=MAT", requests[2].PathAndQuery);
        Assert.Equal(HttpMethod.Post, requests[3].Method);
        using (var product = JsonDocument.Parse(requests[3].Body!))
        {
            Assert.Equal("MAT", product.RootElement.GetProperty("Code").GetString());
            Assert.Equal(3200, product.RootElement.GetProperty("StandardSalesAccount").GetInt64());
        }

        Assert.Equal("/Demo/v2/SalesOrders/Complete", requests[4].PathAndQuery);
        using var order = JsonDocument.Parse(requests[4].Body!);
        var root = order.RootElement;
        Assert.Equal(10001, root.GetProperty("CustomerNo").GetInt64());
        Assert.Equal("Draft", root.GetProperty("SalesOrderStatus").GetString());
        Assert.Equal("2026-12-01", root.GetProperty("SalesOrderDate").GetString());
        Assert.Equal("101-102", root.GetProperty("ContractNo").GetString());
        Assert.Equal("PO-7", root.GetProperty("CustomerReference").GetString());
        Assert.Equal("P1", root.GetProperty("ProjectCode").GetString());

        var lines = root.GetProperty("SalesOrderLines").EnumerateArray().ToList();
        Assert.Equal(["Text", "Normal", "Normal"], lines.Select(l => l.GetProperty("LineType").GetString()));
        Assert.Equal([0, 1, 2], lines.Select(l => l.GetProperty("SortOrder").GetInt32()));
        Assert.False(lines[0].TryGetProperty("ProductCode", out _));
        Assert.Equal("KURS", lines[1].GetProperty("ProductCode").GetString());
        Assert.Equal(2, lines[1].GetProperty("Quantity").GetDecimal());
        Assert.Equal(1500m, lines[1].GetProperty("ProductUnitPrice").GetDecimal());
    }

    [Fact]
    public async Task Should_Require_Subscription_Key()
    {
        var ex = await Assert.ThrowsAsync<InvoicingException>(() =>
            Service(new FakePowerOfficeHandler(), subscriptionKey: null).PreviewCustomerAsync(Invoice()));

        Assert.Contains("POWER_OFFICE_SUBSCRIPTION_KEY", ex.Message);
    }

    [Fact]
    public async Task Should_Surface_PowerOffice_Validation_Errors()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.BadRequest,
            """{"Title":"One or more validation errors occurred.","Status":400,"errors":{"OrganizationNumber":["Invalid organization number"]}}""");

        var ex = await Assert.ThrowsAsync<PowerOfficeApiException>(() =>
            Service(handler).CreateInvoiceAsync(Invoice()));

        Assert.Contains("Invalid organization number", ex.Message);
    }

    [Fact]
    public async Task Should_Report_A_Delivery_Fallback_When_Ehf_Is_Rejected()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(_ => new HttpResponseMessage(HttpStatusCode.NoContent))
            .Respond(HttpStatusCode.BadRequest, """{"Title":"Aggregated (multiple) Validation Exception","Detail":"The provided organization no. 974760673 is not registered for EHF.","Status":400}""")
            .Respond(HttpStatusCode.Created,
                """{"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","InvoiceDeliveryType":"PdfByEmail"}""")
            .Respond(HttpStatusCode.OK, """[{"Id":1,"Code":"KURS","Name":"Kurs"}]""")
            .Respond(HttpStatusCode.OK, """[{"Id":2,"Code":"MAT","Name":"Lunsj"}]""")
            .Respond(HttpStatusCode.Created,
                """{"Id":"0193f5a2-7b1c-7000-8000-000000000001","SalesOrderNo":5,"CustomerNo":10001}""");

        var result = await Service(handler).CreateInvoiceAsync(Invoice());

        var feedback = Assert.Single(result.Feedback);
        Assert.Equal(InvoiceFeedbackCodes.DeliveryFallback, feedback.Code);
        Assert.Equal(InvoiceFeedbackSeverity.Warning, feedback.Severity);
        Assert.Contains("974760673", feedback.Message);
        Assert.Equal("0193f5a2-7b1c-7000-8000-000000000001", result.InvoiceId);
    }

    [Fact]
    public async Task Should_Report_No_Feedback_When_Ehf_Is_Accepted()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK,
                """[{"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","InvoiceEmailAddress":"faktura@firma.example","InvoiceDeliveryType":"EHF"}]""")
            .Respond(HttpStatusCode.OK, """[{"Id":1,"Code":"KURS","Name":"Kurs"}]""")
            .Respond(HttpStatusCode.OK, """[{"Id":2,"Code":"MAT","Name":"Lunsj"}]""")
            .Respond(HttpStatusCode.Created, """{"Id":"0193f5a2-7b1c-7000-8000-000000000001","SalesOrderNo":5}""");

        var result = await Service(handler).CreateInvoiceAsync(Invoice());

        Assert.Empty(result.Feedback);
    }

    [Theory]
    [InlineData("Demo", "/Demo/v2/")]
    [InlineData("demo", "/Demo/v2/")]
    [InlineData("Production", "/v2/")]
    public async Task Should_Call_The_Environment_From_The_Organization_Setting(string? environment, string path)
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.NoContent, "");

        await Service(handler, environment: environment).PreviewCustomerAsync(Invoice());

        var api = Assert.Single(handler.ApiRequests);
        Assert.StartsWith(path, api.Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal(path == "/Demo/v2/", handler.Requests.All(r => r.Uri.AbsolutePath.StartsWith("/Demo/")));
    }

    [Theory]
    [InlineData("Prod")]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task Should_Refuse_A_Missing_Or_Unknown_Environment(string? environment)
    {
        var handler = new FakePowerOfficeHandler();

        var ex = await Assert.ThrowsAsync<InvoicingException>(() =>
            Service(handler, environment: environment).PreviewCustomerAsync(Invoice()));

        Assert.Contains("POWER_OFFICE_ENVIRONMENT", ex.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Should_Note_On_The_Sales_Order_Who_Changed_The_Customer()
    {
        const string customer =
            """[{"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","InvoiceDeliveryType":"EHF"}]""";
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK, customer)
            .Respond(HttpStatusCode.OK, customer)
            .Respond(HttpStatusCode.OK, customer.Trim('[', ']'))
            .Respond(HttpStatusCode.OK, """[{"Id":1,"Code":"KURS","Name":"Kurs"}]""")
            .Respond(HttpStatusCode.OK, """[{"Id":2,"Code":"MAT","Name":"Lunsj"}]""")
            .Respond(HttpStatusCode.Created,
                """{"Id":"0193f5a2-7b1c-7000-8000-000000000001","SalesOrderNo":5,"CustomerNo":10001}""")
            .Respond(HttpStatusCode.Created, """{"Id":3}""");

        var info = Invoice();
        info.InvoicedBy = "Ola Admin";
        var result = await Service(handler).CreateInvoiceAsync(info);

        Assert.Contains(result.CustomerSync.Changes, c => c.Field == CustomerField.Email && c.Applied);
        var note = Assert.Single(handler.ApiRequests,
            r => r.Uri.AbsolutePath.EndsWith("/SalesOrders/0193f5a2-7b1c-7000-8000-000000000001/Notes"));
        var text = JsonDocument.Parse(note.Body!).RootElement.GetProperty("NoteText").GetString();
        Assert.StartsWith("Kundeopplysninger oppdatert fra Eventuras av Ola Admin:", text);
        Assert.Contains("E-post: (tom) → faktura@firma.example", text);
    }

    [Fact]
    public async Task Should_Not_Note_Anything_When_The_Customer_Is_Unchanged()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK,
                """[{"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","InvoiceEmailAddress":"faktura@firma.example","InvoiceDeliveryType":"EHF"}]""")
            .Respond(HttpStatusCode.OK, """[{"Id":1,"Code":"KURS","Name":"Kurs"}]""")
            .Respond(HttpStatusCode.OK, """[{"Id":2,"Code":"MAT","Name":"Lunsj"}]""")
            .Respond(HttpStatusCode.Created,
                """{"Id":"0193f5a2-7b1c-7000-8000-000000000001","SalesOrderNo":5,"CustomerNo":10001}""");

        await Service(handler).CreateInvoiceAsync(Invoice());

        Assert.DoesNotContain(handler.ApiRequests, r => r.Uri.AbsolutePath.EndsWith("/Notes"));
    }
}
