#nullable enable

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;
using Eventuras.Services.Organizations.Settings;
using Eventuras.Services.PowerOffice;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Tests.Services.PowerOffice;

/// <summary>
///     Runs against the PowerOffice demo client. Skipped unless PowerOffice__ApplicationKey,
///     PowerOffice__ClientKey and PowerOffice__SubscriptionKey are set. Leaves draft sales
///     orders, test customers, products and projects behind.
/// </summary>
public class PowerOfficeDemoTests
{
    private static readonly string? AppKey = Key("PowerOffice__ApplicationKey");
    private static readonly string? ClientKey = Key("PowerOffice__ClientKey");
    private static readonly string? SubscriptionKey = Key("PowerOffice__SubscriptionKey");

    // Matches names case-insensitively, like .NET configuration does.
    private static string? Key(string name) =>
        Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
            .Where(e => string.Equals((string)e.Key, name, StringComparison.OrdinalIgnoreCase))
            .Select(e => (string?)e.Value)
            .FirstOrDefault();

    // losol AS, a Peppol receiver registered in ELMA.
    private const string ElmaOrganizationNumber = "914103339";

    private static readonly PowerOfficeOptions DemoOptions = new() { Environment = PowerOfficeEnvironment.Demo };

    private static void SkipWithoutKeys()
    {
        if (string.IsNullOrWhiteSpace(AppKey) || string.IsNullOrWhiteSpace(ClientKey) ||
            string.IsNullOrWhiteSpace(SubscriptionKey))
        {
            Assert.Skip("PowerOffice demo keys are not set.");
        }
    }

    private static PowerOfficeClient CreateClient()
    {
        SkipWithoutKeys();
        return new PowerOfficeClient(new HttpClient(), DemoOptions, new PowerOfficeTokenCache(),
            new PowerOfficeCredentials(AppKey!.Trim(), ClientKey!.Trim(), SubscriptionKey!.Trim()));
    }

    private static PowerOfficeService CreateService(string? projectCodePrefix = null, bool sendInvoices = false)
    {
        SkipWithoutKeys();

        var settings = new Mock<IOrganizationSettingsAccessorService>();
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_APP_KEY")).ReturnsAsync(AppKey!);
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_CLIENT_KEY")).ReturnsAsync(ClientKey!);
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_SUBSCRIPTION_KEY"))
            .ReturnsAsync(SubscriptionKey!);
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_ENVIRONMENT")).ReturnsAsync("Demo");
        // The demo keys can read the customer ledger, so credits are told apart from payments.
        settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_READ_CUSTOMER_LEDGER"))
            .ReturnsAsync("true");
        if (projectCodePrefix != null)
        {
            settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_CREATE_PROJECTS"))
                .ReturnsAsync("true");
            settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_PROJECT_CODE_PREFIX"))
                .ReturnsAsync(projectCodePrefix);
        }

        if (sendInvoices)
        {
            settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_SEND_INVOICES"))
                .ReturnsAsync("true");
        }

        return new PowerOfficeService(
            NullLogger<PowerOfficeService>.Instance,
            settings.Object,
            new HttpClientFactory(),
            new PowerOfficeTokenCache());
    }

    private sealed class HttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private static InvoiceInfo Invoice(string name, string email, string address, string? vatNumber = null,
        IReadOnlySet<CustomerField>? update = null, bool ehf = true, string? projectCode = null) =>
        new()
        {
            ProjectCode = projectCode,
            OrderId = $"test-{Guid.NewGuid():N}"[..20],
            CustomerName = name,
            CustomerEmail = email,
            CustomerAddress = address,
            CustomerZip = "0155",
            CustomerCity = "Oslo",
            CustomerVatNumber = vatNumber,
            PaymentMethod = vatNumber != null && ehf
                ? PaymentProvider.PowerOfficeEHFInvoice
                : PaymentProvider.PowerOfficeEmailInvoice,
            CustomerFieldsToUpdate = update,
            Lines =
            [
                new InvoiceLine
                {
                    Type = InvoiceLineType.Product,
                    ProductCode = "EVENTURAS-TEST",
                    Description = "Eventuras test",
                    Quantity = 1,
                    Price = 1
                }
            ]
        };

    [Fact]
    public async Task Should_Create_Preview_And_Update_A_Person_In_The_Demo_Client()
    {
        var service = CreateService();
        var id = Guid.NewGuid().ToString("N")[..8];
        var email = $"eventuras-test-{id}@example.com";
        var name = $"Test Person {id}";

        Assert.False((await service.PreviewCustomerAsync(Invoice(name, email, "Storgata 1"))).Exists);

        var created = await service.CreateInvoiceAsync(Invoice(name, email, "Storgata 1"));
        await WaitForReplicaAsync();
        Assert.True(created.CustomerSync.Created);
        Assert.False(string.IsNullOrEmpty(created.InvoiceId));

        var preview = await service.PreviewCustomerAsync(Invoice(name, email, "Bryggen 2"));
        var address = Assert.Single(preview.Changes);
        Assert.Equal(CustomerField.Address, address.Field);
        Assert.False(address.Applied);

        // By default nothing is overwritten.
        await service.CreateInvoiceAsync(Invoice(name, email, "Bryggen 2"));
        await WaitForReplicaAsync();
        Assert.Single((await service.PreviewCustomerAsync(Invoice(name, email, "Bryggen 2"))).Changes);

        // Choosing the address overwrites it.
        var updated = await service.CreateInvoiceAsync(Invoice(name, email, "Bryggen 2",
            update: new HashSet<CustomerField> { CustomerField.Address }));
        await WaitForReplicaAsync();
        Assert.Contains(updated.CustomerSync.Changes, c => c.Field == CustomerField.Address && c.Applied);
        Assert.Empty((await service.PreviewCustomerAsync(Invoice(name, email, "Bryggen 2"))).Changes);
    }

    [Fact]
    public async Task Should_Keep_An_Organization_Unless_Fields_Are_Chosen_In_The_Demo_Client()
    {
        var service = CreateService();
        var vatNumber = RandomOrganizationNumber();
        var name = $"Test Firma {vatNumber} AS";

        await service.CreateInvoiceAsync(
            Invoice(name, "faktura@example.com", "Storgata 1", vatNumber, ehf: false));
        await WaitForReplicaAsync();

        var preview = await service.PreviewCustomerAsync(
            Invoice(name, "annen@example.com", "Bryggen 2", vatNumber, ehf: false));
        Assert.Equal([CustomerField.Email, CustomerField.Address], preview.Changes.Select(c => c.Field));
        Assert.All(preview.Changes, c => Assert.False(c.Applied));

        await service.CreateInvoiceAsync(Invoice(name, "annen@example.com", "Bryggen 2", vatNumber,
            new HashSet<CustomerField> { CustomerField.Address }, ehf: false));
        await WaitForReplicaAsync();

        var after = await service.PreviewCustomerAsync(
            Invoice(name, "annen@example.com", "Bryggen 2", vatNumber, ehf: false));
        Assert.Equal([CustomerField.Email], after.Changes.Select(c => c.Field));
    }

    [Fact]
    public async Task Should_Create_A_Draft_Sales_Order_With_A_Project_Code_In_The_Demo_Client()
    {
        var client = CreateClient();
        var service = CreateService();
        var id = Guid.NewGuid().ToString("N")[..8];
        var projectCode = $"ET{id}";
        await client.SendAsync<JsonElement>(HttpMethod.Post, "Projects",
            new { Code = projectCode, Name = $"Eventuras test {id}" });
        await WaitForReplicaAsync();

        var created = await service.CreateInvoiceAsync(Invoice($"Test Prosjekt {id}",
            $"eventuras-test-{id}@example.com", "Storgata 1", projectCode: projectCode));
        await WaitForReplicaAsync();

        var order = await client.SendAsync<PowerOfficeSalesOrder>(HttpMethod.Get, $"SalesOrders/{created.InvoiceId}");
        Assert.Equal(projectCode, order.ProjectCode);
        Assert.Equal(PowerOfficeOrderStatus.Draft, order.SalesOrderStatus);
    }

    [Fact]
    public async Task Should_Create_A_Project_For_An_Event_And_Reuse_It_In_The_Demo_Client()
    {
        var client = CreateClient();
        var id = Guid.NewGuid().ToString("N")[..8];
        var service = CreateService(projectCodePrefix: $"ET{id}-");
        var email = $"eventuras-test-{id}@example.com";

        InvoiceInfo EventInvoice()
        {
            var info = Invoice($"Test Prosjekt {id}", email, "Storgata 1");
            info.Event = new InvoiceEvent(7, $"Eventuras test {id}", new NodaTime.LocalDate(2027, 2, 3));
            return info;
        }

        var first = await service.CreateInvoiceAsync(EventInvoice());
        await WaitForReplicaAsync();

        Assert.Empty(first.Feedback);
        Assert.True(first.Project!.Created);
        Assert.Equal($"ET{id}-7", first.Project.Project.Code);
        var project = await client.FindProjectByCodeAsync($"ET{id}-7");
        Assert.Equal($"Eventuras test {id} 2027-02-03", project!.Name);
        var order = await client.SendAsync<PowerOfficeSalesOrder>(HttpMethod.Get, $"SalesOrders/{first.InvoiceId}");
        Assert.Equal($"ET{id}-7", order.ProjectCode);

        var second = await service.CreateInvoiceAsync(EventInvoice());
        Assert.False(second.Project!.Created);
        Assert.Equal($"ET{id}-7", second.Project.Project.Code);
    }

    [Fact]
    public async Task Should_Create_An_Organization_With_Email_Delivery_In_The_Demo_Client()
    {
        var client = CreateClient();
        var service = CreateService();
        var vatNumber = RandomOrganizationNumber();

        await service.CreateInvoiceAsync(Invoice($"Test Firma {vatNumber} AS", "faktura@example.com", "Storgata 1",
            vatNumber, ehf: false));
        await WaitForReplicaAsync();

        var customer = Assert.Single(await client.GetCustomersByOrganizationNumberAsync(vatNumber));
        Assert.False(customer.IsPerson);
        Assert.Equal(PowerOfficeInvoiceDeliveryType.PdfByEmail, customer.InvoiceDeliveryType);
    }

    [Fact]
    public async Task Should_Fall_Back_To_Email_For_An_Organization_Not_Registered_For_Ehf_In_The_Demo_Client()
    {
        var client = CreateClient();
        var service = CreateService();
        var vatNumber = RandomOrganizationNumber();

        var created = await service.CreateInvoiceAsync(Invoice($"Test Firma {vatNumber} AS", "faktura@example.com",
            "Storgata 1", vatNumber));
        await WaitForReplicaAsync();

        Assert.Equal(InvoiceFeedbackCodes.DeliveryFallback, Assert.Single(created.Feedback).Code);
        var customer = Assert.Single(await client.GetCustomersByOrganizationNumberAsync(vatNumber));
        Assert.Equal(PowerOfficeInvoiceDeliveryType.PdfByEmail, customer.InvoiceDeliveryType);
        Assert.False(string.IsNullOrEmpty(created.InvoiceId));
    }

    // PowerOffice only accepts EHF for numbers registered in ELMA, so this uses a real receiver.
    // The customer persists between runs; assert on delivery and the order, not on creation.
    [Fact]
    public async Task Should_Create_A_Draft_Sales_Order_For_An_Ehf_Organization_In_The_Demo_Client()
    {
        var client = CreateClient();
        var service = CreateService();

        var created = await service.CreateInvoiceAsync(Invoice("losol AS",
            "faktura@example.com", "Storgata 1", ElmaOrganizationNumber));
        await WaitForReplicaAsync();

        var customer = Assert.Single(await client.GetCustomersByOrganizationNumberAsync(ElmaOrganizationNumber));
        Assert.Equal(PowerOfficeInvoiceDeliveryType.EHF, customer.InvoiceDeliveryType);
        var order = await client.SendAsync<PowerOfficeSalesOrder>(HttpMethod.Get, $"SalesOrders/{created.InvoiceId}");
        Assert.Equal(PowerOfficeOrderStatus.Draft, order.SalesOrderStatus);
    }

    [Fact]
    public async Task Should_Create_A_Person_With_Several_Names_In_The_Demo_Client()
    {
        var client = CreateClient();
        var service = CreateService();
        var id = Guid.NewGuid().ToString("N")[..8];
        var email = $"eventuras-test-{id}@example.com";

        await service.CreateInvoiceAsync(Invoice($"Kari Anne Test {id}", email, "Storgata 1"));
        await WaitForReplicaAsync();

        var customer = Assert.Single(await client.GetCustomersByEmailAsync(email));
        Assert.True(customer.IsPerson);
        Assert.Equal("Kari Anne Test", customer.FirstName);
        Assert.Equal(id, customer.LastName);
        Assert.Empty((await service.PreviewCustomerAsync(Invoice($"Kari Anne Test {id}", email, "Storgata 1")))
            .Changes);
    }

    [Fact]
    public async Task Should_Match_An_Organization_Number_Written_With_Spaces_And_Mva_In_The_Demo_Client()
    {
        var client = CreateClient();
        var service = CreateService();
        var vatNumber = RandomOrganizationNumber();
        var written = $"NO {vatNumber[..3]} {vatNumber[3..6]} {vatNumber[6..]} MVA";
        var name = $"Test Firma {vatNumber} AS";

        var created = await service.CreateInvoiceAsync(
            Invoice(name, "faktura@example.com", "Storgata 1", written, ehf: false));
        await WaitForReplicaAsync();
        Assert.True(created.CustomerSync.Created);
        Assert.Equal(vatNumber,
            Assert.Single(await client.GetCustomersByOrganizationNumberAsync(vatNumber)).OrganizationNumber);

        var again = await service.CreateInvoiceAsync(
            Invoice(name, "faktura@example.com", "Storgata 1", written, ehf: false));
        Assert.False(again.CustomerSync.Created);
        Assert.Equal(created.CustomerSync.Customer.Id, again.CustomerSync.Customer.Id);
    }

    // Sends without delivery (PdfPrintForDownload), like the CreateAndSendInvoice flow would.
    [Fact]
    public async Task Should_Report_A_Draft_As_Not_Sent_A_Sent_Invoice_As_Unpaid_And_A_Credit_As_Credited_In_The_Demo_Client()
    {
        var client = CreateClient();
        var service = CreateService();
        var id = Guid.NewGuid().ToString("N")[..8];

        var created = await service.CreateInvoiceAsync(Invoice($"Test Betaling {id}",
            $"eventuras-test-{id}@example.com", "Storgata 1"));
        await WaitForReplicaAsync();
        var invoice = new Domain.Invoice { ExternalInvoiceId = created.InvoiceId };

        Assert.Equal(InvoicePaymentState.NotSent, (await service.GetPaymentStatusAsync(invoice)).State);

        await client.SendAsync<JsonElement>(HttpMethod.Post, $"SalesOrders/{created.InvoiceId}/CreateAndSendInvoice",
            new { DeliveryType = "PdfPrintForDownload" });

        InvoicePaymentStatus status = null!;
        for (var attempt = 0; attempt < 10; attempt++)
        {
            await WaitForReplicaAsync();
            status = await service.GetPaymentStatusAsync(invoice);
            if (status.State == InvoicePaymentState.Unpaid)
            {
                break;
            }
        }

        Assert.Equal(InvoicePaymentState.Unpaid, status.State);
        Assert.False(string.IsNullOrEmpty(status.InvoiceNo));
        Assert.True(status.OutstandingAmount > 0);
        Assert.NotNull(status.DueDate);

        // A credit note for the invoice is matched with it in the customer ledger.
        var creditNote = await client.SendAsync<PowerOfficeSalesOrder>(HttpMethod.Post, "SalesOrders/Complete",
            new
            {
                CustomerNo = long.Parse(created.CustomerSync.Customer.Id),
                SalesOrderStatus = "Draft",
                RelatedInvoiceNo = long.Parse(status.InvoiceNo!),
                SalesOrderLines = new[]
                {
                    new { LineType = "Normal", SortOrder = 0, ProductCode = "EVENTURAS-TEST", Quantity = -1m,
                        ProductUnitPrice = 1m }
                }
            });
        await WaitForReplicaAsync();
        await client.SendAsync<JsonElement>(HttpMethod.Post, $"SalesOrders/{creditNote.Id}/CreateAndSendInvoice",
            new { DeliveryType = "PdfPrintForDownload" });

        for (var attempt = 0; attempt < 10; attempt++)
        {
            await WaitForReplicaAsync();
            status = await service.GetPaymentStatusAsync(invoice);
            if (status.State == InvoicePaymentState.Credited)
            {
                break;
            }
        }

        Assert.Equal(InvoicePaymentState.Credited, status.State);
    }

    // example.com is reserved and takes no mail, so nothing reaches a real inbox.
    [Fact]
    public async Task Should_Send_An_Invoice_By_Email_When_Sending_Is_On_In_The_Demo_Client()
    {
        var service = CreateService(sendInvoices: true);
        var id = Guid.NewGuid().ToString("N")[..8];
        var info = Invoice($"Test Sending {id}", $"eventuras-test-{id}@example.com", "Storgata 1", ehf: false);

        Assert.Equal(InvoiceDelivery.Email, await service.GetDirectDeliveryAsync(info));
        var created = await service.CreateInvoiceAsync(info);

        Assert.Equal(InvoiceDelivery.Email, created.SentBy);
        var feedback = Assert.Single(created.Feedback);
        Assert.Contains(feedback.Code, new[] { InvoiceFeedbackCodes.InvoiceSent, InvoiceFeedbackCodes.InvoiceSendQueued });

        InvoicePaymentStatus status = null!;
        for (var attempt = 0; attempt < 10; attempt++)
        {
            await WaitForReplicaAsync();
            status = await service.GetPaymentStatusAsync(new Domain.Invoice { ExternalInvoiceId = created.InvoiceId });
            if (status.State == InvoicePaymentState.Unpaid)
            {
                break;
            }
        }

        Assert.Equal(InvoicePaymentState.Unpaid, status.State);
        if (feedback.Code == InvoiceFeedbackCodes.InvoiceSent)
        {
            Assert.Equal($"Invoice {status.InvoiceNo} is sent to the customer by email.", feedback.Message);
        }
    }

    // v2 reads come from a replica; PowerOffice advises waiting 1-2 s after a write.
    private static Task WaitForReplicaAsync() => Task.Delay(TimeSpan.FromSeconds(2));

    // A nine-digit number with a valid MOD11 check digit, starting with 8 or 9 like real ones.
    private static string RandomOrganizationNumber()
    {
        int[] weights = [3, 2, 7, 6, 5, 4, 3, 2];
        while (true)
        {
            var digits = new[] { Random.Shared.Next(8, 10) }
                .Concat(Enumerable.Range(0, 7).Select(_ => Random.Shared.Next(10))).ToArray();
            var remainder = 11 - digits.Select((d, i) => d * weights[i]).Sum() % 11;
            if (remainder == 10)
            {
                continue;
            }

            return string.Concat(digits) + (remainder == 11 ? 0 : remainder);
        }
    }
}
