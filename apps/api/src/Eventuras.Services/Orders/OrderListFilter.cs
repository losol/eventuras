using System;
using Eventuras.Domain;

namespace Eventuras.Services.Orders;

public class OrderListFilter
{
    public Guid? UserId { get; set; }
    public int? EventId { get; set; }
    public int? RegistrationId { get; set; }
    public Order.OrderStatus? Status { get; set; }
    public Order.OrderStatus[] Statuses { get; set; } = Array.Empty<Order.OrderStatus>();

    /// <summary>Free text: order id, customer name/email, user name/email or event title.</summary>
    public string Search { get; set; }
    public bool AccessibleOnly { get; set; }
    public int? OrganizationId { get; set; }
}
