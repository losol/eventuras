#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.Services.Invoicing;
using Eventuras.TestAbstractions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Eventuras.WebApi.Tests.Controllers.Events;

public class EventInvoicingSetupControllerTest : IClassFixture<CustomWebApiApplicationFactory<Program>>
{
    private readonly FakeProvider _provider = new();
    private readonly WebApplicationFactory<Program> _factory;

    public EventInvoicingSetupControllerTest(CustomWebApiApplicationFactory<Program> factory) =>
        _factory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IInvoicingProvider>();
            services.AddSingleton<IInvoicingProvider>(_provider);
        }));

    private static string Url(int eventId, int? orgId = null) =>
        $"/v3/events/{eventId}/invoicing/setup" + (orgId == null ? "" : $"?orgId={orgId}");

    private async Task<HttpClient> OrgAdminAsync(TestServiceScope scope, Organization org)
    {
        var admin = await scope.CreateUserAsync(role: Roles.Admin);
        await scope.CreateOrganizationMemberAsync(admin.Entity, org, role: Roles.Admin);
        return _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
    }

    private async Task<(EventInfo Event, Product Plain, Product WithVariants, ProductVariant Variant)> SeedAsync(
        TestServiceScope scope, Organization org)
    {
        var evt = (await scope.CreateEventAsync(organization: org, title: "Kurs")).Entity;
        var plain = (await scope.CreateProductAsync(evt, name: "Kursavgift", price: 1500, vatPercent: 0)).Entity;
        plain.SalesAccount = 3000;
        var withVariants = (await scope.CreateProductAsync(evt, name: "Lunsj", price: 200, vatPercent: 15)).Entity;
        var variant = (await scope.CreateProductVariantAsync(withVariants, name: "Vegetar", price: 250,
            vatPercent: 15)).Entity;
        await scope.CreateProductVariantAsync(withVariants, archived: true);
        await scope.CreateProductAsync(evt, archived: true);
        await scope.Db.SaveChangesAsync();
        return (evt, plain, withVariants, variant);
    }

    private async Task<string[]> EventTypesAsync(EventInfo evt)
    {
        using var scope = _factory.Services.NewTestScope();
        return await scope.Db.BusinessEvents.AsNoTracking()
            .Where(e => e.SubjectUuid == evt.Uuid && e.EventType.StartsWith("invoicing.setup."))
            .Select(e => e.EventType).ToArrayAsync();
    }

    private async Task<string?> ProjectCodeAsync(EventInfo evt)
    {
        using var scope = _factory.Services.NewTestScope();
        return (await scope.Db.EventInfos.AsNoTracking().SingleAsync(e => e.EventInfoId == evt.EventInfoId))
            .ProjectCode;
    }

    [Fact]
    public async Task Should_Require_Auth()
    {
        (await _factory.CreateClient().GetAsync(Url(1))).CheckUnauthorized();
        (await _factory.CreateClient().PostAsync(Url(1), null)).CheckUnauthorized();
    }

    [Fact]
    public async Task Should_Be_Forbidden_For_Admin_Of_Other_Organization()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        var (evt, _, _, _) = await SeedAsync(scope, org.Entity);
        var client = await OrgAdminAsync(scope, otherOrg.Entity);
        _provider.Reset();

        (await client.GetAsync(Url(evt.EventInfoId, otherOrg.Entity.OrganizationId))).CheckForbidden();
        (await client.PostAsync(Url(evt.EventInfoId, otherOrg.Entity.OrganizationId), null)).CheckForbidden();

        Assert.Equal(0, _provider.Calls);
        Assert.Empty(_provider.Created);
    }

    [Fact]
    public async Task Should_Be_Forbidden_For_A_Regular_User()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var user = await scope.CreateUserAsync();
        _provider.Reset();

        var response = await _factory.CreateClient().AuthenticatedAs(user.Entity)
            .PostAsync(Url(evt.Entity.EventInfoId, org.Entity.OrganizationId), null);

        response.CheckForbidden();
        Assert.Equal(0, _provider.Calls);
    }

    [Fact]
    public async Task Should_Refuse_When_Another_Organization_Is_Selected_For_System_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        _provider.Reset();

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(evt.Entity.EventInfoId, otherOrg.Entity.OrganizationId), null);

        response.CheckBadRequest();
        Assert.Equal(0, _provider.Calls);
    }

    [Fact]
    public async Task Should_Return_NotFound_For_Unknown_Event()
    {
        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin().GetAsync(Url(987654));

        response.CheckNotFound();
    }

    [Fact]
    public async Task Should_Say_Not_Configured_Without_An_Accounting_System()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var (evt, _, _, _) = await SeedAsync(scope, org.Entity);
        var client = await OrgAdminAsync(scope, org.Entity);
        _provider.Reset();
        _provider.Configured = false;

        var response = await client.GetAsync(Url(evt.EventInfoId, org.Entity.OrganizationId));

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(body.GetProperty("configured").GetBoolean());
        Assert.True(body.GetProperty("ready").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("project").ValueKind);
        Assert.Equal(0, body.GetProperty("products").GetArrayLength());
    }

    [Fact]
    public async Task Should_Show_Missing_Then_Create_It_Once_For_Org_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        var (evt, plain, withVariants, variant) = await SeedAsync(scope, org.Entity);
        var client = await OrgAdminAsync(scope, org.Entity);
        _provider.Reset();
        var plainCode = $"K{plain.ProductId}";
        var variantCode = $"K{withVariants.ProductId}-{variant.ProductVariantId}";

        var before = await client.GetAsync(Url(evt.EventInfoId, org.Entity.OrganizationId));

        before.CheckOk();
        var body = await before.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("configured").GetBoolean());
        Assert.Equal("Fake", body.GetProperty("provider").GetString());
        Assert.False(body.GetProperty("ready").GetBoolean());
        var project = body.GetProperty("project");
        Assert.Equal("Missing", project.GetProperty("state").GetString());
        Assert.Equal($"EV-{evt.EventInfoId}", project.GetProperty("code").GetString());
        var products = body.GetProperty("products").EnumerateArray().ToList();
        Assert.Equal([plainCode, variantCode], products.Select(p => p.GetProperty("code").GetString()));
        Assert.All(products, p => Assert.Equal("Missing", p.GetProperty("state").GetString()));
        Assert.Equal(plain.ProductId, products[0].GetProperty("productId").GetInt32());
        Assert.Equal(JsonValueKind.Null, products[0].GetProperty("productVariantId").ValueKind);
        Assert.Equal("Kursavgift", products[0].GetProperty("name").GetString());
        Assert.Equal(1500m, products[0].GetProperty("price").GetDecimal());
        Assert.Equal(3000, products[0].GetProperty("salesAccount").GetInt32());
        Assert.Equal(variant.ProductVariantId, products[1].GetProperty("productVariantId").GetInt32());
        Assert.Equal("Lunsj (Vegetar)", products[1].GetProperty("name").GetString());
        Assert.Equal(250m, products[1].GetProperty("price").GetDecimal());
        Assert.Equal(15, products[1].GetProperty("vatPercent").GetInt32());
        Assert.Empty(_provider.Created);
        Assert.Null(await ProjectCodeAsync(evt));

        var ensured = await client.PostAsync(Url(evt.EventInfoId, org.Entity.OrganizationId), null);

        ensured.CheckOk();
        body = await ensured.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("ready").GetBoolean());
        Assert.Equal("Exists", body.GetProperty("project").GetProperty("state").GetString());
        Assert.All(body.GetProperty("products").EnumerateArray(),
            p => Assert.Equal("Exists", p.GetProperty("state").GetString()));
        Assert.Equal($"EV-{evt.EventInfoId}", await ProjectCodeAsync(evt));
        Assert.Equal(["invoicing.setup.product.created", "invoicing.setup.product.created",
            "invoicing.setup.project.created"], (await EventTypesAsync(evt)).Order());

        var again = await client.PostAsync(Url(evt.EventInfoId, org.Entity.OrganizationId), null);

        again.CheckOk();
        Assert.True((await again.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ready").GetBoolean());
        Assert.Equal(3, _provider.Created.Count);
        Assert.Equal(3, (await EventTypesAsync(evt)).Length);
    }

    [Fact]
    public async Task Should_Report_A_Disabled_Project_As_Ready_For_System_Admin()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        _provider.Reset();
        _provider.Projects = false;

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(evt.Entity.EventInfoId, org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("ready").GetBoolean());
        Assert.Equal("Disabled", body.GetProperty("project").GetProperty("state").GetString());
        Assert.Null(await ProjectCodeAsync(evt.Entity));
        Assert.Empty(await EventTypesAsync(evt.Entity));
    }

    [Fact]
    public async Task Should_Record_An_Unavailable_Project_Without_The_Provider_Error()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        var client = await OrgAdminAsync(scope, org.Entity);
        _provider.Reset();
        _provider.ProjectsDenied = true;

        var response = await client.PostAsync(Url(evt.Entity.EventInfoId, org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.GetProperty("ready").GetBoolean());
        var project = body.GetProperty("project");
        Assert.Equal("Unavailable", project.GetProperty("state").GetString());
        Assert.Equal("No access to projects.", project.GetProperty("message").GetString());
        Assert.Null(await ProjectCodeAsync(evt.Entity));

        using var check = _factory.Services.NewTestScope();
        var logged = await check.Db.BusinessEvents.AsNoTracking()
            .SingleAsync(e => e.SubjectUuid == evt.Entity.Uuid && e.EventType == "invoicing.setup.project.failed");
        Assert.Contains("Reference:", logged.Message);
        Assert.DoesNotContain("No access", logged.Message);
    }

    [Fact]
    public async Task Should_Keep_A_Project_Code_Set_On_The_Event()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        evt.Entity.ProjectCode = "P-1";
        await scope.Db.SaveChangesAsync();
        _provider.Reset();
        _provider.Existing.Add("P-1");

        var response = await _factory.CreateClient().AuthenticatedAsSystemAdmin()
            .PostAsync(Url(evt.Entity.EventInfoId, org.Entity.OrganizationId), null);

        response.CheckOk();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("P-1", body.GetProperty("project").GetProperty("code").GetString());
        Assert.Equal("P-1", await ProjectCodeAsync(evt.Entity));
        Assert.Empty(_provider.Created);
        Assert.Empty(await EventTypesAsync(evt.Entity));
    }

    // Keeps what it "creates" in memory, like an accounting system would.
    private sealed class FakeProvider : IInvoicingProvider
    {
        public HashSet<string> Existing { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> Created { get; } = [];
        public bool Configured { get; set; } = true;
        public bool Projects { get; set; } = true;
        public bool ProjectsDenied { get; set; }
        public int Calls { get; private set; }

        public void Reset()
        {
            Existing.Clear();
            Created.Clear();
            Configured = true;
            Projects = true;
            ProjectsDenied = false;
            Calls = 0;
        }

        public bool AcceptPaymentProvider(PaymentMethod.PaymentProvider provider) => true;

        public Task<InvoiceResult> CreateInvoiceAsync(InvoiceInfo info) => throw new NotSupportedException();

        public Task<InvoicingSetup> GetSetupAsync(InvoicingSetupRequest request) => Setup(request, false);

        public Task<InvoicingSetup> EnsureSetupAsync(InvoicingSetupRequest request) => Setup(request, true);

        private Task<InvoicingSetup> Setup(InvoicingSetupRequest request, bool create)
        {
            Calls++;
            if (!Configured)
            {
                return Task.FromResult<InvoicingSetup>(null!);
            }

            var code = request.ProjectCode ?? $"EV-{request.Event.Id}";
            var project = !Projects
                ? new ProjectSetup(ProjectSetupState.Disabled, request.ProjectCode, null)
                : ProjectsDenied
                    ? new ProjectSetup(ProjectSetupState.Unavailable, code, null, "No access to projects.")
                    : Ensure(code, create) is var (exists, created)
                        ? new ProjectSetup(exists ? ProjectSetupState.Exists : ProjectSetupState.Missing, code,
                            request.Event.Title, Created: created)
                        : throw new InvalidOperationException();
            var products = request.Products.Select(line =>
            {
                var (exists, created) = Ensure(line.ProductCode, create);
                return new ProductSetup(line.ProductCode, line.SalesAccount ?? 3100,
                    exists ? ProductSetupState.Exists : ProductSetupState.Missing, Created: created);
            }).ToList();
            return Task.FromResult(new InvoicingSetup("Fake", project, products));
        }

        private (bool Exists, bool Created) Ensure(string code, bool create)
        {
            if (Existing.Contains(code))
            {
                return (true, false);
            }

            if (!create)
            {
                return (false, false);
            }

            Existing.Add(code);
            Created.Add(code);
            return (true, true);
        }
    }
}
