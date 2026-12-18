#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Eventuras.Services.Registrations;

/// <summary>The payment methods someone registering for an event may choose.</summary>
public interface IEventPaymentMethodService
{
    /// <summary>Active methods of the event's organization; admin-only ones only for its admins.</summary>
    Task<IReadOnlyList<PaymentMethodOption>> ListSelectableAsync(
        EventInfo eventInfo,
        CancellationToken cancellationToken = default);
}

internal sealed class EventPaymentMethodService : IEventPaymentMethodService
{
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public EventPaymentMethodService(ApplicationDbContext db, IHttpContextAccessor httpContextAccessor)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    public async Task<IReadOnlyList<PaymentMethodOption>> ListSelectableAsync(
        EventInfo eventInfo,
        CancellationToken cancellationToken)
    {
        var organizationUuid = await _db.Organizations
            .AsNoTracking()
            .Where(o => o.OrganizationId == eventInfo.OrganizationId)
            .Select(o => (Guid?)o.Uuid)
            .FirstOrDefaultAsync(cancellationToken);

        var isAdmin = await IsAdminOfAsync(eventInfo.OrganizationId, cancellationToken);
        return await RegistrationPaymentMethods.ListSelectableAsync(_db, organizationUuid, isAdmin, cancellationToken);
    }

    private async Task<bool> IsAdminOfAsync(int organizationId, CancellationToken cancellationToken)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user == null)
        {
            return false;
        }

        if (user.IsSystemAdmin())
        {
            return true;
        }

        var userId = user.GetUserId();
        return user.IsAdmin() && userId != null && await _db.OrganizationMembers
            .AnyAsync(m => m.OrganizationId == organizationId && m.UserId == userId, cancellationToken);
    }
}
