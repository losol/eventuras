using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace Eventuras.Domain;

/// <summary>
///     A payment method as one organization offers it. Starts as a copy of the global
///     <see cref="PaymentMethod" />; the provider must also be enabled on the server.
/// </summary>
public class OrganizationPaymentMethod
{
    public Guid Uuid { get; set; } = Guid.CreateVersion7();

    public int OrganizationId { get; set; }

    public PaymentMethod.PaymentProvider Provider { get; set; }

    public bool Active { get; set; }

    /// <summary>Only admins may pick it, for example when registering someone else.</summary>
    public bool AdminOnly { get; set; }

    public bool IsDefault { get; set; }

    [ForeignKey(nameof(OrganizationId))] public Organization Organization { get; set; }

    [ForeignKey(nameof(Provider))] public PaymentMethod PaymentMethod { get; set; }
}
