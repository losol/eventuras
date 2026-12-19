#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.BusinessEvents;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Customers;
using Eventuras.Services.Orders;
using Eventuras.Services.Registrations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace Eventuras.Services.Tests.Invoicing;

public class InvoicingServiceCustomerSyncTests
{
    private static readonly CustomerDetails Payer =
        new("Firma AS", "post@firma.example", "974760673",
            new CustomerAddress("Storgata 1", "0155", "Oslo", "NO"), InvoiceDelivery.Ehf);

    [Fact]
    public async Task Should_Record_Updated_And_Kept_Fields_Without_Personal_Data()
    {
        var sync = new CustomerSyncResult(new AccountingCustomer("10001", Payer), false,
        [
            new CustomerFieldChange(CustomerField.Email, "a", "b", true),
            new CustomerFieldChange(CustomerField.Address, "a", "b", false),
            new CustomerFieldChange(CustomerField.Delivery, "Email", "Ehf", false)
        ]);

        var events = await InvoiceAsync(sync);

        var updated = Assert.Single(events, e => e.Type == "invoice.customer.updated");
        Assert.Equal("Customer updated in the accounting system: email", updated.Message);
        var mismatch = Assert.Single(events, e => e.Type == "invoice.customer.mismatch");
        Assert.EndsWith("not updated: address, delivery", mismatch.Message);
        Assert.DoesNotContain(events, e => e.Message.Contains("firma.example") || e.Message.Contains("Storgata"));
    }

    [Fact]
    public async Task Should_Record_A_Created_Customer()
    {
        var events = await InvoiceAsync(new CustomerSyncResult(new AccountingCustomer("10002", Payer), true, []));

        Assert.Contains(events, e => e.Type == "invoice.customer.created");
        Assert.DoesNotContain(events, e => e.Type is "invoice.customer.updated" or "invoice.customer.mismatch");
    }

    [Fact]
    public async Task Should_Record_No_Customer_Events_When_The_Provider_Keeps_No_Customer()
    {
        var events = await InvoiceAsync(null);

        Assert.DoesNotContain(events, e => e.Type.StartsWith("invoice.customer."));
    }

    [Fact]
    public async Task Should_Return_And_Record_Provider_Feedback()
    {
        var feedback = new InvoiceFeedback(InvoiceFeedbackCodes.DeliveryFallback, InvoiceFeedbackSeverity.Warning,
            "Sent by email");

        var (events, created) = await RunAsync(null, feedback);

        Assert.Equal(feedback, Assert.Single(created.Feedback));
        var recorded = Assert.Single(events, e => e.Type == "invoice.customer.delivery.fallback");
        Assert.Equal("Sent by email Reference: corr-1", recorded.Message);
    }

    [Fact]
    public async Task Should_Keep_The_Detail_Out_Of_The_Audit_Log()
    {
        var feedback = new InvoiceFeedback(InvoiceFeedbackCodes.InvoiceSendFailed, InvoiceFeedbackSeverity.Warning,
            "The invoice could not be sent by EHF.", "Receiver not found");

        var (events, created) = await RunAsync(null, feedback);

        Assert.Equal("Receiver not found", Assert.Single(created.Feedback).Detail);
        var recorded = Assert.Single(events, e => e.Type == "invoice.send.failed");
        Assert.Equal("The invoice could not be sent by EHF. Reference: corr-1", recorded.Message);
    }

    [Fact]
    public async Task Should_Keep_The_Orders_Invoiced_And_Record_A_Failed_Send()
    {
        var feedback = new InvoiceFeedback(InvoiceFeedbackCodes.InvoiceSendFailed, InvoiceFeedbackSeverity.Warning,
            "The invoice could not be sent by EHF");

        var (events, created) = await RunAsync(null, feedback);

        Assert.Equal("INV-1", created.Invoice.ExternalInvoiceId);
        Assert.All(created.Invoice.Orders, o => Assert.Equal(Order.OrderStatus.Invoiced, o.Status));
        Assert.Contains(events, e => e.Type == "invoice.send.failed");
        Assert.DoesNotContain(events, e => e.Type.StartsWith("invoice.invoice."));
    }

    private static async Task<List<(string Type, string Message)>> InvoiceAsync(CustomerSyncResult? sync) =>
        (await RunAsync(sync)).Events;

    private static async Task<(List<(string Type, string Message)> Events, InvoiceCreated Created)> RunAsync(
        CustomerSyncResult? sync, params InvoiceFeedback[] feedback)
    {
        var events = new List<(string Type, string Message)>();
        var businessEvents = new Mock<IBusinessEventService>();
        businessEvents
            .Setup(b => b.AddEvent(It.IsAny<BusinessEventSubject>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<object?>()))
            .Callback<BusinessEventSubject, string, string, Guid?, Guid?, object?>(
                (_, type, message, _, _, _) => events.Add((type, message)));

        var provider = new Mock<IInvoicingProvider>();
        provider.Setup(p => p.AcceptPaymentProvider(It.IsAny<PaymentMethod.PaymentProvider>())).Returns(true);
        provider.Setup(p => p.CreateInvoiceAsync(It.IsAny<InvoiceInfo>()))
            .ReturnsAsync(() =>
            {
                var result = new InvoiceResult("INV-1") { CustomerSync = sync! };
                result.Feedback.AddRange(feedback);
                return result;
            });

        await using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        var service = new InvoicingService(
            [provider.Object],
            Mock.Of<IOrderAccessControlService>(),
            businessEvents.Object,
            Mock.Of<IRegistrationRetrievalService>(),
            Mock.Of<IHttpContextAccessor>(a => a.HttpContext == new DefaultHttpContext { TraceIdentifier = "corr-1" }),
            NullLogger<InvoicingService>.Instance,
            db);

        var order = new Order
        {
            Registration = new Registration { EventInfo = new EventInfo { Title = "Kurs", Slug = "kurs" }, User = new ApplicationUser { Email = "user@example.com", NormalizedEmail = "USER@EXAMPLE.COM" } },
            OrderLines = [new OrderLine()]
        };
        order.Status = Order.OrderStatus.Verified;
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        var created = await service.CreateInvoiceAsync([order],
            new InvoiceInfo { PaymentMethod = PaymentMethod.PaymentProvider.PowerOfficeEHFInvoice });

        return (events, created);
    }
}
