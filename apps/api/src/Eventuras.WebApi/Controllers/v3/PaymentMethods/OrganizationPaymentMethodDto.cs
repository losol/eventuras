using System;
using System.ComponentModel.DataAnnotations;
using Eventuras.Domain;
using Eventuras.Services.Organizations;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Controllers.v3.PaymentMethods;

public class OrganizationPaymentMethodDto
{
    public OrganizationPaymentMethodDto(OrganizationPaymentMethod method)
    {
        Uuid = method.Uuid;
        Provider = method.Provider;
        Type = method.PaymentMethod?.Type ?? PaymentProviderType.Invoice;
        Name = method.PaymentMethod?.Name;
        Active = method.Active;
        AdminOnly = method.AdminOnly;
        IsDefault = method.IsDefault;
    }

    public Guid Uuid { get; }

    public PaymentProvider Provider { get; }

    public PaymentProviderType Type { get; }

    public string Name { get; }

    public bool Active { get; }

    /// <summary>Only admins may pick it, for example when registering someone else.</summary>
    public bool AdminOnly { get; }

    /// <summary>Used for new registrations. At most one per organization.</summary>
    public bool IsDefault { get; }
}

public class OrganizationPaymentMethodFormDto
{
    [Required] public bool? Active { get; set; }

    [Required] public bool? AdminOnly { get; set; }

    [Required] public bool? IsDefault { get; set; }

    public OrganizationPaymentMethodUpdate ToUpdate() => new(Active!.Value, AdminOnly!.Value, IsDefault!.Value);
}
