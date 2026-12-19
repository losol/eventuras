using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.DbInitializers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

// Applies pending migrations and seeds reference data, then exits.
//
// Migrating from a short-lived process rather than from the API keeps local
// development the same shape as a deployment: the schema is brought up by a
// separate, controlled step, and the API only ever reads a database that is
// already current. The AppHost runs this to completion before starting the API;
// the Helm chart runs it as a pre-sync Job.
//
// --check: change nothing; exit 1 if migrations are pending. For databases whose
// migrations are applied by hand, so a deploy stops before the API meets an old schema.
var checkOnly = args.Contains("--check");
var builder = Host.CreateApplicationBuilder(args.Where(a => a != "--check").ToArray());

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'DefaultConnection' is not set.");
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString, npgsql => npgsql.UseNodaTime()));
builder.Services.AddScoped<IDbInitializer, DbInitializer>();

var host = builder.Build();
var logger = host.Services.GetRequiredService<ILogger<Program>>();

await using (var scope = host.Services.CreateAsyncScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<IDbInitializer>();
    var pending = (await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()
        .Database.GetPendingMigrationsAsync()).ToList();

    if (checkOnly)
    {
        if (pending.Count == 0)
        {
            logger.LogInformation("Database is up to date");
            return 0;
        }

        logger.LogError(
            "{Count} pending migration(s): {Migrations}. Apply database-migrations.sql, then deploy again",
            pending.Count, string.Join(", ", pending));
        return 1;
    }

    logger.LogInformation("Applying {Count} pending migration(s): {Migrations}",
        pending.Count, string.Join(", ", pending));
    await initializer.SeedAsync(runMigrations: true);
    logger.LogInformation("Database is up to date");

    // The API reads SMTP from organization settings, so development mail only reaches Mailpit
    // once those rows exist. Written here rather than in the seeder because the address is a
    // property of this stack, not of the product; deployments pass nothing and nothing is written.
    var smtpHost = builder.Configuration["DevelopmentSmtp:Host"];
    if (!string.IsNullOrWhiteSpace(smtpHost))
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var organizationId = await db.Organizations
            .OrderBy(o => o.OrganizationId)
            .Select(o => o.OrganizationId)
            .FirstOrDefaultAsync();

        if (organizationId == 0)
        {
            logger.LogWarning("No organization to configure development SMTP for");
        }
        else
        {
            var settings = new Dictionary<string, string>
            {
                ["OrganizationSmtpSettings.Host"] = smtpHost,
                ["OrganizationSmtpSettings.Port"] = builder.Configuration["DevelopmentSmtp:Port"] ?? "1025",
                ["OrganizationSmtpSettings.User"] = string.Empty,
                ["OrganizationSmtpSettings.Password"] = string.Empty,
                ["OrganizationSmtpSettings.FromAddress"] =
                    builder.Configuration["DevelopmentSmtp:FromAddress"] ?? "no-reply@localhost",
                ["OrganizationSmtpSettings.FromName"] =
                    builder.Configuration["DevelopmentSmtp:FromName"] ?? "Eventuras",
                ["OrganizationSmtpSettings.Enabled"] = "true"
            };

            var existing = await db.OrganizationSettings
                .Where(s => s.OrganizationId == organizationId && settings.Keys.Contains(s.Name))
                .ToListAsync();

            foreach (var (name, value) in settings)
            {
                var row = existing.Find(s => s.Name == name);
                if (row == null)
                {
                    db.OrganizationSettings.Add(new OrganizationSetting
                    {
                        OrganizationId = organizationId,
                        Name = name,
                        Value = value
                    });
                }
                else
                {
                    row.Value = value;
                }
            }

            await db.SaveChangesAsync();
            logger.LogInformation(
                "Development SMTP for organization {OrganizationId} points at {Host}",
                organizationId, smtpHost);
        }
    }
}

return 0;

public partial class Program
{
}
