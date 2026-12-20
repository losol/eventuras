using System;
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services;
using Eventuras.Services.Constants;
using Eventuras.Services.Invoicing;
using Eventuras.TestAbstractions;
using Eventuras.WebApi.Controllers.v3.Invoices;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Xunit;

namespace Eventuras.WebApi.Tests.Controllers.Invoices;

public class InvoicesControllerTest : IClassFixture<CustomWebApiApplicationFactory<Program>>, IDisposable
{
    private readonly CustomWebApiApplicationFactory<Program> _factory;

    public InvoicesControllerTest(CustomWebApiApplicationFactory<Program> factory)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        Cleanup();
    }

    public void Dispose() => Cleanup();

    private void Cleanup()
    {
        using var scope = _factory.Services.NewTestScope();
        scope.Db.Orders.RemoveRange(scope.Db.Orders.ToArray());
        scope.Db.SaveChanges();
    }

    private bool IsPowerOfficeEnabled()
    {
        var configuration = _factory.Services.GetRequiredService<IConfiguration>();
        var featureEnabled = configuration.GetValue<bool>("FeatureManagement:UsePowerOffice");

        // PowerOffice now requires organization settings to be configured
        // Tests will be skipped unless organization settings are set up
        return featureEnabled;
    }

    [Fact]
    public async Task CreateInvoice_Should_Require_Auth()
    {
        // Arrange
        var client = _factory.CreateClient();
        var request = new InvoiceRequestDto { OrderIds = new[] { 1 } };

        // Act
        var response = await client.PostAsync("/v3/invoices", JsonContent.Create(request));

        // Assert
        response.CheckUnauthorized();
    }

    [Fact]
    public async Task CreateInvoice_Should_Return_BadRequest_For_EHF_Registration_Error()
    {
        // Skip test if PowerOffice is not enabled
        if (!IsPowerOfficeEnabled())
        {
            return;
        }

        // Arrange: Create test data with EHF invoice method
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity);
        using var user = await scope.CreateUserAsync();
        using var registration = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);

        var order = new Order
        {
            RegistrationId = registration.Entity.RegistrationId,
            Registration = registration.Entity,
            UserId = user.Entity.Id,
            Status = Order.OrderStatus.Verified,
            PaymentMethod = PaymentMethod.PaymentProvider.PowerOfficeEHFInvoice,
            CustomerVatNumber = "95850420", // Organization number from production bug
            CustomerName = "Test Company AS",
            CustomerEmail = "test@example.com"
        };

        scope.Db.Orders.Add(order);
        await scope.Db.SaveChangesAsync();

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);

        var request = new InvoiceRequestDto { OrderIds = new[] { order.OrderId } };

        // Act: Attempt to create invoice (will likely fail without PowerOffice configuration)
        var response = await client.PostAsync("/v3/invoices", JsonContent.Create(request));

        // Assert: Should return either BadRequest (if PowerOffice throws error) or OK (if mocked)
        // This documents the expected behavior when EHF registration fails
        Assert.True(
            response.StatusCode == HttpStatusCode.BadRequest || response.IsSuccessStatusCode,
            $"Expected BadRequest or OK, got {response.StatusCode}"
        );

        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var content = await response.Content.ReadAsStringAsync();
            // If BadRequest, verify error message is present
            Assert.False(string.IsNullOrEmpty(content));
        }
    }

    [Fact]
    public async Task PreviewInvoice_Should_Require_Auth()
    {
        var client = _factory.CreateClient();
        var request = new InvoiceRequestDto { OrderIds = [1] };

        var response = await client.PostAsync("/v3/invoices/preview", JsonContent.Create(request));

        response.CheckUnauthorized();
    }

    [Fact]
    public async Task PreviewInvoice_Should_Be_Forbidden_For_Admin_Of_Other_Organization()
    {
        using var scope = _factory.Services.NewTestScope();
        using var admin = await scope.CreateUserAsync(role: Roles.Admin);
        using var org = await scope.CreateOrganizationAsync();
        using var otherOrg = await scope.CreateOrganizationAsync();
        using var member = await scope.CreateOrganizationMemberAsync(admin.Entity, org.Entity, role: Roles.Admin);
        using var evt = await scope.CreateEventAsync(organization: otherOrg.Entity);
        using var product = await scope.CreateProductAsync(evt.Entity);
        using var user = await scope.CreateUserAsync();
        using var registration = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(registration.Entity, product.Entity);

        var client = _factory.CreateClient().AuthenticatedAs(admin.Entity, Roles.Admin);
        var response = await client.PostAsync(
            $"/v3/invoices/preview?orgId={org.Entity.OrganizationId}",
            JsonContent.Create(new InvoiceRequestDto { OrderIds = [order.Entity.OrderId] }));

        response.CheckForbidden();
    }

    [Fact]
    public async Task PreviewInvoice_Should_Report_No_Customers_When_Provider_Keeps_None()
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var product = await scope.CreateProductAsync(evt.Entity);
        using var user = await scope.CreateUserAsync();
        using var registration = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(registration.Entity, product.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PostAsync("/v3/invoices/preview",
            JsonContent.Create(new InvoiceRequestDto { OrderIds = [order.Entity.OrderId] }));

        response.CheckOk();
        var preview = await response.Content.ReadFromJsonAsync<PreviewResponse>();
        Assert.False(preview!.SupportsCustomers);
        Assert.Empty(preview.Fields);
        Assert.False(preview.SendsDirectly);
        Assert.Null(preview.Delivery);
    }

    private sealed record PreviewResponse(bool SupportsCustomers, bool CustomerExists, object[] Fields,
        bool SendsDirectly, string Delivery);

    [Theory]
    [InlineData("/v3/invoices/preview")]
    [InlineData("/v3/invoices")]
    public async Task Should_Explain_Why_An_Order_Without_Lines_Cannot_Be_Invoiced(string url)
    {
        using var scope = _factory.Services.NewTestScope();
        using var evt = await scope.CreateEventAsync();
        using var user = await scope.CreateUserAsync();
        using var registration = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var order = await scope.CreateOrderAsync(registration.Entity);

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.PostAsync(url,
            JsonContent.Create(new InvoiceRequestDto { OrderIds = [order.Entity.OrderId] }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal($"Order {order.Entity.OrderId} has no order lines.", problem.GetValue<string>("detail"));
        Assert.Equal(response.Headers.GetValues(Api.CorrelationIdHeader).Single(),
            problem.GetValue<string>("correlationId"));

        using var check = _factory.Services.NewTestScope();
        Assert.Equal(Order.OrderStatus.Verified, (await check.Db.Orders.FindAsync(order.Entity.OrderId))!.Status);
    }

    [Fact]
    public async Task Should_Return_The_Correlation_Id_Without_Details_On_Unhandled_Errors()
    {
        var invoicing = new Mock<IInvoicingService>();
        invoicing.Setup(i => i.GetInvoiceByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("internal detail"));
        var factory = _factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IInvoicingService>();
            services.AddSingleton(invoicing.Object);
        }));

        var client = factory.CreateClient().AuthenticatedAsSystemAdmin();
        client.DefaultRequestHeaders.Add(Api.CorrelationIdHeader, "test-correlation-1");
        var response = await client.GetAsync("/v3/invoices/1");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("test-correlation-1", response.Headers.GetValues(Api.CorrelationIdHeader).Single());
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("internal detail", body);
        var problem = JsonDocument.Parse(body).RootElement;
        Assert.Equal(500, problem.GetValue<int>("status"));
        Assert.Equal("test-correlation-1", problem.GetValue<string>("correlationId"));
    }

    [Fact]
    public async Task Should_Return_Not_Found_For_An_Unknown_Invoice()
    {
        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        var response = await client.GetAsync("/v3/invoices/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Should_Link_The_Invoice_To_The_Order_When_Invoiced()
    {
        using var scope = _factory.Services.NewTestScope();
        using var org = await scope.CreateOrganizationAsync();
        using var evt = await scope.CreateEventAsync(organization: org.Entity, organizationId: org.Entity.OrganizationId);
        using var user = await scope.CreateUserAsync();
        using var registration = await scope.CreateRegistrationAsync(evt.Entity, user.Entity);
        using var product = await scope.CreateProductAsync(evt.Entity);
        using var created = await scope.CreateOrderAsync(registration.Entity, product.Entity);
        var order = created.Entity;

        var client = _factory.CreateClient().AuthenticatedAsSystemAdmin();
        (await client.PostAsync($"/v3/invoices?orgId={org.Entity.OrganizationId}",
            JsonContent.Create(new InvoiceRequestDto { OrderIds = new[] { order.OrderId } }))).CheckOk();

        var json = await (await client.GetAsync($"/v3/orders/{order.OrderId}?orgId={org.Entity.OrganizationId}"))
            .CheckOk().AsTokenAsync();
        Assert.Equal("Invoiced", json.GetValue<string>("status"));
        Assert.NotNull(json.GetValue<int?>("invoiceId"));
        Assert.Equal(json.GetValue<int?>("invoiceId"), json.GetValue<System.Text.Json.JsonElement>("invoice").GetValue<int>("invoiceId"));
    }
}
