#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.TestAbstractions;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using Xunit;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Tests.Controllers.Registrations;

/// <summary>
///     Registrations and orders use the payment methods of the event's organization.
/// </summary>
public class RegistrationPaymentMethodsTest(CustomWebApiApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApiApplicationFactory<Program>>
{
    private const PaymentProvider Default = PaymentProvider.PowerOfficeEmailInvoice;
    private const PaymentProvider Open = PaymentProvider.EmailInvoice;
    private const PaymentProvider Inactive = PaymentProvider.StripeDirect;
    private const PaymentProvider AdminOnly = PaymentProvider.PowerOfficeEHFInvoice;

    private static LocalDate InTenDays => LocalDate.FromDateTime(DateTime.UtcNow).PlusDays(10);

    // A scope of its own, so the test scope doesn't track these rows.
    private async Task SeedAsync(Organization org)
    {
        using var scope = factory.Services.NewTestScope();
        scope.Db.OrganizationPaymentMethods.AddRange(
            new OrganizationPaymentMethod { OrganizationUuid = org.Uuid, Provider = Default, Active = true, IsDefault = true },
            new OrganizationPaymentMethod { OrganizationUuid = org.Uuid, Provider = Open, Active = true },
            new OrganizationPaymentMethod { OrganizationUuid = org.Uuid, Provider = Inactive, Active = false },
            new OrganizationPaymentMethod { OrganizationUuid = org.Uuid, Provider = AdminOnly, Active = true, AdminOnly = true });
        await scope.Db.SaveChangesAsync();
    }

    private async Task<PaymentProvider> StoredAsync(Registration registration)
    {
        using var scope = factory.Services.NewTestScope();
        return await scope.Db.Registrations.AsNoTracking()
            .Where(r => r.RegistrationId == registration.RegistrationId)
            .Select(r => r.PaymentMethod)
            .SingleAsync();
    }

    [Fact]
    public async Task Should_Use_Organization_Default_When_User_Registers()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        (await client.PostAsync($"/v3/registrations/me/{evt.Entity.EventInfoId}", new { })).CheckOk();

        var stored = await scope.Db.Registrations.AsNoTracking()
            .SingleAsync(r => r.EventInfoId == evt.Entity.EventInfoId && r.UserId == user.Entity.Id);
        Assert.Equal(Default, stored.PaymentMethod);
    }

    [Fact]
    public async Task Should_Reject_Inactive_Method_And_Save_Nothing_When_User_Registers()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations", new
        {
            userId = user.Entity.Id,
            eventId = evt.Entity.EventInfoId,
            paymentMethod = Inactive.ToString()
        });

        response.CheckBadRequest();
        Assert.False(await scope.Db.Registrations.AnyAsync(r => r.EventInfoId == evt.Entity.EventInfoId));
    }

    [Fact]
    public async Task Should_Reject_AdminOnly_Method_When_User_Registers()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.PostAsync("/v3/registrations", new
        {
            userId = user.Entity.Id,
            eventId = evt.Entity.EventInfoId,
            paymentMethod = AdminOnly.ToString()
        });

        response.CheckBadRequest();
        Assert.False(await scope.Db.Registrations.AnyAsync(r => r.EventInfoId == evt.Entity.EventInfoId));
    }

    [Fact]
    public async Task Should_Allow_AdminOnly_Method_When_Org_Admin_Registers_Someone()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.PostAsync($"/v3/registrations?orgId={org.Entity.OrganizationId}", new
        {
            userId = user.Entity.Id,
            eventId = evt.Entity.EventInfoId,
            paymentMethod = AdminOnly.ToString()
        });

        response.CheckOk();
        var stored = await scope.Db.Registrations.AsNoTracking()
            .SingleAsync(r => r.EventInfoId == evt.Entity.EventInfoId);
        Assert.Equal(AdminOnly, stored.PaymentMethod);
    }

    [Fact]
    public async Task Should_Allow_Active_Method_When_Owner_Patches_Registration()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity,
            organizationId: org.Entity.OrganizationId, lastRegistrationDate: InTenDays);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        (await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { paymentMethod = Open.ToString() })).CheckOk();

        Assert.Equal(Open, await StoredAsync(reg.Entity));
    }

    [Fact]
    public async Task Should_Reject_AdminOnly_Method_When_Owner_Patches_Registration()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity,
            organizationId: org.Entity.OrganizationId, lastRegistrationDate: InTenDays);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        await SeedAsync(org.Entity);
        var before = await StoredAsync(reg.Entity);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        (await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { paymentMethod = AdminOnly.ToString() })).CheckBadRequest();

        Assert.Equal(before, await StoredAsync(reg.Entity));
    }

    [Fact]
    public async Task Should_Allow_AdminOnly_Method_When_Org_Admin_Patches_Registration()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        (await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}?orgId={org.Entity.OrganizationId}",
            new { paymentMethod = AdminOnly.ToString() })).CheckOk();

        Assert.Equal(AdminOnly, await StoredAsync(reg.Entity));
    }

    [Fact]
    public async Task Should_Allow_AdminOnly_Method_When_SystemAdmin_Patches_Registration()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        (await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { paymentMethod = AdminOnly.ToString() })).CheckOk();

        Assert.Equal(AdminOnly, await StoredAsync(reg.Entity));
    }

    [Fact]
    public async Task Should_Reject_Inactive_Method_When_SystemAdmin_Puts_Registration()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        await SeedAsync(org.Entity);
        var before = await StoredAsync(reg.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        (await client.PutAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { paymentMethod = Inactive.ToString() })).CheckBadRequest();

        Assert.Equal(before, await StoredAsync(reg.Entity));
    }

    [Fact]
    public async Task Should_Forbid_Admin_Of_Another_Organization_When_Patching_Payment_Method()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, otherOrg.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        await SeedAsync(org.Entity);
        var before = await StoredAsync(reg.Entity);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        (await client.PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}?orgId={otherOrg.Entity.OrganizationId}",
            new { paymentMethod = AdminOnly.ToString() })).CheckForbidden();

        Assert.Equal(before, await StoredAsync(reg.Entity));
    }

    [Fact]
    public async Task Should_Require_Auth_When_Patching_Payment_Method()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var evt = await scope.CreateEventAsync();
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        (await factory.CreateClient().PatchAsync($"/v3/registrations/{reg.Entity.RegistrationId}",
            new { paymentMethod = Open.ToString() })).CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Reject_AdminOnly_Method_When_Owner_Patches_Order()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity,
            organizationId: org.Entity.OrganizationId, lastRegistrationDate: InTenDays);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, paymentProvider: Open);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        (await client.PatchAsync($"/v3/orders/{order.Entity.OrderId}",
            new { paymentMethod = AdminOnly.ToString() })).CheckBadRequest();

        var stored = await scope.Db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == order.Entity.OrderId);
        Assert.Equal(Open, stored.PaymentMethod);
    }

    [Fact]
    public async Task Should_Allow_AdminOnly_Method_When_SystemAdmin_Patches_Order()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, paymentProvider: Open);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        (await client.PatchAsync($"/v3/orders/{order.Entity.OrderId}",
            new { paymentMethod = AdminOnly.ToString() })).CheckOk();

        var stored = await scope.Db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == order.Entity.OrderId);
        Assert.Equal(AdminOnly, stored.PaymentMethod);
    }

    [Fact]
    public async Task Should_Reject_Inactive_Method_When_SystemAdmin_Patches_Order()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var reg = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(reg.Entity, paymentProvider: Open);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        (await client.PatchAsync($"/v3/orders/{order.Entity.OrderId}",
            new { paymentMethod = Inactive.ToString() })).CheckBadRequest();

        var stored = await scope.Db.Orders.AsNoTracking().SingleAsync(o => o.OrderId == order.Entity.OrderId);
        Assert.Equal(Open, stored.PaymentMethod);
    }
}
