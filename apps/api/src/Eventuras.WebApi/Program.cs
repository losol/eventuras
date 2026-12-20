using System;
using System.IO;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Asp.Versioning;
using Asp.Versioning.ApiExplorer;
using Eventuras.Infrastructure.HealthChecks;
using Eventuras.ServiceDefaults;
using Eventuras.Services;
using Eventuras.Services.BackgroundJobs;
using Eventuras.Services.Certificates;
using Eventuras.Services.Constants;
using Eventuras.Services.DbInitializers;
using Eventuras.Services.Notifications;
using Eventuras.WebApi;
using Eventuras.WebApi.Auth;
using Eventuras.WebApi.Config;
using Eventuras.WebApi.Constants;
using Eventuras.WebApi.Extensions;
using Eventuras.WebApi.Filters;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Remove default Console/Debug providers before ServiceDefaults re-adds OpenTelemetry logging.
// Serilog writes the console output; OTEL stays registered for log export to infra.
builder.Logging.ClearProviders();

builder.AddServiceDefaults();

// Configure Serilog (reads from appsettings.json "Serilog" section).
// writeToProviders: true forwards Serilog events to the OpenTelemetry logging provider
// registered by ServiceDefaults, so logs are both written to stdout and exported via OTEL.
builder.Host.UseSerilog((context, config) =>
    config.ReadFrom.Configuration(context.Configuration), writeToProviders: true);

// Get configuration
var features = GetFeatureManagement(builder.Configuration);

// Configure Sentry. Enabled by the FeatureManagement:UseSentry flag; a DSN
// (Sentry:Dsn) must also be configured for events to actually be sent.
if (features.UseSentry)
{
    builder.WebHost.UseSentry();
}
var appSettings = GetAppSettings(builder.Configuration);
if (!DisplayTimeZone.Configure(appSettings.TimeZone))
{
    Log.Warning(
        "AppSettings.TimeZone '{TimeZone}' is not a valid IANA zone id; falling back to {Default}",
        appSettings.TimeZone, DisplayTimeZone.Current.Id);
}

// Configure JSON serializer options shared by MVC and the OpenAPI schema generator.
// Microsoft.AspNetCore.OpenApi reads the Minimal API JSON options (ConfigureHttpJsonOptions),
// not MVC's. Mirroring the converters in both keeps runtime serialization and the
// generated OpenAPI spec in sync — without this, the spec would emit enums as
// { "type": "integer" } even though the API serialises them as strings.
// See https://github.com/dotnet/aspnetcore/issues/61303
static void ConfigureJsonSerializer(System.Text.Json.JsonSerializerOptions options)
{
    options.ReferenceHandler = ReferenceHandler.IgnoreCycles;
    options.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
    options.Converters.Add(new LocalDateConverter());
    options.Converters.Add(new JsonStringEnumConverter());
}

// Configure dependency injection container
builder.Services.AddControllers(options =>
    {
        options.Filters.Add<ValidationFilter>();
        options.Filters.Add<HttpResponseExceptionFilter>();
    })
    .AddJsonOptions(j => ConfigureJsonSerializer(j.JsonSerializerOptions));

builder.Services.ConfigureHttpJsonOptions(j => ConfigureJsonSerializer(j.SerializerOptions));

// Configure data protection if folder is set
if (!string.IsNullOrEmpty(appSettings.DataProtectionKeysFolder))
{
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(appSettings.DataProtectionKeysFolder));
}


builder.Services.AddRazorPages();

// Skip EF configuration for IntegrationTests - tests will configure their own DbContext
if (!builder.Environment.IsEnvironment("IntegrationTests"))
{
    builder.Services.ConfigureEf();
}

builder.Services.ConfigureDbInitializationStrategy();
builder.Services.ConfigureAuthorizationPolicies(builder.Configuration);
builder.Services.AddAnonymousRateLimiting(builder.Configuration);
builder.Services.AddEmailServices();
builder.Services.AddSmsServices();
builder.Services.AddInvoicingServices(builder.Configuration, features);
builder.Services.AddApplicationServices(builder.Configuration);
builder.Services.AddMemoryCache();
builder.Services.Configure<AuthSettings>(builder.Configuration.GetSection("Auth"));

// Problem Details for unhandled exceptions. Populates `traceId` and `correlationId` from the
// correlation ID and re-sets the X-Correlation-Id response header after
// ASP.NET's exception middleware clears response state — so clients can
// still look the failure up in logs.
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        var correlationId = ctx.HttpContext.TraceIdentifier;
        ctx.ProblemDetails.Extensions["traceId"] = correlationId;
        ctx.ProblemDetails.Extensions["correlationId"] = correlationId;
        ctx.HttpContext.Response.Headers[Api.CorrelationIdHeader] = correlationId;
    };
});

builder.Services.AddCors(options =>
{
    var origins =
        appSettings.AllowedOrigins.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    options.AddDefaultPolicy(corsBuilder => corsBuilder
        .WithOrigins(origins)
        .AllowAnyHeader()
        .WithExposedHeaders(Api.OrganizationHeader, Api.CorrelationIdHeader, HeaderNames.RetryAfter)
        .AllowCredentials()
        .AllowAnyMethod());
});

var apiVersioningBuilder = builder.Services.AddApiVersioning(o =>
{
    o.ApiVersionReader = new UrlSegmentApiVersionReader();
    o.DefaultApiVersion = new ApiVersion(3, 0);
});

apiVersioningBuilder
    .AddMvc()
    .AddApiExplorer(o =>
    {
        o.GroupNameFormat = "'v'VVV";
        o.SubstituteApiVersionInUrl = true;
    })
    // One OpenAPI document per API version (currently just v3), named by the
    // group format above, so the spec stays at /openapi/v3.json.
    .AddOpenApi(options =>
    {
        options.Document.AddDocumentTransformer<SetDocumentInfoTransformer>();
        options.Document.AddDocumentTransformer<AddSecuritySchemeTransformer>();
        options.Document.AddOperationTransformer<AddOrganizationHeaderTransformer>();
        options.Document.AddOperationTransformer<RemoveJsonPatchContentTypeTransformer>();
        options.Document.AddOperationTransformer<AddRateLimitResponseTransformer>();
        options.Document.AddSchemaTransformer<NodaTimeSchemaTransformer>();
        options.Document.AddSchemaTransformer<NumericSchemaTransformer>();
    });


// Register background job queue and workers
builder.Services.AddSingleton<IBackgroundJobQueue, BackgroundJobQueue>();
builder.Services.AddHostedService<NotificationBackgroundWorker>();
builder.Services.AddHostedService<CertificateBackgroundWorker>();

var authSettings = builder.Configuration.GetRequiredSection("Auth").Get<AuthSettings>()
    ?? throw new InvalidOperationException("The \"Auth\" configuration section is empty.");
builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearerConfiguration(authSettings.Issuer, authSettings.Audience,
        authSettings.ClientSecret, authSettings.RoleClaimType);

builder.Services.AddSingleton<IAuthorizationHandler, RequireScopeHandler>();

// Diagnostics health checks (e.g. pending migrations) live near their subsystem
// and are registered here. Tagged "diagnostics" → surfaced to admins, kept off
// the probe /health so they can never flip the Kubernetes probes.
builder.Services.AddInfrastructureHealthChecks();

// Finish configuring DI, logging and configuration
var app = builder.Build();

// Configure middleware pipeline — correlation ID first so all requests get it
app.UseMiddleware<CorrelationIdMiddleware>();

// Skip Serilog request logging for /health probes to reduce log noise.
// Health check failures are still logged by AddHealthChecks itself.
app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/health"),
    branch => branch.UseSerilogRequestLogging());

// Production-style exception handler — renders Problem Details (with the
// correlation id and re-applied header). DeveloperExceptionPage is pushed on
// top in dev so contributors see the stack trace; tests get the production body.
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

// OpenAPI spec is always available (needed for SDK generation in CI)
app.MapOpenApi().WithDocumentPerVersion();

// API docs UI is opt-in via configuration
if (features.EnableApiDocs || app.Environment.IsDevelopment())
{
    app.MapScalarApiReference("docs", options =>
    {
        options.Title = "Eventuras API";
        options.OpenApiRoutePattern = "/openapi/v3.json";
    });
}

app.UseHttpsRedirection();
app.UseHsts();
app.UseCors();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapDefaultEndpoints();

// Kubernetes liveness/readiness probe – excludes external dependency checks.
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => !check.Tags.Contains("converto") && !check.Tags.Contains(HealthTags.Diagnostics),
});

// Admin diagnostics: runs the "diagnostics"-tagged checks (e.g. pending
// migrations) and returns per-check JSON for the admin UI. Not used by probes.
app.MapHealthChecks("/health/diagnostics",
    new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
    {
        Predicate = check => check.Tags.Contains(HealthTags.Diagnostics),
        ResponseWriter = HealthReportWriter.WriteJson,
    }).RequireAuthorization(Auth.AdministratorRole);

// Manual diagnostics endpoint – call this to verify Converto is reachable.
// Not used by Kubernetes probes. Requires AdministratorRole to prevent abuse.
app.MapHealthChecks("/health/converto", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("converto"),
}).RequireAuthorization(Auth.AdministratorRole);

// Seed database, run OnStartup builder.Services, etc. Skipped when the build
// is only reading the OpenAPI document out of the app: describing the API must
// not need a database. See the OpenApiDocumentsDirectory target in the csproj.
if (!IsGeneratingOpenApiDocument())
{
    await PreStartupRoutine(app);
}

// Start the server
await app.RunAsync();

return;

// dotnet-getdocument loads this assembly and builds the app to read its OpenAPI
// document, running as GetDocument.Insider rather than as the entry point.
static bool IsGeneratingOpenApiDocument() =>
    Assembly.GetEntryAssembly()?.GetName().Name == "GetDocument.Insider";

static FeatureManagement GetFeatureManagement(IConfiguration configuration)
{
    var settings = new FeatureManagement();
    configuration.GetSection("FeatureManagement").Bind(settings);

    return settings;
}

static AppSettings GetAppSettings(IConfiguration configuration)
{
    var settings = new AppSettings();
    configuration.GetSection("AppSettings").Bind(settings);

    return settings;
}

static async Task PreStartupRoutine(IHost host)
{
    await using var scope = host.Services.CreateAsyncScope();
    var services = scope.ServiceProvider;

    var startupServices = services.GetServices<IStartupService>();
    foreach (var startupService in startupServices)
    {
        startupService.OnStartup();
    }

    var initializer = services.GetRequiredService<IDbInitializer>();
    await initializer.SeedAsync();
}

public partial class Program
{
}
