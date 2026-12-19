#nullable enable

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.BusinessEvents;
using Eventuras.Services.Exceptions;
using Eventuras.Services.Orders;
using Eventuras.Services.Registrations;
using Eventuras.Services.Registrations.Notifications;
using Eventuras.Services.Users;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using Xunit;

namespace Eventuras.Services.Tests.Registrations;

public class RegistrationManagementServiceTests : IDisposable
{
    private readonly ApplicationDbContext _context;
    private readonly FailingSaveInterceptor _saveInterceptor = new();

    public RegistrationManagementServiceTests()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(_saveInterceptor)
            .Options;

        _context = new ApplicationDbContext(options);
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task CreateRegistrationAsync_ThrowsInvalidOperation_WhenEventAtCapacity_AndEnforceCapacityTrue()
    {
        var eventInfo = MakeFullEvent(maxParticipants: 2, verifiedRegistrations: 2);
        var service = BuildService(eventInfo);
        var userId = Guid.NewGuid();

        var ex = await Assert.ThrowsAsync<InvalidOperationServiceException>(() =>
            service.CreateRegistrationAsync(
                eventInfo.EventInfoId,
                userId,
                new RegistrationOptions { EnforceCapacity = true }));

        Assert.Contains("maximum participant capacity", ex.Message);
    }

    [Fact]
    public async Task CreateRegistrationAsync_BypassesCapacityGate_AndFlipsEventToClosed_WhenEnforceCapacityFalse()
    {
        // Admin path: event is already at max, EnforceCapacity=false lets the
        // overbook through. The post-save flip should still fire and move
        // the event into RegistrationsClosed.
        var eventInfo = MakeFullEvent(maxParticipants: 2, verifiedRegistrations: 2);
        var adminUserId = Guid.NewGuid();
        var businessEvents = new Mock<IBusinessEventService>();
        var service = BuildService(eventInfo, businessEvents: businessEvents);

        var registration = await service.CreateRegistrationAsync(
            eventInfo.EventInfoId,
            adminUserId,
            new RegistrationOptions
            {
                EnforceCapacity = false,
                Verified = true,
            });

        Assert.NotNull(registration);
        Assert.Equal(Registration.RegistrationStatus.Verified, registration.Status);
        Assert.Equal(EventInfo.EventInfoStatus.RegistrationsClosed, eventInfo.Status);
    }

    [Fact]
    public async Task CreateRegistrationAsync_SetsWaitingList_WhenEventIsWaitingList()
    {
        // Even an admin-added (Verified=true) registration defaults to WaitingList when the
        // event itself is on the waiting list, so only the waiting-list email is sent at create.
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        eventInfo.Status = EventInfo.EventInfoStatus.WaitingList;
        var service = BuildService(eventInfo);

        var registration = await service.CreateRegistrationAsync(
            eventInfo.EventInfoId,
            Guid.NewGuid(),
            new RegistrationOptions { Verified = true });

        Assert.Equal(Registration.RegistrationStatus.WaitingList, registration.Status);
    }

    [Fact]
    public async Task CreateRegistrationAsync_EmitsBusinessEvent_WhenEventAutoCloses()
    {
        // When the filling registration triggers the auto-close flip, the
        // service should record an `event.status.changed` business event with
        // the event's UUID as subject — same shape as manual status changes.
        var eventInfo = MakeFullEvent(maxParticipants: 1, verifiedRegistrations: 0);
        var actorUserId = Guid.NewGuid();
        var businessEvents = new Mock<IBusinessEventService>();
        var service = BuildService(eventInfo, callerUserId: actorUserId, businessEvents: businessEvents);

        await service.CreateRegistrationAsync(
            eventInfo.EventInfoId,
            actorUserId,
            new RegistrationOptions { Verified = true });

        Assert.Equal(EventInfo.EventInfoStatus.RegistrationsClosed, eventInfo.Status);
        businessEvents.Verify(s => s.AddEvent(
            It.Is<BusinessEventSubject>(sub => sub.Type == "event" && sub.Uuid == eventInfo.Uuid),
            "event.status.changed",
            It.Is<string>(m => m.Contains("auto") && m.Contains("MaxParticipants")),
            It.IsAny<Guid?>(),
            actorUserId,
            It.IsAny<object?>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateRegistrationAsync_DoesNotEmitBusinessEvent_WhenStatusDoesNotChange()
    {
        // Event already at capacity but already in RegistrationsClosed status —
        // an admin override that lands here shouldn't re-emit a "changed" event
        // because nothing changed.
        var eventInfo = MakeFullEvent(maxParticipants: 1, verifiedRegistrations: 1);
        eventInfo.Status = EventInfo.EventInfoStatus.RegistrationsClosed;
        var businessEvents = new Mock<IBusinessEventService>();
        var service = BuildService(eventInfo, businessEvents: businessEvents);

        await service.CreateRegistrationAsync(
            eventInfo.EventInfoId,
            Guid.NewGuid(),
            new RegistrationOptions
            {
                EnforceCapacity = false,
                Verified = true,
            });

        businessEvents.Verify(s => s.AddEvent(
            It.IsAny<BusinessEventSubject>(),
            "event.status.changed",
            It.IsAny<string>(),
            It.IsAny<Guid?>(),
            It.IsAny<Guid?>(),
            It.IsAny<object?>()),
            Times.Never);
    }

    [Fact]
    public async Task Should_Use_Organization_Default_PaymentMethod_When_Creating_Registration()
    {
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        var service = BuildService(eventInfo);
        var orgUuid = _context.Organizations.Single(o => o.OrganizationId == eventInfo.OrganizationId).Uuid;
        _context.PaymentMethods.Add(new PaymentMethod
        {
            Provider = PaymentMethod.PaymentProvider.EmailInvoice,
            Name = "Email",
            Active = true,
            IsDefault = true
        });
        _context.OrganizationPaymentMethods.AddRange(
            new OrganizationPaymentMethod
            {
                OrganizationUuid = orgUuid,
                Provider = PaymentMethod.PaymentProvider.EmailInvoice,
                Active = true
            },
            new OrganizationPaymentMethod
            {
                OrganizationUuid = orgUuid,
                Provider = PaymentMethod.PaymentProvider.PowerOfficeEmailInvoice,
                Active = true,
                IsDefault = true
            });
        await _context.SaveChangesAsync();

        var registration = await service.CreateRegistrationAsync(eventInfo.EventInfoId, Guid.NewGuid());

        Assert.Equal(PaymentMethod.PaymentProvider.PowerOfficeEmailInvoice, registration.PaymentMethod);
    }

    [Fact]
    public async Task Should_Fall_Back_To_Global_Default_PaymentMethod_When_Organization_Has_None()
    {
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        var service = BuildService(eventInfo);
        _context.PaymentMethods.AddRange(
            new PaymentMethod { Provider = PaymentMethod.PaymentProvider.EmailInvoice, Name = "Email", Active = true },
            new PaymentMethod
            {
                Provider = PaymentMethod.PaymentProvider.StripeInvoice,
                Name = "Stripe",
                Active = true,
                IsDefault = true
            });
        await _context.SaveChangesAsync();

        var registration = await service.CreateRegistrationAsync(eventInfo.EventInfoId, Guid.NewGuid());

        Assert.Equal(PaymentMethod.PaymentProvider.StripeInvoice, registration.PaymentMethod);
    }

    [Fact]
    public async Task Should_Keep_Fallback_PaymentMethod_When_No_Methods_Are_Set_Up()
    {
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        var service = BuildService(eventInfo);

        var registration = await service.CreateRegistrationAsync(eventInfo.EventInfoId, Guid.NewGuid());

        Assert.Equal(PaymentMethod.PaymentProvider.EmailInvoice, registration.PaymentMethod);
    }

    [Theory]
    [InlineData(Registration.RegistrationStatus.Verified)]
    [InlineData(Registration.RegistrationStatus.Cancelled)]
    public async Task Should_Throw_Duplicate_When_User_Already_Has_A_Registration(
        Registration.RegistrationStatus existingStatus)
    {
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        var service = BuildService(eventInfo);
        var userId = Guid.NewGuid();
        _context.Registrations.Add(new Registration
        {
            EventInfoId = eventInfo.EventInfoId,
            UserId = userId,
            Status = existingStatus,
        });
        await _context.SaveChangesAsync();

        await Assert.ThrowsAsync<DuplicateException>(() =>
            service.CreateRegistrationAsync(eventInfo.EventInfoId, userId));
    }

    [Fact]
    public async Task Should_Throw_Duplicate_When_Unique_Index_Rejects_A_Concurrent_Registration()
    {
        // The in-memory provider has no unique index, so the race is simulated at save time.
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        var notifications = new Mock<IRegistrationNotificationService>();
        var service = BuildService(eventInfo, notifications: notifications);
        _saveInterceptor.NextError = UniqueViolation(ApplicationDbContext.RegistrationEventUserIndex);

        await Assert.ThrowsAsync<DuplicateException>(() =>
            service.CreateRegistrationAsync(eventInfo.EventInfoId, Guid.NewGuid()));

        Assert.DoesNotContain(_context.ChangeTracker.Entries<Registration>(),
            entry => entry.State == EntityState.Added);
        notifications.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Should_Not_Hide_Unique_Violations_On_Other_Indexes()
    {
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        var service = BuildService(eventInfo);
        _saveInterceptor.NextError = UniqueViolation("IX_Registrations_Uuid");

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            service.CreateRegistrationAsync(eventInfo.EventInfoId, Guid.NewGuid()));
    }

    [Fact]
    public async Task Should_Throw_Duplicate_When_Reactivating_A_Cancelled_Duplicate()
    {
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        var service = BuildService(eventInfo);
        var (active, cancelled) = await AddActiveAndCancelledAsync(eventInfo);

        cancelled.Status = Registration.RegistrationStatus.Verified;
        var ex = await Assert.ThrowsAsync<DuplicateException>(() => service.UpdateRegistrationAsync(cancelled));

        Assert.Contains($"registration {active.RegistrationId}", ex.Message);
    }

    [Fact]
    public async Task Should_Reactivate_A_Cancelled_Registration_When_No_Other_Is_Active()
    {
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        var service = BuildService(eventInfo);
        var (active, cancelled) = await AddActiveAndCancelledAsync(eventInfo);
        active.Status = Registration.RegistrationStatus.Cancelled;
        await _context.SaveChangesAsync();

        cancelled.Status = Registration.RegistrationStatus.Verified;
        await service.UpdateRegistrationAsync(cancelled);

        Assert.Equal(Registration.RegistrationStatus.Verified,
            (await _context.Registrations.AsNoTracking().SingleAsync(r => r.RegistrationId == cancelled.RegistrationId))
            .Status);
    }

    [Fact]
    public async Task Should_Throw_Duplicate_When_Unique_Index_Rejects_A_Reactivation()
    {
        var eventInfo = MakeFullEvent(maxParticipants: 0, verifiedRegistrations: 0);
        var service = BuildService(eventInfo);
        var (_, cancelled) = await AddActiveAndCancelledAsync(eventInfo);
        cancelled.UserId = Guid.NewGuid();
        await _context.SaveChangesAsync();
        _saveInterceptor.NextError = UniqueViolation(ApplicationDbContext.RegistrationEventUserIndex);

        cancelled.Status = Registration.RegistrationStatus.Verified;
        await Assert.ThrowsAsync<DuplicateException>(() => service.UpdateRegistrationAsync(cancelled));
    }

    private async Task<(Registration Active, Registration Cancelled)> AddActiveAndCancelledAsync(EventInfo eventInfo)
    {
        var userId = Guid.NewGuid();
        var active = new Registration
        {
            EventInfoId = eventInfo.EventInfoId,
            UserId = userId,
            Status = Registration.RegistrationStatus.Verified
        };
        var cancelled = new Registration
        {
            EventInfoId = eventInfo.EventInfoId,
            UserId = userId,
            Status = Registration.RegistrationStatus.Cancelled
        };
        _context.Registrations.AddRange(active, cancelled);
        await _context.SaveChangesAsync();
        return (active, cancelled);
    }

    private static DbUpdateException UniqueViolation(string indexName) =>
        new("Unique violation", new PostgresException(
            "duplicate key value violates unique constraint", "ERROR", "ERROR", "23505",
            constraintName: indexName));

    /// <summary>Throws the given error on the next save, standing in for a database constraint.</summary>
    private sealed class FailingSaveInterceptor : SaveChangesInterceptor
    {
        public DbUpdateException? NextError { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (NextError is { } error)
            {
                NextError = null;
                throw error;
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private static EventInfo MakeFullEvent(int maxParticipants, int verifiedRegistrations)
    {
        var eventInfo = new EventInfo
        {
            EventInfoId = 42,
            Title = "Test Event",
            Status = EventInfo.EventInfoStatus.RegistrationsOpen,
            MaxParticipants = maxParticipants,
            Registrations = Enumerable.Range(0, verifiedRegistrations)
                .Select(_ => new Registration
                {
                    EventInfoId = 42,
                    UserId = Guid.NewGuid(),
                    Status = Registration.RegistrationStatus.Verified,
                })
                .ToList(),
            Products = new System.Collections.Generic.List<Product>(),
        };
        return eventInfo;
    }

    private RegistrationManagementService BuildService(
        EventInfo eventInfo,
        Guid? callerUserId = null,
        Mock<IBusinessEventService>? businessEvents = null,
        Mock<IRegistrationNotificationService>? notifications = null)
    {
        // Seed the organisation first so eventInfo.OrganizationId is stable
        // before any downstream consumer (the retrieval mock, the service)
        // observes it.
        SeedOrganizationFor(eventInfo);

        var eventInfoRetrieval = ServiceMocks.MockEventInfoRetrievalService(out _, eventInfo);

        var userRetrieval = new Mock<IUserRetrievalService>();
        userRetrieval
            .Setup(u => u.GetUserByIdAsync(It.IsAny<Guid>(), It.IsAny<UserRetrievalOptions?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, UserRetrievalOptions? _, CancellationToken _) => new ApplicationUser
            {
                Id = id,
                Email = "leo@losen.com",
                GivenName = "Leo",
                FamilyName = "Losen",
            });

        var httpContext = new DefaultHttpContext();
        if (callerUserId is { } id)
        {
            // GetUserId() looks for an identity with this auth type — match
            // the production claim shape so the actor UUID propagates.
            httpContext.User = new System.Security.Claims.ClaimsPrincipal(
                new System.Security.Claims.ClaimsIdentity(new[]
                {
                    new System.Security.Claims.Claim(
                        System.Security.Claims.ClaimTypes.NameIdentifier, id.ToString()),
                }, "Eventuras.Database"));
        }

        var httpContextAccessor = new HttpContextAccessor { HttpContext = httpContext };

        return new RegistrationManagementService(
            Mock.Of<IRegistrationAccessControlService>(),
            Mock.Of<IRegistrationRetrievalService>(),
            Mock.Of<IOrderManagementService>(),
            eventInfoRetrieval,
            notifications?.Object ?? Mock.Of<IRegistrationNotificationService>(),
            userRetrieval.Object,
            businessEvents?.Object ?? Mock.Of<IBusinessEventService>(),
            httpContextAccessor,
            NullLogger<RegistrationManagementService>.Instance,
            _context);
    }

    // Persist an Organization so the auto-close emission's DbContext lookup
    // for the tenant UUID resolves to something. Done before any mock or
    // service observes the eventInfo to keep BuildService's responsibilities
    // visible.
    private void SeedOrganizationFor(EventInfo eventInfo)
    {
        if (_context.Organizations.Any(o => o.OrganizationId == eventInfo.OrganizationId))
        {
            return;
        }

        var organization = new Organization
        {
            OrganizationId = eventInfo.OrganizationId == 0 ? 1 : eventInfo.OrganizationId,
            Name = "Test Org",
        };
        _context.Organizations.Add(organization);
        _context.SaveChanges();
        eventInfo.OrganizationId = organization.OrganizationId;
    }
}
