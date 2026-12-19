#nullable enable

using System;
using System.ComponentModel.DataAnnotations;
using Eventuras.Domain;
using Eventuras.WebApi.Models;

namespace Eventuras.WebApi.Controllers.v3.Orders;

public class OrdersQueryDto : PageQueryDto
{
    public Guid? UserId { get; set; }

    public int? EventId { get; set; }

    public int? RegistrationId { get; set; }

    public Order.OrderStatus? Status { get; set; }

    /// <summary>Only include these statuses, e.g. Statuses=Verified&amp;Statuses=Invoiced. Combined with Status if both are set.</summary>
    public Order.OrderStatus[] Statuses { get; set; } = Array.Empty<Order.OrderStatus>();

    /// <summary>Search by order id, customer name or email, user name or email, or event title.</summary>
    [StringLength(100)]
    public string? Search { get; set; }

    /// <summary>Sort by order time, newest first by default.</summary>
    public bool Descending { get; set; } = true;

    public bool IncludeUser { get; set; } = false;

    public bool IncludeRegistration { get; set; } = false;

    public int? OrganizationId { get; set; }
}
