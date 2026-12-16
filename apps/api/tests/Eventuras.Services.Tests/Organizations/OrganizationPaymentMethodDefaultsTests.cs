#nullable enable

using System;
using System.Linq;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.DbInitializers;
using Eventuras.Services.Organizations;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static Eventuras.Domain.PaymentMethod;

namespace Eventuras.Services.Tests.Organizations;

public class OrganizationPaymentMethodDefaultsTests
{
    private static readonly Guid OrgUuid = Guid.CreateVersion7();

    private static ApplicationDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public async Task Should_Copy_The_Global_Methods_To_An_Organization()
    {
        await using var db = CreateDb();
        db.PaymentMethods.AddRange(
            new PaymentMethod { Provider = PaymentProvider.PowerOfficeEmailInvoice, Name = "Epost", Active = true, IsDefault = true },
            new PaymentMethod { Provider = PaymentProvider.PowerOfficeEHFInvoice, Name = "EHF", Active = true, AdminOnly = true });
        db.Organizations.Add(new Organization { Uuid = OrgUuid, Name = "Org" });
        await db.SaveChangesAsync();

        await OrganizationPaymentMethodDefaults.AddMissingAsync(db, OrgUuid);
        await db.SaveChangesAsync();

        var methods = await db.OrganizationPaymentMethods.OrderBy(m => m.Provider).ToListAsync();
        Assert.Equal([PaymentProvider.PowerOfficeEmailInvoice, PaymentProvider.PowerOfficeEHFInvoice],
            methods.Select(m => m.Provider));
        Assert.True(methods[0].Active && methods[0].IsDefault && !methods[0].AdminOnly);
        Assert.True(methods[1].Active && methods[1].AdminOnly && !methods[1].IsDefault);
        Assert.All(methods, m => Assert.Equal(OrgUuid, m.OrganizationUuid));
    }

    [Fact]
    public async Task Should_Keep_The_Organizations_Own_Choices()
    {
        await using var db = CreateDb();
        db.PaymentMethods.AddRange(
            new PaymentMethod { Provider = PaymentProvider.PowerOfficeEmailInvoice, Name = "Epost", Active = true },
            new PaymentMethod { Provider = PaymentProvider.PowerOfficeEHFInvoice, Name = "EHF", Active = true });
        db.Organizations.Add(new Organization { Uuid = OrgUuid, Name = "Org" });
        db.OrganizationPaymentMethods.Add(new OrganizationPaymentMethod
        {
            OrganizationUuid = OrgUuid,
            Provider = PaymentProvider.PowerOfficeEmailInvoice,
            Active = false
        });
        await db.SaveChangesAsync();

        await OrganizationPaymentMethodDefaults.AddMissingAsync(db, OrgUuid);
        await db.SaveChangesAsync();

        var methods = await db.OrganizationPaymentMethods.ToListAsync();
        Assert.Equal(2, methods.Count);
        Assert.False(methods.Single(m => m.Provider == PaymentProvider.PowerOfficeEmailInvoice).Active);
    }

    [Fact]
    public async Task Should_Give_Every_Organization_Its_Methods_When_Seeding()
    {
        await using var db = CreateDb();
        db.Organizations.AddRange(new Organization { Name = "A" }, new Organization { Name = "B" });
        await db.SaveChangesAsync();

        var initializer = new DbInitializer(db);
        await initializer.SeedAsync(runMigrations: false);
        await initializer.SeedAsync(runMigrations: false);

        var globals = await db.PaymentMethods.CountAsync();
        Assert.True(globals > 0);
        Assert.Equal(globals * 2, await db.OrganizationPaymentMethods.CountAsync());
    }
}
