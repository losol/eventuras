using System;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.TestAbstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace Eventuras.WebApi.Tests.Controllers.Organizations;

public class OrganizationSettingsControllerTest : IClassFixture<CustomWebApiApplicationFactory<Program>>
{
    private readonly CustomWebApiApplicationFactory<Program> _factory;

    public OrganizationSettingsControllerTest(CustomWebApiApplicationFactory<Program> factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    [Fact]
    public async Task List_Should_Require_Auth()
    {
        var response = await _factory.CreateClient()
            .GetAsync("/v3/organizations/1/settings");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task List_Should_Require_Admin_Role()
    {
        var response = await _factory.CreateClient()
            .Authenticated()
            .GetAsync("/v3/organizations/1/settings");
        response.CheckForbidden();
    }

    [Fact]
    public async Task List_Should_Return_Not_Found_If_No_Org_Exists()
    {
        var response = await _factory.CreateClient()
            .AuthenticatedAsAdmin()
            .GetAsync("/v3/organizations/10001/settings");
        response.CheckNotFound();
    }

    [Fact]
    public async Task List_Should_Not_Be_Available_To_Other_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsAdmin()
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");
        response.CheckForbidden();
    }

    [Fact]
    public async Task List_Should_Return_Settings_For_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);

        var response = await _factory.CreateClient()
            .AuthenticatedAs(admin.Entity, Roles.Admin)
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");

        var arr = await response.CheckOk().AsArrayAsync();
        Assert.Equal(JsonValueKind.Array, arr.ValueKind);
        Assert.True(arr.GetArrayLength() > 0);
        Assert.Contains(arr.EnumerateArray().ToArray(),
            t => t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.StringKey);
    }

    [Theory]
    [InlineData(Roles.SystemAdmin)]
    public async Task List_Should_Return_Settings_For_Power_Admin(string role)
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var response = await _factory.CreateClient()
            .Authenticated(role: role)
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");

        var arr = await response.CheckOk().AsArrayAsync();
        Assert.Equal(JsonValueKind.Array, arr.ValueKind);
        Assert.True(arr.GetArrayLength() > 0);
        Assert.Contains(arr.EnumerateArray().ToArray(),
            t => t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.StringKey);
    }

    [Fact]
    public async Task List_Should_Use_Cache()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        using var s = await scope
            .CreateOrganizationSettingAsync(org.Entity,
                OrgSettingsTestRegistryComponent.StringKey,
                "12345");

        var client = _factory.CreateClient()
            .Authenticated(role: Roles.SystemAdmin);

        var response = await client
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");

        response.CheckOk();

        var arr = await response.AsArrayAsync();
        Assert.Equal(JsonValueKind.Array, arr.ValueKind);
        Assert.True(arr.GetArrayLength() > 0);
        Assert.Contains(arr.EnumerateArray().ToArray(), t =>
            t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.StringKey &&
            t.GetValue<string>("value") == "12345");

        s.Entity.Value = "67890";
        await s.SaveAsync();

        response = await client
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");

        arr = await response.CheckOk().AsArrayAsync();
        Assert.Contains(arr.EnumerateArray().ToArray(), t =>
            t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.StringKey &&
            t.GetValue<string>("value") == "12345");
        Assert.DoesNotContain(arr.EnumerateArray().ToArray(), t =>
            t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.StringKey &&
            t.GetValue<string>("value") == "67890");

        var cache = scope.GetService<IMemoryCache>();
        cache.Remove($"org-settings-{org.Entity.OrganizationId}");

        response = await client
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");

        arr = await response.CheckOk().AsArrayAsync();
        Assert.Contains(arr.EnumerateArray().ToArray(), t =>
            t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.StringKey &&
            t.GetValue<string>("value") == "67890");
    }

    [Fact]
    public async Task List_Should_Report_A_Secret_As_Set_Without_Its_Value()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        using var s = await scope
            .CreateOrganizationSettingAsync(org.Entity,
                OrgSettingsTestRegistryComponent.SecretKey,
                "s3cr3t");

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");

        var body = await response.CheckOk().Content.ReadAsStringAsync();
        Assert.DoesNotContain("s3cr3t", body);

        using var json = JsonDocument.Parse(body);
        var secret = json.RootElement.EnumerateArray()
            .Single(t => t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.SecretKey);

        Assert.Equal("Secret", secret.GetValue<string>("sensitivity"));
        Assert.True(secret.GetValue<bool>("isSet"));
        Assert.Null(secret.GetValue<string>("value"));
    }

    [Fact]
    public async Task List_Should_Report_An_Unset_Secret_As_Not_Set()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");

        var arr = await response.CheckOk().AsArrayAsync();
        var secret = arr.EnumerateArray()
            .Single(t => t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.SecretKey);

        Assert.False(secret.GetValue<bool>("isSet"));
        Assert.Null(secret.GetValue<string>("value"));
    }

    [Fact]
    public async Task List_Should_Return_The_Value_Of_An_Internal_Setting()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        using var s = await scope
            .CreateOrganizationSettingAsync(org.Entity,
                OrgSettingsTestRegistryComponent.StringKey,
                "not a secret");

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");

        var arr = await response.CheckOk().AsArrayAsync();
        var setting = arr.EnumerateArray()
            .Single(t => t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.StringKey);

        Assert.Equal("Internal", setting.GetValue<string>("sensitivity"));
        Assert.True(setting.GetValue<bool>("isSet"));
        Assert.Equal("not a secret", setting.GetValue<string>("value"));
    }

    [Fact]
    public async Task Update_Should_Store_A_Secret_Without_Echoing_It_Back()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.SecretKey, value = "s3cr3t" });

        var t = await response.CheckOk().AsTokenAsync();
        Assert.True(t.GetValue<bool>("isSet"));
        Assert.Null(t.GetValue<string>("value"));

        var setting = await scope.Db.OrganizationSettings
            .AsNoTracking()
            .SingleAsync(x => x.Name == OrgSettingsTestRegistryComponent.SecretKey &&
                              x.OrganizationId == org.Entity.OrganizationId);

        Assert.Equal("s3cr3t", setting.Value);
    }

    [Fact]
    public async Task List_Should_Report_The_Uuid_Of_A_Stored_Setting()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        using var s = await scope
            .CreateOrganizationSettingAsync(org.Entity,
                OrgSettingsTestRegistryComponent.StringKey,
                "anything");

        var arr = await (await _factory.CreateClient()
                .AuthenticatedAsSystemAdmin()
                .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings"))
            .CheckOk().AsArrayAsync();

        var entries = arr.EnumerateArray().ToArray();

        var stored = entries.Single(t => t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.StringKey);
        Assert.Equal(s.Entity.Uuid.ToString(), stored.GetValue<string>("uuid"));

        // A setting that was never stored has no row, so it has no identity yet.
        var never = entries.Single(t => t.GetValue<string>("name") == OrgSettingsTestRegistryComponent.EmailKey);
        Assert.Null(never.GetValue<string>("uuid"));
    }

    [Fact]
    public async Task Update_Should_Keep_The_Row_And_Uuid_When_A_Value_Is_Cleared()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var url = $"/v3/organizations/{org.Entity.OrganizationId}/settings";

        var created = await (await client
                .PutAsync(url, new { name = OrgSettingsTestRegistryComponent.StringKey, value = "first" }))
            .CheckOk().AsTokenAsync();

        var uuid = created.GetValue<string>("uuid");
        Assert.NotNull(uuid);

        var cleared = await (await client
                .PutAsync(url, new { name = OrgSettingsTestRegistryComponent.StringKey, value = "" }))
            .CheckOk().AsTokenAsync();

        Assert.False(cleared.GetValue<bool>("isSet"));
        Assert.Null(cleared.GetValue<string>("value"));
        Assert.Equal(uuid, cleared.GetValue<string>("uuid"));

        // The row survives the clear, so setting it again keeps the same identity.
        var setting = await scope.Db.OrganizationSettings
            .AsNoTracking()
            .SingleAsync(x => x.Name == OrgSettingsTestRegistryComponent.StringKey &&
                              x.OrganizationId == org.Entity.OrganizationId);

        Assert.Null(setting.Value);

        var again = await (await client
                .PutAsync(url, new { name = OrgSettingsTestRegistryComponent.StringKey, value = "second" }))
            .CheckOk().AsTokenAsync();

        Assert.Equal(uuid, again.GetValue<string>("uuid"));
        Assert.Equal("second", again.GetValue<string>("value"));
    }

    [Fact]
    public async Task Update_Should_Not_Store_A_Row_For_A_Setting_That_Was_Never_Set()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var t = await (await _factory.CreateClient()
                .AuthenticatedAsSystemAdmin()
                .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                    new { name = OrgSettingsTestRegistryComponent.StringKey, value = "" }))
            .CheckOk().AsTokenAsync();

        Assert.Null(t.GetValue<string>("uuid"));
        Assert.False(t.GetValue<bool>("isSet"));

        Assert.False(await scope.Db.OrganizationSettings
            .AnyAsync(x => x.Name == OrgSettingsTestRegistryComponent.StringKey &&
                           x.OrganizationId == org.Entity.OrganizationId));
    }

    [Fact]
    public async Task Update_Should_Report_A_Cleared_Secret_As_Not_Set()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var url = $"/v3/organizations/{org.Entity.OrganizationId}/settings";

        (await client.PutAsync(url,
            new { name = OrgSettingsTestRegistryComponent.SecretKey, value = "s3cr3t" })).CheckOk();

        var cleared = await (await client
                .PutAsync(url, new { name = OrgSettingsTestRegistryComponent.SecretKey, value = "" }))
            .CheckOk().AsTokenAsync();

        Assert.False(cleared.GetValue<bool>("isSet"));
        Assert.Null(cleared.GetValue<string>("value"));
    }

    [Fact]
    public async Task Update_Should_Require_Auth()
    {
        var response = await _factory.CreateClient()
            .PutAsync("/v3/organizations/1/settings");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Update_Should_Require_Admin_Role()
    {
        var response = await _factory.CreateClient()
            .Authenticated()
            .PutAsync("/v3/organizations/1/settings");
        response.CheckForbidden();
    }

    [Fact]
    public async Task Update_Should_Require_Setting_Name()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");
        response.CheckBadRequest();
    }

    [Fact]
    public async Task Update_Should_Not_Be_Available_To_Other_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsAdmin()
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.StringKey });
        response.CheckForbidden();
    }

    [Fact]
    public async Task Update_Should_Return_Not_Found_If_No_Org_Exists()
    {
        using var scope = _factory.Services.NewTestScope();
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync("/v3/organizations/1111/settings",
                new { name = "any" });
        response.CheckNotFound();
    }

    [Fact]
    public async Task Update_Should_Return_Not_Found_If_No_Setting_Registered()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = "any" });
        response.CheckNotFound();
    }

    public static object[][] GetInvalidValuesForUpdate() =>
        new[]
        {
            new object[] { OrgSettingsTestRegistryComponent.NumberKey, "abc" },
            new object[] { OrgSettingsTestRegistryComponent.NumberKey, "#$%" },
            new object[] { OrgSettingsTestRegistryComponent.UrlKey, "anything" },
            new object[] { OrgSettingsTestRegistryComponent.UrlKey, "url.com" },
            new object[] { OrgSettingsTestRegistryComponent.EmailKey, "anything" },
            new object[] { OrgSettingsTestRegistryComponent.EmailKey, "http://url.com" },
            new object[] { OrgSettingsTestRegistryComponent.BooleanKey, "anything" },
            new object[] { OrgSettingsTestRegistryComponent.BooleanKey, "1" },
            new object[] { OrgSettingsTestRegistryComponent.BooleanKey, "yes" },
            new object[] { OrgSettingsTestRegistryComponent.BooleanKey, "no" }
        };

    [Theory]
    [MemberData(nameof(GetInvalidValuesForUpdate))]
    public async Task Update_Should_Return_Bad_Request_For_Invalid_Value_Provided(string name, string value)
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name, value });
        response.CheckBadRequest();
    }

    public static object[][] GetValidValuesForUpdate() =>
        new[]
        {
            new object[] { OrgSettingsTestRegistryComponent.StringKey, "anything" },
            new object[] { OrgSettingsTestRegistryComponent.StringKey, "0" },
            new object[] { OrgSettingsTestRegistryComponent.StringKey, "1.1" },
            new object[] { OrgSettingsTestRegistryComponent.NumberKey, "0" },
            new object[] { OrgSettingsTestRegistryComponent.NumberKey, "-1" },
            new object[] { OrgSettingsTestRegistryComponent.NumberKey, "-1.13" },
            new object[] { OrgSettingsTestRegistryComponent.NumberKey, "0.13" },
            new object[] { OrgSettingsTestRegistryComponent.NumberKey, "1.13" },
            new object[] { OrgSettingsTestRegistryComponent.UrlKey, "http://url.com" },
            new object[] { OrgSettingsTestRegistryComponent.UrlKey, "https://url.com" },
            new object[] { OrgSettingsTestRegistryComponent.UrlKey, "any://url.com" },
            new object[] { OrgSettingsTestRegistryComponent.UrlKey, "http://user:pass@url.com" },
            new object[] { OrgSettingsTestRegistryComponent.EmailKey, "any@email.com" },
            new object[] { OrgSettingsTestRegistryComponent.BooleanKey, "true" },
            new object[] { OrgSettingsTestRegistryComponent.BooleanKey, "false" }
        };

    [Theory]
    [MemberData(nameof(GetValidValuesForUpdate))]
    public async Task Update_Should_Return_Ok_If_Valid_Value_Provided(string name, string value)
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name, value });

        var t = await response.CheckOk().AsTokenAsync();
        Assert.NotEqual(JsonValueKind.Null, t.ValueKind);
        Assert.Equal(name, t.GetValue<string>("name"));
        Assert.Equal(value, t.GetValue<string>("value"));

        var setting = await scope.Db.OrganizationSettings
            .AsNoTracking()
            .SingleAsync(s => s.Name == name &&
                              s.OrganizationId == org.Entity.OrganizationId);

        Assert.Equal(value, setting.Value);
    }

    [Fact]
    public async Task Update_Should_Be_Available_To_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);

        var response = await _factory.CreateClient()
            .AuthenticatedAs(admin.Entity, Roles.Admin)
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.StringKey, value = "any" });

        var t = await response.CheckOk().AsTokenAsync();
        Assert.NotEqual(JsonValueKind.Null, t.ValueKind);
        Assert.Equal(OrgSettingsTestRegistryComponent.StringKey, t.GetValue<string>("name"));
        Assert.Equal("any", t.GetValue<string>("value"));
    }

    [Theory]
    [InlineData(Roles.SystemAdmin)]
    public async Task Update_Should_Be_Available_To_Power_Admin(string role)
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var response = await _factory.CreateClient()
            .Authenticated(role: role)
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.StringKey, value = "any" });

        var t = await response.CheckOk().AsTokenAsync();
        Assert.NotEqual(JsonValueKind.Null, t.ValueKind);
        Assert.Equal(OrgSettingsTestRegistryComponent.StringKey, t.GetValue<string>("name"));
        Assert.Equal("any", t.GetValue<string>("value"));
    }

    [Fact]
    public async Task Update_Should_Add_New_Setting_If_Not_Exists()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        scope.Db.OrganizationSettings.Clean();
        await scope.Db.SaveChangesAsync();
        Assert.False(await scope.Db.OrganizationSettings.AnyAsync());

        var client = _factory.CreateClient()
            .AuthenticatedAsSystemAdmin();

        await client.CheckSettingReturnedAsync(org,
            OrgSettingsTestRegistryComponent.StringKey, null);

        var response = await client
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.StringKey, value = "any" });

        response.CheckOk();

        Assert.NotNull(await scope.Db.OrganizationSettings
            .SingleAsync(s => s.OrganizationId == org.Entity.OrganizationId &&
                              s.Name == OrgSettingsTestRegistryComponent.StringKey &&
                              s.Value == "any"));

        // check that cache is invalidated
        await client.CheckSettingReturnedAsync(org,
            OrgSettingsTestRegistryComponent.StringKey, "any");
    }

    [Fact]
    public async Task Update_Should_Update_Existing_Setting()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        scope.Db.OrganizationSettings.Clean();
        await scope.Db.SaveChangesAsync();

        using var setting = await scope
            .CreateOrganizationSettingAsync(org.Entity,
                OrgSettingsTestRegistryComponent.StringKey,
                "initial");

        var client = _factory.CreateClient()
            .AuthenticatedAsSystemAdmin();

        await client.CheckSettingReturnedAsync(org,
            OrgSettingsTestRegistryComponent.StringKey, "initial"); // cache current value

        var response = await client
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.StringKey, value = "updated" });

        response.CheckOk();

        var updatedSetting = await scope.Db.OrganizationSettings
            .AsNoTracking()
            .SingleAsync(s => s.OrganizationId == org.Entity.OrganizationId &&
                              s.Name == OrgSettingsTestRegistryComponent.StringKey);

        Assert.Equal("updated", updatedSetting.Value);

        // check that cache is invalidated
        await client.CheckSettingReturnedAsync(org,
            OrgSettingsTestRegistryComponent.StringKey, "updated");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Update_Should_Clear_Existing_Setting_If_Value_Is_Not_Set(string value)
    {
        using var scope = _factory.Services.NewTestScope();
        var org = await scope.CreateOrganizationAsync();

        scope.Db.OrganizationSettings.Clean();
        scope.Db.OrganizationSettings.Add(new OrganizationSetting
        {
            Organization = org.Entity,
            Name = OrgSettingsTestRegistryComponent.StringKey,
            Value = "initial"
        });
        await scope.Db.SaveChangesAsync();

        var client = _factory.CreateClient()
            .AuthenticatedAsSystemAdmin();

        await client.CheckSettingReturnedAsync(org,
            OrgSettingsTestRegistryComponent.StringKey, "initial"); // cache current value

        var response = await client
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.StringKey, value });

        response.CheckOk();

        // The row stays so the setting keeps its uuid; only the value goes.
        var cleared = await scope.Db.OrganizationSettings
            .AsNoTracking()
            .SingleAsync(s => s.OrganizationId == org.Entity.OrganizationId &&
                              s.Name == OrgSettingsTestRegistryComponent.StringKey);

        Assert.Null(cleared.Value);

        // check that cache is invalidated
        await client.CheckSettingReturnedAsync(org,
            OrgSettingsTestRegistryComponent.StringKey, null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Update_Should_Do_Nothing_If_Value_Is_Not_Set_And_No_Setting_Exists(string value)
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        scope.Db.OrganizationSettings.Clean();
        await scope.Db.SaveChangesAsync();

        var client = _factory.CreateClient()
            .AuthenticatedAsSystemAdmin();

        var response = await client
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.StringKey, value });

        response.CheckOk();

        Assert.False(await scope.Db.OrganizationSettings
            .AsNoTracking()
            .AnyAsync());
    }

    [Fact]
    public async Task Batch_Update_Should_Require_Auth()
    {
        var response = await _factory.CreateClient()
            .PostAsync("/v3/organizations/1/settings");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task Batch_Update_Should_Require_Admin_Role()
    {
        var response = await _factory.CreateClient()
            .Authenticated()
            .PostAsync("/v3/organizations/1/settings");
        response.CheckForbidden();
    }

    [Fact]
    public async Task Batch_Update_Should_Require_Request_Body()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");
        response.CheckBadRequest();
    }

    [Fact]
    public async Task Batch_Update_Should_Require_At_Least_One_Setting()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                Array.Empty<object>());
        response.CheckBadRequest();
    }

    [Fact]
    public async Task Batch_Update_Should_Not_Be_Available_To_Other_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsAdmin()
            .PostAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new[] { new { name = OrgSettingsTestRegistryComponent.StringKey } });
        response.CheckForbidden();
    }

    [Fact]
    public async Task Batch_Update_Should_Return_Not_Found_If_No_Org_Exists()
    {
        using var scope = _factory.Services.NewTestScope();
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync("/v3/organizations/1111/settings",
                new[] { new { name = "any" } });
        response.CheckNotFound();
    }

    [Fact]
    public async Task Batch_Update_Should_Return_Not_Found_If_No_Setting_Registered()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new[] { new { name = "any" } });
        response.CheckNotFound();
    }

    [Theory]
    [MemberData(nameof(GetInvalidValuesForUpdate))]
    public async Task Batch_Update_Should_Return_Bad_Request_For_Invalid_Value_Provided(string name, string value)
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new[] { new { name, value } });
        response.CheckBadRequest();
    }

    [Theory]
    [MemberData(nameof(GetValidValuesForUpdate))]
    public async Task Batch_Update_Should_Return_Ok_If_Valid_Values_Provided(string name, string value)
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new[] { new { name, value } });

        var arr = await response.CheckOk().AsArrayAsync();
        Assert.Equal(JsonValueKind.Array, arr.ValueKind);
        Assert.True(arr.GetArrayLength() > 0);

        var t = arr.EnumerateArray().First();
        Assert.Equal(name, t.GetValue<string>("name"));
        Assert.Equal(value, t.GetValue<string>("value"));

        var setting = await scope.Db.OrganizationSettings
            .AsNoTracking()
            .SingleAsync(s => s.Name == name &&
                              s.OrganizationId == org.Entity.OrganizationId);

        Assert.Equal(value, setting.Value);
    }

    [Fact]
    public async Task Batch_Update_Should_Be_Available_To_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);

        var response = await _factory.CreateClient()
            .AuthenticatedAs(admin.Entity, Roles.Admin)
            .PostAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new[] { new { name = OrgSettingsTestRegistryComponent.StringKey, value = "any" } });

        var arr = await response.CheckOk().AsArrayAsync();
        Assert.Equal(JsonValueKind.Array, arr.ValueKind);
        Assert.True(arr.GetArrayLength() > 0);

        var t = arr.EnumerateArray().First();
        Assert.NotEqual(JsonValueKind.Null, t.ValueKind);
        Assert.Equal(OrgSettingsTestRegistryComponent.StringKey, t.GetValue<string>("name"));
        Assert.Equal("any", t.GetValue<string>("value"));
    }

    [Theory]
    [InlineData(Roles.SystemAdmin)]
    public async Task Batch_Update_Should_Be_Available_To_Power_Admin(string role)
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var response = await _factory.CreateClient()
            .Authenticated(role: role)
            .PostAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new[] { new { name = OrgSettingsTestRegistryComponent.StringKey, value = "any" } });

        var arr = await response.CheckOk().AsArrayAsync();
        Assert.Equal(JsonValueKind.Array, arr.ValueKind);
        Assert.True(arr.GetArrayLength() > 0);

        var t = arr.EnumerateArray().First();
        Assert.NotEqual(JsonValueKind.Null, t.ValueKind);
        Assert.Equal(OrgSettingsTestRegistryComponent.StringKey, t.GetValue<string>("name"));
        Assert.Equal("any", t.GetValue<string>("value"));
    }

    [Fact]
    public async Task Batch_Update_Should_Create_Update_And_Clear_Entries()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        scope.Db.OrganizationSettings.Clean();

        await scope.CreateOrganizationSettingAsync(org.Entity, OrgSettingsTestRegistryComponent.StringKey,
            "to be updated");
        await scope.CreateOrganizationSettingAsync(org.Entity, OrgSettingsTestRegistryComponent.EmailKey,
            "to@be.cleared");

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PostAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new[]
                {
                    new { name = OrgSettingsTestRegistryComponent.BooleanKey, value = "true" },
                    new { name = OrgSettingsTestRegistryComponent.StringKey, value = "updated string value" },
                    new { name = OrgSettingsTestRegistryComponent.UrlKey, value = "https://something.com" },
                    new { name = OrgSettingsTestRegistryComponent.EmailKey, value = "" }
                });

        var arr = await response.CheckOk().AsArrayAsync();
        Assert.Equal(JsonValueKind.Array, arr.ValueKind);
        Assert.Equal(4, arr.GetArrayLength());
        var sortedArr = arr.EnumerateArray().OrderBy(a => a.GetValue<string>("name")).ToArray();
        Assert.Collection(sortedArr, t =>
        {
            Assert.Equal(OrgSettingsTestRegistryComponent.BooleanKey, t.GetValue<string>("name"));
            Assert.Equal("true", t.GetValue<string>("value"));
        }, t =>
        {
            // A cleared setting comes back too, so its uuid and isSet stay visible.
            Assert.Equal(OrgSettingsTestRegistryComponent.EmailKey, t.GetValue<string>("name"));
            Assert.Null(t.GetValue<string>("value"));
            Assert.False(t.GetValue<bool>("isSet"));
        }, t =>
        {
            Assert.Equal(OrgSettingsTestRegistryComponent.StringKey, t.GetValue<string>("name"));
            Assert.Equal("updated string value", t.GetValue<string>("value"));
        }, t =>
        {
            Assert.Equal(OrgSettingsTestRegistryComponent.UrlKey, t.GetValue<string>("name"));
            Assert.Equal("https://something.com", t.GetValue<string>("value"));
        });

        var settings = await scope.Db.OrganizationSettings
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .ToArrayAsync();

        Assert.Equal(4, settings.Length);
        Assert.Collection(settings, s =>
        {
            Assert.Equal(OrgSettingsTestRegistryComponent.BooleanKey, s.Name);
            Assert.Equal("true", s.Value);
        }, s =>
        {
            Assert.Equal(OrgSettingsTestRegistryComponent.EmailKey, s.Name);
            Assert.Null(s.Value);
        }, s =>
        {
            Assert.Equal(OrgSettingsTestRegistryComponent.StringKey, s.Name);
            Assert.Equal("updated string value", s.Value);
        }, s =>
        {
            Assert.Equal(OrgSettingsTestRegistryComponent.UrlKey, s.Name);
            Assert.Equal("https://something.com", s.Value);
        });
    }

    [Fact]
    public async Task Update_Should_Store_An_Allowed_Value_Spelled_As_Registered()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.ChoiceKey, value = "demo" });

        var t = await response.CheckOk().AsTokenAsync();
        Assert.Equal("Demo", t.GetValue<string>("value"));
        Assert.Equal(["Production", "Demo"],
            t.GetProperty("allowedValues").EnumerateArray().Select(v => v.GetString()).ToArray());
    }

    [Fact]
    public async Task Update_Should_Reject_A_Value_That_Is_Not_Allowed()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();

        var response = await _factory.CreateClient()
            .AuthenticatedAsSystemAdmin()
            .PutAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings",
                new { name = OrgSettingsTestRegistryComponent.ChoiceKey, value = "Prod" });

        response.CheckBadRequest();
        Assert.False(await scope.Db.OrganizationSettings.AnyAsync(x =>
            x.Name == OrgSettingsTestRegistryComponent.ChoiceKey && x.OrganizationId == org.Entity.OrganizationId));
    }
}

public static class OrgSettingsTestHttpClientExtensions
{
    public static async Task CheckSettingReturnedAsync(this HttpClient client,
        IDisposableEntity<Organization> org,
        string name,
        string value)
    {
        var response = await client
            .GetAsync($"/v3/organizations/{org.Entity.OrganizationId}/settings");

        var arr = await response.CheckOk().AsArrayAsync();
        Assert.Contains(arr.EnumerateArray().ToArray(), t => t.GetValue<string>("name") == name &&
                                                             t.GetValue<string>("value") == value);
    }
}
