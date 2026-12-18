#nullable enable

namespace Eventuras.Services.PowerOffice;

/// <summary>The fields Eventuras sets on a v2 project (<c>ProjectDto</c>/<c>ProjectPostDto</c>).</summary>
public sealed class PowerOfficeProject
{
    public long? Id { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }

    /// <summary>The start date as yyyy-MM-dd.</summary>
    public string? StartDate { get; set; }
}
