#nullable enable

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Organizations.Settings;
using Eventuras.Services.PowerOffice;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NodaTime;
using Xunit;

namespace Eventuras.WebApi.Tests.Services.PowerOffice;

public class PowerOfficePaymentStatusTests
{
    private const string SalesOrderId = "e0003405-f4be-409e-a96c-011d07eb58bf";

    private static PowerOfficeOutgoingInvoice Outgoing(decimal? balance, string voucherType = "OutgoingInvoice",
        bool reversed = false) =>
        new()
        {
            Id = Guid.Parse(SalesOrderId),
            InvoiceNo = 10003,
            OrderNo = 27,
            Balance = balance,
            TotalAmount = 1250m,
            DueDate = "2027-01-01",
            IsReversed = reversed,
            VoucherType = voucherType
        };

    [Fact]
    public void Should_Be_Not_Sent_For_A_Draft()
    {
        var status = PowerOfficePaymentStatusMapper.Map(null,
            new PowerOfficeSentState { Id = Guid.Parse(SalesOrderId), IsInvoiceBeingProcessed = false });

        Assert.Equal(new InvoicePaymentStatus(InvoicePaymentState.NotSent), status);
    }

    [Fact]
    public void Should_Be_Not_Sent_While_The_Invoice_Is_Being_Sent()
    {
        var status = PowerOfficePaymentStatusMapper.Map(null,
            new PowerOfficeSentState { IsInvoiceBeingProcessed = true });

        Assert.Equal(InvoicePaymentState.NotSent, status.State);
    }

    [Fact]
    public void Should_Be_Unpaid_With_Balance_And_Due_Date_When_The_Invoice_Has_A_Balance()
    {
        var status = PowerOfficePaymentStatusMapper.Map(Outgoing(1250m), null);

        Assert.Equal(new InvoicePaymentStatus(InvoicePaymentState.Unpaid, "10003", 1250m,
            new LocalDate(2027, 1, 1)), status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    public void Should_Be_Paid_When_Nothing_Is_Outstanding(decimal balance)
    {
        var status = PowerOfficePaymentStatusMapper.Map(Outgoing(balance), null);

        Assert.Equal(InvoicePaymentState.Paid, status.State);
        Assert.Equal("10003", status.InvoiceNo);
        Assert.Equal(balance, status.OutstandingAmount);
    }

    [Fact]
    public void Should_Be_Unknown_When_PowerOffice_Has_No_Sales_Order()
    {
        var status = PowerOfficePaymentStatusMapper.Map(null, null);

        Assert.Equal(InvoicePaymentState.Unknown, status.State);
        Assert.Contains("no sales order", status.Message);
    }

    [Fact]
    public void Should_Be_Unknown_When_Sending_Failed()
    {
        var status = PowerOfficePaymentStatusMapper.Map(null,
            new PowerOfficeSentState { LastErrorMessage = "EHF rejected" });

        Assert.Equal(InvoicePaymentState.Unknown, status.State);
        Assert.Contains("EHF rejected", status.Message);
    }

    [Fact]
    public void Should_Be_Unknown_When_Sent_But_The_Invoice_Is_Not_Readable_Yet()
    {
        var status = PowerOfficePaymentStatusMapper.Map(null,
            new PowerOfficeSentState
            {
                InvoiceNo = 10003,
                IsInvoiceBeingProcessed = false,
                SentDateTimeOffset = DateTimeOffset.UtcNow
            });

        Assert.Equal(InvoicePaymentState.Unknown, status.State);
        Assert.Equal("10003", status.InvoiceNo);
    }

    [Fact]
    public void Should_Be_Unknown_For_A_Credit_Note_Or_A_Reversed_Invoice()
    {
        Assert.Equal(InvoicePaymentState.Unknown,
            PowerOfficePaymentStatusMapper.Map(Outgoing(0m, "OutgoingCreditNote"), null).State);
        Assert.Equal(InvoicePaymentState.Unknown,
            PowerOfficePaymentStatusMapper.Map(Outgoing(0m, reversed: true), null).State);
        Assert.Equal(InvoicePaymentState.Unknown, PowerOfficePaymentStatusMapper.Map(Outgoing(null), null).State);
    }

    private static PowerOfficeService Service(FakePowerOfficeHandler handler)
    {
        var settings = new Mock<IOrganizationSettingsAccessorService>();
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_APP_KEY")).ReturnsAsync("app");
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_CLIENT_KEY")).ReturnsAsync("client");
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_SUBSCRIPTION_KEY")).ReturnsAsync("sub");
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_ENVIRONMENT")).ReturnsAsync("Demo");
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(PowerOfficeClient.HttpClientName)).Returns(() => new HttpClient(handler));
        return new PowerOfficeService(NullLogger<PowerOfficeService>.Instance, settings.Object, factory.Object,
            new PowerOfficeTokenCache());
    }

    [Fact]
    public async Task Should_Read_The_Outgoing_Invoice_By_The_Sales_Order_Id()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.OK,
            $$"""[{"Id":"{{SalesOrderId}}","InvoiceNo":10003,"OrderNo":27,"Balance":0.0,"DueDate":"2027-01-01","IsReversed":false,"VoucherType":"OutgoingInvoice"}]""");

        var status = await Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId });

        Assert.Equal(InvoicePaymentState.Paid, status.State);
        Assert.Equal([$"/Demo/v2/OutgoingInvoices?invoiceIds={SalesOrderId}"],
            handler.ApiRequests.Select(r => r.PathAndQuery));
    }

    [Fact]
    public async Task Should_Ask_For_The_Sent_State_When_No_Invoice_Is_Sent()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.NoContent, "")
            .Respond(HttpStatusCode.OK,
                $$"""[{"Id":"{{SalesOrderId}}","InvoiceNo":null,"IsInvoiceBeingProcessed":false,"SentDateTimeOffset":null}]""");

        var status = await Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId });

        Assert.Equal(InvoicePaymentState.NotSent, status.State);
        Assert.Equal($"/Demo/v2/SalesOrders/SentState?id={SalesOrderId}", handler.ApiRequests.Last().PathAndQuery);
    }

    [Fact]
    public async Task Should_Be_Unknown_When_PowerOffice_Does_Not_Know_The_Sales_Order()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.NoContent, "")
            .Respond(HttpStatusCode.NotFound, """{"title":"Object not found","status":404}""");

        var status = await Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId });

        Assert.Equal(InvoicePaymentState.Unknown, status.State);
    }

    [Fact]
    public async Task Should_Be_Unknown_Without_Calling_PowerOffice_When_The_Id_Is_Not_A_Sales_Order_Id()
    {
        var handler = new FakePowerOfficeHandler();

        var status = await Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = "12345" });

        Assert.Equal(InvoicePaymentState.Unknown, status.State);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Should_Throw_When_PowerOffice_Fails()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.Forbidden, "{}");

        await Assert.ThrowsAsync<PowerOfficeApiException>(() =>
            Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId }));
    }
}
