using System;
using GoApi.Core.Global;

namespace Eventuras.Services.PowerOffice;

public enum PowerOfficeEnvironment
{
    Production,
    Demo
}

public class PowerOfficeOptions
{
    public string ApplicationKey { get; set; }
    public string ClientKey { get; set; }
    public Settings.EndPointMode Mode { get; set; }
    public string TokenStoreName { get; set; }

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
