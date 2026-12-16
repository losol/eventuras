using System;

namespace Eventuras.Services.PowerOffice;

public enum PowerOfficeEnvironment
{
    Production,
    Demo
}

/// <summary>Where the v2 API lives for one environment. The environment is an organization setting.</summary>
public class PowerOfficeOptions
{
    /// <summary>Which PowerOffice Go v2 environment to call. Demo keys only work against Demo.</summary>
    public PowerOfficeEnvironment Environment { get; set; } = PowerOfficeEnvironment.Production;

    public Uri TokenUrl => Environment == PowerOfficeEnvironment.Demo
        ? new Uri("https://goapi.poweroffice.net/Demo/OAuth/Token")
        : new Uri("https://goapi.poweroffice.net/OAuth/Token");

    /// <summary>The v2 API root, with a trailing slash so relative paths resolve under it.</summary>
    public Uri ApiBaseUrl => Environment == PowerOfficeEnvironment.Demo
        ? new Uri("https://goapi.poweroffice.net/Demo/v2/")
        : new Uri("https://goapi.poweroffice.net/v2/");
}
