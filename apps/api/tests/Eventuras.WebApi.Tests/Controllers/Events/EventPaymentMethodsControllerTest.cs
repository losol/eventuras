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
using Xunit;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.WebApi.Tests.Controllers.Events;

public class EventPaymentMethodsControllerTest(CustomWebApiApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApiApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record OptionBody(PaymentProvider Provider, string Name, bool AdminOnly, bool IsDefault);

    // A scope of its own, so the test scope doesn't track these rows.
    private async Task SeedAsync(Organization org)
    {
        using var scope = factory.Services.NewTestScope();
        scope.Db.OrganizationPaymentMethods.AddRange(
            new OrganizationPaymentMethod { OrganizationUuid = org.Uuid, Provider = PaymentProvider.PowerOfficeEmailInvoice, Active = true, IsDefault = true },
            new OrganizationPaymentMethod { OrganizationUuid = org.Uuid, Provider = PaymentProvider.StripeDirect, Active = false },
            new OrganizationPaymentMethod { OrganizationUuid = org.Uuid, Provider = PaymentProvider.PowerOfficeEHFInvoice, Active = true, AdminOnly = true });
        await scope.Db.SaveChangesAsync();
    }

    private static async Task<PaymentProvider[]> ProvidersAsync(System.Net.Http.HttpResponseMessage response)
    {
        var body = await response.CheckOk().Content.ReadFromJsonAsync<OptionBody[]>(JsonOptions);
        return body!.Select(o => o.Provider).ToArray();
    }

    [Fact]
    public async Task Should_List_Active_Methods_Without_AdminOnly_When_Anonymous()
    {
        using var scope = factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        await SeedAsync(org.Entity);

        var response = await factory.CreateClient().GetAsync($"/v3/events/{evt.Entity.EventInfoId}/payment-methods");

        Assert.Equal([PaymentProvider.PowerOfficeEmailInvoice], await ProvidersAsync(response));
    }

    [Fact]
    public async Task Should_Leave_Out_AdminOnly_Methods_For_A_Participant()
    {
        using var scope = factory.Services.NewTestScope();
        using var user = await scope.CreateUserAsync();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(user.Entity);
        var response = await client.GetAsync($"/v3/events/{evt.Entity.EventInfoId}/payment-methods");

        Assert.Equal([PaymentProvider.PowerOfficeEmailInvoice], await ProvidersAsync(response));
    }

    [Fact]
    public async Task Should_Include_AdminOnly_Methods_For_An_Admin_Of_The_Organization()
    {
        using var scope = factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.GetAsync($"/v3/events/{evt.Entity.EventInfoId}/payment-methods");

        Assert.Equal([PaymentProvider.PowerOfficeEmailInvoice, PaymentProvider.PowerOfficeEHFInvoice],
            await ProvidersAsync(response));
    }

    [Fact]
    public async Task Should_Leave_Out_AdminOnly_Methods_For_An_Admin_Of_Another_Organization()
    {
        using var scope = factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, otherOrg.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.GetAsync($"/v3/events/{evt.Entity.EventInfoId}/payment-methods");

        Assert.Equal([PaymentProvider.PowerOfficeEmailInvoice], await ProvidersAsync(response));
    }

    [Fact]
    public async Task Should_Include_AdminOnly_Methods_For_A_System_Admin()
    {
        using var scope = factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        await SeedAsync(org.Entity);

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync($"/v3/events/{evt.Entity.EventInfoId}/payment-methods");

        Assert.Contains(PaymentProvider.PowerOfficeEHFInvoice, await ProvidersAsync(response));
    }

    [Fact]
    public async Task Should_Return_Not_Found_For_An_Unknown_Event()
    {
        var response = await factory.CreateClient().GetAsync("/v3/events/999999/payment-methods");
        response.CheckNotFound();
    }
}
