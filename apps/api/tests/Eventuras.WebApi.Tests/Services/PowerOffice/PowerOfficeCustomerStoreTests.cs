#nullable enable

using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing.Customers;
using Eventuras.Services.PowerOffice;
using Xunit;

namespace Eventuras.WebApi.Tests.Services.PowerOffice;

public class PowerOfficeCustomerStoreTests
{
    private static CustomerDetails Person(string email = "kari@example.com") =>
        new("Kari Nordmann", email, null, new CustomerAddress("Storgata 1", "0155", "Oslo", "NO"),
            InvoiceDelivery.Email);

    [Fact]
    public async Task Should_Find_Organization_By_Organization_Number_Filter()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.OK,
            """[{"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","InvoiceDeliveryType":"EHF"}]""");
        var store = new PowerOfficeCustomerStore(FakePowerOffice.Client(handler));

        var found = await store.FindAsync(new CustomerDetails("Firma AS", "faktura@firma.example", "974760673",
            new CustomerAddress(null, null, null, null), InvoiceDelivery.Ehf));

        Assert.Equal("/Demo/v2/Customers?organizationNumbers=974760673", handler.ApiRequests.Single().PathAndQuery);
        Assert.Equal("10001", found!.Id);
        Assert.Equal(InvoiceDelivery.Ehf, found.Details.Delivery);
    }

    [Fact]
    public async Task Should_Find_Person_By_Email_Filter_And_Skip_Organizations()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.OK,
            """
            [
              {"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","EmailAddress":"kari@example.com"},
              {"Id":12,"Number":10002,"IsPerson":true,"FirstName":"Kari","LastName":"Nordmann","EmailAddress":"Kari@Example.com"}
            ]
            """);
        var store = new PowerOfficeCustomerStore(FakePowerOffice.Client(handler));

        var found = await store.FindAsync(Person("kari+1@example.com"));

        Assert.Equal("/Demo/v2/Customers?emailAddresses=kari%2B1%40example.com",
            handler.ApiRequests.Single().PathAndQuery);
        Assert.Null(found);
    }

    [Fact]
    public async Task Should_Return_Person_Matching_The_Email()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.OK,
            """[{"Id":12,"Number":10002,"IsPerson":true,"FirstName":"Kari","LastName":"Nordmann","EmailAddress":"Kari@Example.com"}]""");
        var store = new PowerOfficeCustomerStore(FakePowerOffice.Client(handler));

        var found = await store.FindAsync(Person());

        Assert.Equal("10002", found!.Id);
        Assert.Equal("Kari Nordmann", found.Details.Name);
    }

    [Fact]
    public async Task Should_Create_Person_Without_Empty_Fields()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.Created,
            """{"Id":12,"Number":10002,"IsPerson":true,"FirstName":"Kari","LastName":"Nordmann","EmailAddress":"kari@example.com"}""");
        var store = new PowerOfficeCustomerStore(FakePowerOffice.Client(handler));

        var created = await store.CreateAsync(Person());

        var request = handler.ApiRequests.Single();
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal("/Demo/v2/Customers", request.PathAndQuery);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.True(body.RootElement.GetProperty("IsPerson").GetBoolean());
        Assert.Equal("Kari", body.RootElement.GetProperty("FirstName").GetString());
        Assert.Equal("PdfByEmail", body.RootElement.GetProperty("InvoiceDeliveryType").GetString());
        Assert.Equal("0155", body.RootElement.GetProperty("MailAddress").GetProperty("ZipCode").GetString());
        Assert.False(body.RootElement.TryGetProperty("Name", out _));
        Assert.False(body.RootElement.TryGetProperty("OrganizationNumber", out _));
        Assert.Equal("10002", created.Id);
    }

    [Fact]
    public async Task Should_Patch_Differing_Fields_By_Customer_Id()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK,
                """[{"Id":12,"Number":10002,"IsPerson":true,"Name":"Kari Nordmann","FirstName":"Kari","LastName":"Nordmann","EmailAddress":"kari@example.com","MailAddress":{"AddressLine1":"Bryggen 2","ZipCode":"5003","City":"Bergen","CountryCode":"NO"}}]""")
            .Respond(HttpStatusCode.OK,
                """{"Id":12,"Number":10002,"IsPerson":true,"Name":"Kari Nordmann","EmailAddress":"kari@example.com","MailAddress":{"AddressLine1":"Storgata 1","ZipCode":"0155","City":"Oslo","CountryCode":"NO"}}""");
        var store = new PowerOfficeCustomerStore(FakePowerOffice.Client(handler));

        var updated = await store.UpdateAsync(new AccountingCustomer("10002", Person()), Person());

        var requests = handler.ApiRequests.ToList();
        Assert.Equal("/Demo/v2/Customers?customerNos=10002", requests[0].PathAndQuery);
        Assert.Equal(HttpMethod.Patch, requests[1].Method);
        Assert.Equal("/Demo/v2/Customers/12", requests[1].PathAndQuery);
        Assert.Equal("application/json-patch+json", requests[1].ContentType);
        Assert.Equal(
            """[{"op":"replace","path":"/MailAddress/AddressLine1","value":"Storgata 1"},{"op":"replace","path":"/MailAddress/ZipCode","value":"0155"},{"op":"replace","path":"/MailAddress/City","value":"Oslo"},{"op":"replace","path":"/MailAddress/CountryCode","value":"NO"}]""",
            requests[1].Body);
        Assert.Equal("Storgata 1", updated.Details.Address.Line1);
    }

    private static CustomerDetails Organization(string email = "faktura@firma.example") =>
        new("Firma AS", email, "974760673", new CustomerAddress(null, null, null, null), InvoiceDelivery.Ehf);

    [Fact]
    public async Task Should_Create_With_Email_Delivery_When_Ehf_Is_Rejected()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.BadRequest, """{"Title":"Aggregated (multiple) Validation Exception","Detail":"The provided organization no. 974760673 is not registered for EHF.","Status":400}""")
            .Respond(HttpStatusCode.Created,
                """{"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","InvoiceDeliveryType":"PdfByEmail"}""");
        var store = new PowerOfficeCustomerStore(FakePowerOffice.Client(handler));

        var created = await store.CreateAsync(Organization());

        Assert.True(store.EhfRejected);
        var requests = handler.ApiRequests.ToList();
        using (var first = JsonDocument.Parse(requests[0].Body!))
        {
            Assert.Equal("EHF", first.RootElement.GetProperty("InvoiceDeliveryType").GetString());
        }

        using var second = JsonDocument.Parse(requests[1].Body!);
        Assert.Equal("PdfByEmail", second.RootElement.GetProperty("InvoiceDeliveryType").GetString());
        Assert.Equal(InvoiceDelivery.Email, created.Details.Delivery);
    }

    [Fact]
    public async Task Should_Keep_Email_Delivery_And_Apply_Other_Changes_When_Ehf_Is_Rejected()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK,
                """[{"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","EmailAddress":"gammel@firma.example","InvoiceEmailAddress":"gammel@firma.example","InvoiceDeliveryType":"PdfByEmail"}]""")
            .Respond(HttpStatusCode.BadRequest, """{"Title":"Aggregated (multiple) Validation Exception","Detail":"The provided organization no. 974760673 is not registered for EHF.","Status":400}""")
            .Respond(HttpStatusCode.OK,
                """{"Id":11,"Number":10001,"Name":"Firma AS","OrganizationNumber":"974760673","EmailAddress":"faktura@firma.example","InvoiceDeliveryType":"PdfByEmail"}""");
        var store = new PowerOfficeCustomerStore(FakePowerOffice.Client(handler));

        var updated = await store.UpdateAsync(
            new AccountingCustomer("10001", Organization("gammel@firma.example") with { Delivery = InvoiceDelivery.Email }),
            Organization());

        Assert.True(store.EhfRejected);
        var requests = handler.ApiRequests.ToList();
        Assert.Contains("/InvoiceDeliveryType", requests[1].Body);
        Assert.DoesNotContain("/InvoiceDeliveryType", requests[2].Body);
        Assert.Contains("/EmailAddress", requests[2].Body);
        Assert.Equal(InvoiceDelivery.Email, updated.Details.Delivery);
    }

    [Fact]
    public async Task Should_Not_Retry_Other_Validation_Errors()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.BadRequest,
            """{"Title":"One or more validation errors occurred.","errors":{"OrganizationNumber":["Invalid organization number"]}}""");
        var store = new PowerOfficeCustomerStore(FakePowerOffice.Client(handler));

        await Assert.ThrowsAsync<PowerOfficeApiException>(() => store.CreateAsync(Organization()));
        Assert.Single(handler.ApiRequests);
        Assert.False(store.EhfRejected);
    }
}
