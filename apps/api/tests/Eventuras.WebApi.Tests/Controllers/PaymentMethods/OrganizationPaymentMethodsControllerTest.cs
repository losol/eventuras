#nullable enable

using System;
using System.Linq;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.TestAbstractions;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Tests.Controllers.PaymentMethods;

public class OrganizationPaymentMethodsControllerTest : IClassFixture<CustomWebApiApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly CustomWebApiApplicationFactory<Program> _factory;

    public OrganizationPaymentMethodsControllerTest(CustomWebApiApplicationFactory<Program> factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    }

    private sealed record MethodBody(Guid Uuid, PaymentProvider Provider, string Name, bool Active, bool AdminOnly, bool IsDefault);

    // A scope of its own, so the organization's scope doesn't track these rows.
    private async Task SeedAsync(Organization org)
    {
        using var scope = _factory.Services.NewTestScope();
        PaymentProvider[] providers = [PaymentProvider.EmailInvoice, PaymentProvider.PowerOfficeEmailInvoice];
        var existing = await scope.Db.PaymentMethods.Select(p => p.Provider).ToListAsync();
        scope.Db.PaymentMethods.AddRange(providers
            .Where(p => !existing.Contains(p))
            .Select(p => new PaymentMethod { Provider = p, Name = p.ToString() }));

        scope.Db.OrganizationPaymentMethods.AddRange(
            new OrganizationPaymentMethod { OrganizationUuid = org.Uuid, Provider = PaymentProvider.EmailInvoice, Active = true, IsDefault = true },
            new OrganizationPaymentMethod { OrganizationUuid = org.Uuid, Provider = PaymentProvider.PowerOfficeEmailInvoice, Active = false });
        await scope.Db.SaveChangesAsync();
    }

    private async Task<OrganizationPaymentMethod[]> StoredAsync(Organization org)
    {
        using var scope = _factory.Services.NewTestScope();
        return await scope.Db.OrganizationPaymentMethods.AsNoTracking()
            .Where(m => m.OrganizationUuid == org.Uuid)
            .OrderBy(m => m.Provider)
            .ToArrayAsync();
    }

    private static object Body(bool active, bool adminOnly = false, bool isDefault = false) =>
        new { active, adminOnly, isDefault };

    [Fact]
    public async Task List_Should_Require_Auth()
    {
        var response = await _factory.CreateClient().GetAsync("/v3/organization-payment-methods");
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task List_Should_Return_The_Current_Organizations_Methods()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        await SeedAsync(org.Entity);
        await SeedAsync(otherOrg.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.GetAsync($"/v3/organization-payment-methods?orgId={org.Entity.OrganizationId}");

        var body = await response.CheckOk().Content.ReadFromJsonAsync<MethodBody[]>(JsonOptions);
        Assert.Equal([PaymentProvider.EmailInvoice, PaymentProvider.PowerOfficeEmailInvoice], body!.Select(m => m.Provider));
        Assert.True(body![0].IsDefault && body[0].Active);
        Assert.Equal((await StoredAsync(org.Entity)).Select(m => m.Uuid), body.Select(m => m.Uuid));
    }

    [Fact]
    public async Task Should_Forbid_Admin_Of_Another_Organization()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var orgA = await scope.CreateOrganizationAsync();
        using var orgB = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, orgA.Entity, role: Roles.Admin);
        await SeedAsync(orgB.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);

        (await client.GetAsync($"/v3/organization-payment-methods?orgId={orgB.Entity.OrganizationId}")).CheckForbidden();
        (await client.PutAsJsonAsync(
            $"/v3/organization-payment-methods/EmailInvoice?orgId={orgB.Entity.OrganizationId}",
            Body(active: false))).CheckForbidden();
        Assert.True((await StoredAsync(orgB.Entity))[0].Active);
    }

    [Fact]
    public async Task Update_Should_Move_The_Default()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        await SeedAsync(org.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PutAsJsonAsync(
            $"/v3/organization-payment-methods/PowerOfficeEmailInvoice?orgId={org.Entity.OrganizationId}",
            Body(active: true, adminOnly: true, isDefault: true));

        var body = await response.CheckOk().Content.ReadFromJsonAsync<MethodBody>(JsonOptions);
        Assert.True(body!.Active && body.AdminOnly && body.IsDefault);

        var stored = await StoredAsync(org.Entity);
        Assert.False(stored.Single(m => m.Provider == PaymentProvider.EmailInvoice).IsDefault);
        Assert.True(stored.Single(m => m.Provider == PaymentProvider.PowerOfficeEmailInvoice).IsDefault);
    }

    [Fact]
    public async Task Update_Should_Reject_An_Inactive_Default()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        await SeedAsync(org.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PutAsJsonAsync(
            $"/v3/organization-payment-methods/EmailInvoice?orgId={org.Entity.OrganizationId}",
            Body(active: false, isDefault: true));

        response.CheckBadRequest();
        Assert.True((await StoredAsync(org.Entity))[0].IsDefault);
    }

    [Fact]
    public async Task Update_Should_Return_Not_Found_For_A_Method_The_Organization_Lacks()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        await SeedAsync(org.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PutAsJsonAsync(
            $"/v3/organization-payment-methods/VippsDirect?orgId={org.Entity.OrganizationId}",
            Body(active: true));

        response.CheckNotFound();
    }

    [Fact]
    public async Task Update_Should_Require_All_Fields()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        await SeedAsync(org.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PutAsJsonAsync(
            $"/v3/organization-payment-methods/EmailInvoice?orgId={org.Entity.OrganizationId}",
            new { active = true });

        response.CheckBadRequest();
    }
}
