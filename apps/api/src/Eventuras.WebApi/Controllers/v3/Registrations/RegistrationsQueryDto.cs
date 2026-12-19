#nullable enable

using System;
using System.ComponentModel.DataAnnotations;
using Eventuras.Domain;
using Eventuras.WebApi.Models;

namespace Eventuras.WebApi.Controllers.v3.Registrations;

public class RegistrationsQueryDto : PageQueryDto
{
    [Range(1, int.MaxValue)] public int? EventId { get; set; }

    public Guid? UserId { get; set; }

    /// <summary>Only include these statuses, e.g. Statuses=Verified&amp;Statuses=Attended. Empty means all.</summary>
    public Registration.RegistrationStatus[] Statuses { get; set; } =
        Array.Empty<Registration.RegistrationStatus>();

    /// <summary>Search by registration id, participant name, user name or email, or event title.</summary>
    [StringLength(100)]
    public string? Search { get; set; }

    /// <summary>Sort by registration time, newest first by default. Registrations without a time come last.</summary>
    public bool Descending { get; set; } = true;

    public bool IncludeEventInfo { get; set; }

    public bool IncludeUserInfo { get; set; }

    public bool IncludeProducts { get; set; }

    public bool IncludeOrders { get; set; }
}
