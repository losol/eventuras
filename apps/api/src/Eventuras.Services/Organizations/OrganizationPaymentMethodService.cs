using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.Auth;
using Eventuras.Services.BusinessEvents;
using Eventuras.Services.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Eventuras.Services.Organizations;

internal sealed class OrganizationPaymentMethodService : IOrganizationPaymentMethodService
{
    private readonly IOrganizationAccessControlService _accessControl;
    private readonly IBusinessEventService _businessEvents;
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public OrganizationPaymentMethodService(
        ApplicationDbContext db,
        IOrganizationAccessControlService accessControl,
        IBusinessEventService businessEvents,
        IHttpContextAccessor httpContextAccessor)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _accessControl = accessControl ?? throw new ArgumentNullException(nameof(accessControl));
        _businessEvents = businessEvents ?? throw new ArgumentNullException(nameof(businessEvents));
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    public async Task<IReadOnlyList<OrganizationPaymentMethod>> ListAsync(
        Organization organization,
        CancellationToken cancellationToken)
    {
        await _accessControl.CheckOrganizationReadAccessAsync(organization.OrganizationId);

        return await _db.OrganizationPaymentMethods
            .AsNoTracking()
            .Include(m => m.PaymentMethod)
            .Where(m => m.OrganizationUuid == organization.Uuid)
            .OrderBy(m => m.Provider)
            .ToListAsync(cancellationToken);
    }

    public async Task<OrganizationPaymentMethod> UpdateAsync(
        Organization organization,
        PaymentMethod.PaymentProvider provider,
        OrganizationPaymentMethodUpdate update,
        CancellationToken cancellationToken)
    {
        await _accessControl.CheckOrganizationUpdateAccessAsync(organization.OrganizationId);

        if (update.IsDefault && !update.Active)
        {
            throw new InputException("The default payment method must be active.");
        }

        var methods = await _db.OrganizationPaymentMethods
            .Include(m => m.PaymentMethod)
            .Where(m => m.OrganizationUuid == organization.Uuid)
            .ToListAsync(cancellationToken);

        var method = methods.SingleOrDefault(m => m.Provider == provider)
                     ?? throw new NotFoundException($"Payment method {provider} not found.");

        if (update.IsDefault)
        {
            foreach (var other in methods.Where(m => m != method))
            {
                other.IsDefault = false;
            }
        }

        method.Active = update.Active;
        method.AdminOnly = update.AdminOnly;
        method.IsDefault = update.IsDefault;

        _businessEvents.AddEvent(
            BusinessEventSubjects.ForOrganization(organization.Uuid),
            "organization.payment-method.updated",
            $"Payment method {provider}: active={update.Active}, adminOnly={update.AdminOnly}, default={update.IsDefault}",
            organizationUuid: organization.Uuid,
            actorUserUuid: _httpContextAccessor.HttpContext?.User?.GetUserId());

        await _db.SaveChangesAsync(cancellationToken);
        return method;
    }
}
