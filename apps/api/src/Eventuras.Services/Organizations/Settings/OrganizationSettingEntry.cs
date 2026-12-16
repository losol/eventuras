namespace Eventuras.Services.Organizations.Settings;

public class OrganizationSettingEntry
{
    public OrganizationSettingEntry(
        string name,
        string section,
        string description,
        OrganizationSettingType type,
        OrganizationSettingSensitivity sensitivity = OrganizationSettingSensitivity.Internal,
        string[] allowedValues = null)
    {
        Name = name;
        Section = section;
        Description = description;
        Type = type;
        Sensitivity = sensitivity;
        AllowedValues = allowedValues;
    }

    public string Name { get; }

    public string Section { get; }

    public string Description { get; }

    public OrganizationSettingType Type { get; }

    public OrganizationSettingSensitivity Sensitivity { get; }

    /// <summary>The only values the setting may take, or null for any.</summary>
    public string[] AllowedValues { get; }
}
