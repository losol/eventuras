#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.BusinessEvents;
using Eventuras.Services.Invoicing;
using Eventuras.Services.Invoicing.Projects;
using Eventuras.Services.Orders;
using Eventuras.Services.Registrations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NodaTime;
using Xunit;

namespace Eventuras.Services.Tests.Invoicing;

public class InvoicingServiceProjectTests
{
    [Fact]
    public async Task Should_Save_A_Created_Project_Code_On_The_Event()
    {
        var (events, eventInfo, db) = await RunAsync(new ProjectSyncResult(new AccountingProject("EV-1", "Kurs"), true));
        await using var _ = db;

        Assert.Equal("EV-1", (await db.EventInfos.SingleAsync()).ProjectCode);
        var recorded = Assert.Single(events, e => e.Type.StartsWith("invoice.project."));
        Assert.Equal("invoice.project.created", recorded.Type);
        Assert.Equal("Project EV-1 created in the accounting system", recorded.Message);
        Assert.Equal(BusinessEventSubjects.ForEvent(eventInfo.Uuid), recorded.Subject);
    }

    [Fact]
    public async Task Should_Save_A_Reused_Project_Code_On_The_Event()
    {
        var (events, _, db) = await RunAsync(new ProjectSyncResult(new AccountingProject("EV-1", "Kurs"), false));
        await using var _db = db;

        Assert.Equal("EV-1", (await db.EventInfos.SingleAsync()).ProjectCode);
        Assert.Equal("invoice.project.linked", Assert.Single(events, e => e.Type.StartsWith("invoice.project.")).Type);
    }

    [Fact]
    public async Task Should_Keep_A_Project_Code_Set_On_The_Event()
    {
        var (events, _, db) = await RunAsync(new ProjectSyncResult(new AccountingProject("EV-1", "Kurs"), true),
            existingCode: "P1");
        await using var _db = db;

        Assert.Equal("P1", (await db.EventInfos.SingleAsync()).ProjectCode);
        Assert.DoesNotContain(events, e => e.Type.StartsWith("invoice.project."));
    }

    [Fact]
    public async Task Should_Leave_The_Event_Alone_When_The_Provider_Set_Up_No_Project()
    {
        var (events, _, db) = await RunAsync(null);
        await using var _db = db;

        Assert.Null((await db.EventInfos.SingleAsync()).ProjectCode);
        Assert.DoesNotContain(events, e => e.Type.StartsWith("invoice.project."));
    }

    [Fact]
    public void Should_Describe_The_Event_Only_When_All_Orders_Share_It()
    {
        var kurs = new EventInfo { EventInfoId = 1, Title = "Kurs", DateStart = new LocalDate(2027, 2, 3) };
        var other = new EventInfo { EventInfoId = 2, Title = "Annet" };

        Assert.Equal(new InvoiceEvent(1, "Kurs", new LocalDate(2027, 2, 3)),
            InvoiceInfo.CreateFromOrderList([Order(kurs, 1), Order(kurs, 2)]).Event);
        Assert.Null(InvoiceInfo.CreateFromOrderList([Order(kurs, 1), Order(other, 2)]).Event);
    }

    private static Order Order(EventInfo eventInfo, int id) =>
        new()
        {
            OrderId = id,
            Registration = new Registration
            {
                EventInfo = eventInfo,
                User = new ApplicationUser { Email = "user@example.com", GivenName = "Kari" }
            },
            OrderLines = [new OrderLine { ProductName = "Kurs", Quantity = 1 }]
        };

    private static async Task<(List<(BusinessEventSubject Subject, string Type, string Message)> Events,
        EventInfo EventInfo, ApplicationDbContext Db)> RunAsync(ProjectSyncResult? project, string? existingCode = null)
    {
        var events = new List<(BusinessEventSubject Subject, string Type, string Message)>();
        var businessEvents = new Mock<IBusinessEventService>();
        businessEvents
            .Setup(b => b.AddEvent(It.IsAny<BusinessEventSubject>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<Guid?>(), It.IsAny<Guid?>(), It.IsAny<object?>()))
            .Callback<BusinessEventSubject, string, string, Guid?, Guid?, object?>(
                (subject, type, message, _, _, _) => events.Add((subject, type, message)));

        var provider = new Mock<IInvoicingProvider>();
        provider.Setup(p => p.AcceptPaymentProvider(It.IsAny<PaymentMethod.PaymentProvider>())).Returns(true);
        provider.Setup(p => p.CreateInvoiceAsync(It.IsAny<InvoiceInfo>()))
            .ReturnsAsync(() => new InvoiceResult("INV-1") { Project = project! });

        var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

        var service = new InvoicingService(
            [provider.Object],
            Mock.Of<IOrderAccessControlService>(),
            businessEvents.Object,
            Mock.Of<IRegistrationRetrievalService>(),
            Mock.Of<IHttpContextAccessor>(),
            NullLogger<InvoicingService>.Instance,
            db);

        var eventInfo = new EventInfo { Title = "Kurs", Slug = "kurs", ProjectCode = existingCode! };
        var order = new Order
        {
            Registration = new Registration
            {
                EventInfo = eventInfo,
                User = new ApplicationUser { Email = "user@example.com", NormalizedEmail = "USER@EXAMPLE.COM" }
            },
            OrderLines = [new OrderLine()],
            Status = Domain.Order.OrderStatus.Verified
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        await service.CreateInvoiceAsync([order], new InvoiceInfo
        {
            PaymentMethod = PaymentMethod.PaymentProvider.PowerOfficeEHFInvoice,
            Event = new InvoiceEvent(eventInfo.EventInfoId, eventInfo.Title, null)
        });

        return (events, eventInfo, db);
    }
}
