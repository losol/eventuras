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
    public void Should_Be_Unknown_For_A_Credit_Note_Or_A_Missing_Balance()
    {
        Assert.Equal(InvoicePaymentState.Unknown,
            PowerOfficePaymentStatusMapper.Map(Outgoing(0m, "OutgoingCreditNote"), null).State);
        Assert.Equal(InvoicePaymentState.Unknown, PowerOfficePaymentStatusMapper.Map(Outgoing(null), null).State);
    }

    [Fact]
    public void Should_Be_Reversed_When_The_Invoice_Is_Reversed()
    {
        var invoice = Outgoing(0m, reversed: true);
        invoice.MatchId = 7;

        Assert.Equal(InvoicePaymentState.Reversed, PowerOfficePaymentStatusMapper.Map(invoice, null).State);
        Assert.False(PowerOfficePaymentStatusMapper.NeedsMatch(invoice));
    }

    private static PowerOfficeOutgoingInvoice Matched(decimal balance = 0m)
    {
        var invoice = Outgoing(balance);
        invoice.MatchId = 12898131;
        return invoice;
    }

    private static PowerOfficeLedgerEntry Entry(string voucherType, decimal amount, bool writeOff = false) =>
        new()
        {
            Id = Random.Shared.Next(),
            Amount = amount,
            VoucherId = Guid.NewGuid(),
            VoucherType = voucherType,
            IsWriteOff = writeOff
        };

    private static PowerOfficeLedgerEntry Own() =>
        new() { Id = 1, Amount = 1250m, VoucherId = Guid.Parse(SalesOrderId), VoucherType = "OutgoingInvoice" };

    private static InvoicePaymentState Settled(params PowerOfficeLedgerEntry[] others) =>
        PowerOfficePaymentStatusMapper.Map(Matched(), null, [Own(), .. others]).State;

    [Fact]
    public void Should_Be_Credited_When_Matched_Only_With_Credit_Notes()
    {
        Assert.Equal(InvoicePaymentState.Credited, Settled(Entry("OutgoingCreditNote", -1250m)));
        Assert.Equal(InvoicePaymentState.Credited,
            Settled(Entry("OutgoingCreditNote", -1000m), Entry("OutgoingCreditNote", -250m)));
    }

    [Fact]
    public void Should_Be_Written_Off_When_Matched_Only_With_Write_Offs()
    {
        Assert.Equal(InvoicePaymentState.WrittenOff, Settled(Entry("ManualJournal", -1250m, writeOff: true)));
    }

    [Fact]
    public void Should_Be_Reversed_When_Matched_With_A_Reversal()
    {
        Assert.Equal(InvoicePaymentState.Reversed, Settled(Entry("ReversalVoucher", -1250m)));
    }

    [Theory]
    [InlineData("IncomingOcrGiro")]
    [InlineData("IncomingBankRemittance")]
    [InlineData("BankJournal")]
    [InlineData("CashJournal")]
    [InlineData("ManualJournal")]
    public void Should_Be_Paid_When_Matched_With_A_Payment(string voucherType)
    {
        Assert.Equal(InvoicePaymentState.Paid, Settled(Entry(voucherType, -1250m)));
    }

    [Fact]
    public void Should_Be_Paid_When_Partly_Credited_Or_Written_Off_And_Paid()
    {
        Assert.Equal(InvoicePaymentState.Paid,
            Settled(Entry("OutgoingCreditNote", -250m), Entry("IncomingOcrGiro", -1000m)));
        Assert.Equal(InvoicePaymentState.Paid,
            Settled(Entry("BankJournal", -1200m), Entry("ManualJournal", -50m, writeOff: true)));
    }

    [Fact]
    public void Should_Be_Unknown_For_A_Mix_Without_A_Payment_Or_An_Empty_Match()
    {
        Assert.Equal(InvoicePaymentState.Unknown,
            Settled(Entry("OutgoingCreditNote", -250m), Entry("ManualJournal", -1000m, writeOff: true)));
        Assert.Equal(InvoicePaymentState.Unknown, Settled());
    }

    [Fact]
    public void Should_Be_Paid_When_Settled_Without_A_Match()
    {
        var invoice = Outgoing(0m);

        Assert.False(PowerOfficePaymentStatusMapper.NeedsMatch(invoice));
        Assert.Equal(InvoicePaymentState.Paid, PowerOfficePaymentStatusMapper.Map(invoice, null).State);
    }

    [Fact]
    public void Should_Be_Settled_When_The_Match_Is_Unreadable()
    {
        var status = PowerOfficePaymentStatusMapper.Map(Matched(), null, matchUnreadable: true);

        Assert.Equal(InvoicePaymentState.Settled, status.State);
        Assert.Equal("10003", status.InvoiceNo);
        Assert.Equal(0m, status.OutstandingAmount);
        Assert.Null(status.Message);
    }

    [Fact]
    public void Should_Only_Need_The_Match_For_A_Settled_Invoice()
    {
        Assert.True(PowerOfficePaymentStatusMapper.NeedsMatch(Matched()));
        Assert.False(PowerOfficePaymentStatusMapper.NeedsMatch(Matched(balance: 250m)));
    }

    private const string SettledWithMatch =
        $$"""[{"Id":"{{SalesOrderId}}","InvoiceNo":10003,"Balance":0.0,"MatchId":12898131,"IsReversed":false,"VoucherType":"OutgoingInvoice"}]""";

    private static PowerOfficeService Service(FakePowerOfficeHandler handler, bool readCustomerLedger = true)
    {
        var settings = new Mock<IOrganizationSettingsAccessorService>();
        if (readCustomerLedger)
        {
            settings.Setup(s => s.GetOrganizationSettingByNameAsync("POWER_OFFICE_READ_CUSTOMER_LEDGER"))
                .ReturnsAsync("true");
        }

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
    public async Task Should_Read_The_Match_For_A_Settled_Invoice()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK, SettledWithMatch)
            .Respond(HttpStatusCode.OK,
                $$"""[{"Id":1,"Amount":1.0,"VoucherId":"{{SalesOrderId}}","VoucherType":"OutgoingInvoice","IsWriteOff":false},{"Id":2,"Amount":-1.0,"VoucherId":"6684e62d-19ac-4adb-b66f-b50bbd4733f6","VoucherType":"OutgoingCreditNote","IsWriteOff":false}]""");

        var status = await Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId });

        Assert.Equal(InvoicePaymentState.Credited, status.State);
        Assert.Equal("/Demo/v2/Customerledger/EntriesByMatchId?matchId=12898131",
            handler.ApiRequests.Last().PathAndQuery);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task Should_Be_Settled_When_PowerOffice_Denies_The_Customer_Ledger(HttpStatusCode denied)
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK, SettledWithMatch)
            .Respond(denied, """{"title":"Forbidden","status":403}""");
        if (denied == HttpStatusCode.Unauthorized)
        {
            // The client renews the token once on 401 before giving up.
            handler.Respond(denied, "{}");
        }

        var status = await Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId });

        Assert.Equal(InvoicePaymentState.Settled, status.State);
        Assert.Equal("10003", status.InvoiceNo);
        Assert.Null(status.Message);
        Assert.Equal("/Demo/v2/Customerledger/EntriesByMatchId?matchId=12898131",
            handler.ApiRequests.Last().PathAndQuery);
    }

    [Fact]
    public async Task Should_Be_Settled_Without_Calling_The_Customer_Ledger_When_Reading_It_Is_Off()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.OK, SettledWithMatch);

        var status = await Service(handler, readCustomerLedger: false)
            .GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId });

        Assert.Equal(InvoicePaymentState.Settled, status.State);
        Assert.Equal([$"/Demo/v2/OutgoingInvoices?invoiceIds={SalesOrderId}"],
            handler.ApiRequests.Select(r => r.PathAndQuery));
    }

    [Fact]
    public async Task Should_Be_Paid_When_The_Customer_Ledger_Shows_A_Payment()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK, SettledWithMatch)
            .Respond(HttpStatusCode.OK,
                $$"""[{"Id":1,"Amount":1.0,"VoucherId":"{{SalesOrderId}}","VoucherType":"OutgoingInvoice","IsWriteOff":false},{"Id":2,"Amount":-1.0,"VoucherId":"6684e62d-19ac-4adb-b66f-b50bbd4733f6","VoucherType":"IncomingOcrGiro","IsWriteOff":false}]""");

        var status = await Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId });

        Assert.Equal(InvoicePaymentState.Paid, status.State);
    }

    [Fact]
    public async Task Should_Throw_When_The_Customer_Ledger_Fails_Otherwise()
    {
        var handler = new FakePowerOfficeHandler()
            .Respond(HttpStatusCode.OK, SettledWithMatch)
            .Respond(HttpStatusCode.BadRequest, """{"title":"Bad request","status":400}""");

        await Assert.ThrowsAsync<PowerOfficeApiException>(() =>
            Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId }));
    }

    [Fact]
    public async Task Should_Not_Read_The_Match_For_An_Unpaid_Invoice()
    {
        var handler = new FakePowerOfficeHandler().Respond(HttpStatusCode.OK,
            $$"""[{"Id":"{{SalesOrderId}}","InvoiceNo":10003,"Balance":250.0,"MatchId":12898131,"VoucherType":"OutgoingInvoice"}]""");

        var status = await Service(handler).GetPaymentStatusAsync(new Invoice { ExternalInvoiceId = SalesOrderId });

        Assert.Equal(InvoicePaymentState.Unpaid, status.State);
        Assert.Single(handler.ApiRequests);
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
