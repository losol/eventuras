#nullable enable

using System;
using System.Linq;
using Eventuras.Domain;
using Eventuras.Services.Exceptions;
using Eventuras.Services.Invoicing;
using Xunit;

namespace Eventuras.Services.Tests.Invoicing;

public class OrderCollectionExtensionsTests
{
    [Fact]
    public void Should_Accept_Complete_Orders_With_One_Payment_Method() =>
        new[] { Order(1), Order(2) }.Check();

    [Fact]
    public void Should_Throw_ArgumentNull_For_Null() =>
        Assert.Throws<ArgumentNullException>(() => ((Order[])null!).Check());

    [Fact]
    public void Should_Reject_No_Orders() =>
        AssertProblem("No orders to invoice.", []);

    [Fact]
    public void Should_Name_An_Order_Without_Order_Lines() =>
        AssertProblem("Order 65 has no order lines.", Order(65, o => o.OrderLines = []));

    [Fact]
    public void Should_Treat_Null_Order_Lines_As_None() =>
        AssertProblem("Order 65 has no order lines.", Order(65, o => o.OrderLines = null!));

    [Fact]
    public void Should_Name_An_Order_Without_Registration() =>
        AssertProblem("Order 65 has no registration.", Order(65, o => o.Registration = null!));

    [Fact]
    public void Should_Name_An_Order_Without_Event() =>
        AssertProblem("Order 65 has no event.", Order(65, o => o.Registration.EventInfo = null!));

    [Fact]
    public void Should_Name_An_Order_Without_User() =>
        AssertProblem("Order 65 has no user.", Order(65, o => o.Registration.User = null!));

    [Fact]
    public void Should_List_Every_Failing_Order() =>
        AssertProblem("Order 2 has no order lines. Order 3 has no user.",
            Order(1), Order(2, o => o.OrderLines = []), Order(3, o => o.Registration.User = null!));

    [Fact]
    public void Should_Cap_The_List_Of_Failing_Orders() =>
        AssertProblem(
            string.Join(" ", Enumerable.Range(1, 5).Select(i => $"Order {i} has no order lines.")) +
            " 2 more orders can't be invoiced.",
            Enumerable.Range(1, 7).Select(i => Order(i, o => o.OrderLines = [])).ToArray());

    [Fact]
    public void Should_Name_Different_Payment_Methods() =>
        AssertProblem(
            "The orders have different payment methods (EmailInvoice, PowerOfficeEHFInvoice), " +
            "so they can't share an invoice.",
            Order(1),
            Order(2, o => o.PaymentMethod = PaymentMethod.PaymentProvider.PowerOfficeEHFInvoice));

    [Fact]
    public void Should_Check_Orders_Before_Building_Invoice_Info() =>
        Assert.Equal("Order 65 has no registration.",
            Assert.Throws<InvalidOperationServiceException>(() =>
                InvoiceInfo.CreateFromOrderList([Order(65, o => o.Registration = null!)])).Message);

    private static void AssertProblem(string expected, params Order[] orders) =>
        Assert.Equal(expected, Assert.Throws<InvalidOperationServiceException>(orders.Check).Message);

    private static Order Order(int id, Action<Order>? change = null)
    {
        var order = new Order
        {
            OrderId = id,
            PaymentMethod = PaymentMethod.PaymentProvider.EmailInvoice,
            Registration = new Registration
            {
                EventInfo = new EventInfo { EventInfoId = 1, Title = "Kurs" },
                User = new ApplicationUser { Email = "user@example.com" }
            },
            OrderLines = [new OrderLine { ProductName = "Kurs", Quantity = 1 }]
        };
        change?.Invoke(order);
        return order;
    }
}
