#nullable enable

using System;
using System.Linq;
using System.Text.Json.Serialization;
using Eventuras.Domain;
using Eventuras.WebApi.Controllers.v3.Registrations;
using Eventuras.WebApi.Controllers.v3.Users;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Controllers.v3.Orders;

public class OrderDto
{
    [Obsolete("For JSON deserialization only, do not use manually", true)]
    public OrderDto() { }

    public OrderDto(Order order)
    {
        OrderId = order.OrderId;
        Uuid = order.Uuid;
        Status = order.Status;
        Time = order.OrderTime.ToDateTimeOffset();
        UserId = order.UserId;
        RegistrationId = order.RegistrationId;
        PaymentMethod = order.PaymentMethod;
        Comments = order.Comments;
        CustomerName = order.CustomerName;
        CustomerEmail = order.CustomerEmail;
        CustomerVatNumber = order.CustomerVatNumber;
        CustomerInvoiceReference = order.CustomerInvoiceReference;
        InvoiceId = order.InvoiceId;

        if (order.Invoice != null)
        {
            Invoice = new OrderInvoiceDto(order.Invoice);
        }

        if (order.Registration != null)
        {
            Registration = new RegistrationDto(order.Registration, includeOrders: false);
        }

        if (order.User != null)
        {
            User = new UserDto(order.User);
        }

        Items = order.OrderLines?
            .Select(l => new OrderLineDto(l))
            .ToArray();

        if (order.OrderLines != null)
        {
            TotalExVat = order.OrderLines.Sum(l => l.Price * l.Quantity);
            TotalIncVat = order.TotalAmount;
            VatTotal = TotalIncVat - TotalExVat;
        }
    }

    public int OrderId { get; set; }

    public Guid Uuid { get; set; }

    public Order.OrderStatus Status { get; set; }

    public DateTimeOffset Time { get; set; }

    public Guid UserId { get; set; }

    public int RegistrationId { get; set; }
    public PaymentProvider? PaymentMethod { get; set; }
    public string Comments { get; set; } = string.Empty;
    public string Log { get; set; } = string.Empty;

    public OrderLineDto[]? Items { get; set; }

    /// <summary>Payer name as stored on the order (snapshot of the registration's payer).</summary>
    public string? CustomerName { get; set; }

    /// <summary>Payer email as stored on the order.</summary>
    public string? CustomerEmail { get; set; }

    /// <summary>Payer organization or VAT number as stored on the order.</summary>
    public string? CustomerVatNumber { get; set; }

    /// <summary>Payer's invoice reference as stored on the order.</summary>
    public string? CustomerInvoiceReference { get; set; }

    /// <summary>Sum of the lines excluding VAT. Null when the lines are not loaded.</summary>
    public decimal? TotalExVat { get; set; }

    /// <summary>VAT amount of the order: totalIncVat minus totalExVat.</summary>
    public decimal? VatTotal { get; set; }

    /// <summary>Sum of the line totals including VAT. Null when the lines are not loaded.</summary>
    public decimal? TotalIncVat { get; set; }

    /// <summary>Id of the invoice the order is on, if it has been invoiced.</summary>
    public int? InvoiceId { get; set; }

    /// <summary>The invoice the order is on. Only set on GET /v3/orders/{id}.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public OrderInvoiceDto? Invoice { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RegistrationDto? Registration { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public UserDto? User { get; set; }

    public void CopyTo(Order order)
    {
        if (order == null)
        {
            throw new ArgumentNullException(nameof(order));
        }

        // Update properties of the Order entity from the DTO
        order.Status = Status;
        order.Comments = Comments;

        if (PaymentMethod.HasValue)
        {
            order.PaymentMethod = PaymentMethod.Value;
        }
    }
}
