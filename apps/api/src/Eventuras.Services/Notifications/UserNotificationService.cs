using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Infrastructure;
using Eventuras.Services.Auth;
using Eventuras.Services.BusinessEvents;
using Eventuras.Services.Email;
using Eventuras.Services.Exceptions;
using Eventuras.Services.Organizations;
using Eventuras.Services.Sms;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Eventuras.Services.Notifications;

internal class UserNotificationService(
    ApplicationDbContext context,
    ICurrentOrganizationAccessorService currentOrganizationAccessorService,
    IBusinessEventService businessEventService,
    IHttpContextAccessor httpContextAccessor,
    IEnumerable<IConfigurableEmailSenderComponent> emailSenderComponents,
    IEnumerable<IConfigurableSmsSenderComponent> smsSenderComponents,
    ILogger<UserNotificationService> logger) : IUserNotificationService
{
    public async Task<EmailNotification> CreateEmailNotificationForUserAsync(
        Guid userId,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        var (org, actorId) = await RequireOrgAdminAsync(cancellationToken);
        var user = await RequireContactableUserAsync(userId, org, cancellationToken);

        var recipient = NotificationRecipient.Email(user)
                        ?? throw new InputException("The user has no e-mail address.");

        var notification = new EmailNotification(subject, body)
        {
            CreatedByUserId = actorId,
            OrganizationId = org.OrganizationId,
            Recipients = new List<NotificationRecipient> { recipient }
        };

        return await SaveAsync(notification, user, org, actorId, "user.notification.email.sent",
            $"E-mail sent: {subject}", cancellationToken);
    }

    public async Task<SmsNotification> CreateSmsNotificationForUserAsync(
        Guid userId,
        string message,
        CancellationToken cancellationToken = default)
    {
        var (org, actorId) = await RequireOrgAdminAsync(cancellationToken);
        var user = await RequireContactableUserAsync(userId, org, cancellationToken);

        var recipient = NotificationRecipient.Sms(user)
                        ?? throw new InputException("The user has no phone number.");

        var notification = new SmsNotification(message)
        {
            CreatedByUserId = actorId,
            OrganizationId = org.OrganizationId,
            Recipients = new List<NotificationRecipient> { recipient }
        };

        return await SaveAsync(notification, user, org, actorId, "user.notification.sms.sent",
            "SMS sent", cancellationToken);
    }

    public async Task<Paging<NotificationRecipient>> ListNotificationsForUserAsync(
        Guid userId,
        PagingRequest request,
        CancellationToken cancellationToken = default)
    {
        var (org, _) = await RequireOrgAdminAsync(cancellationToken);
        await RequireContactableUserAsync(userId, org, cancellationToken);

        var query = context.NotificationRecipients
            .AsNoTracking()
            .Include(r => r.Notification)
            .ThenInclude(n => n.CreatedByUser)
            .Where(r => r.RecipientUserId == userId)
            .Where(r => r.Notification.OrganizationId == org.OrganizationId ||
                        (r.Notification.OrganizationId == null &&
                         r.Notification.EventInfo.OrganizationId == org.OrganizationId))
            .OrderByDescending(r => r.Created)
            .ThenByDescending(r => r.RecipientId);

        return await Paging.CreateAsync(query, request, cancellationToken);
    }

    public async Task<NotificationCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default)
    {
        var (org, _) = await RequireOrgAdminAsync(cancellationToken);

        var email = false;
        foreach (var component in emailSenderComponents)
        {
            if (await IsEnabledAsync(() => component.CreateEmailSenderAsync(org.OrganizationId, cancellationToken)))
            {
                email = true;
                break;
            }
        }

        var sms = false;
        foreach (var component in smsSenderComponents)
        {
            if (await IsEnabledAsync(() => component.CreateSmsSenderAsync(org.OrganizationId, cancellationToken)))
            {
                sms = true;
                break;
            }
        }

        return new NotificationCapabilities(email, sms);
    }

    private async Task<bool> IsEnabledAsync<T>(Func<Task<T>> createSender) where T : class
    {
        try
        {
            return await createSender() != null;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Enabled but invalid settings can't send either.
            logger.LogWarning(e, "Sender settings are invalid: {ExceptionMessage}", e.Message);
            return false;
        }
    }

    private async Task<T> SaveAsync<T>(
        T notification,
        ApplicationUser user,
        Organization org,
        Guid actorId,
        string eventType,
        string eventMessage,
        CancellationToken cancellationToken) where T : Notification
    {
        context.Notifications.Add(notification);
        businessEventService.AddEvent(
            BusinessEventSubjects.ForUser(user.Id),
            eventType,
            eventMessage,
            org.Uuid,
            actorId,
            new { NotificationId = notification.Uuid });

        await context.SaveChangesAsync(cancellationToken);
        return notification;
    }

    private async Task<(Organization Org, Guid ActorId)> RequireOrgAdminAsync(CancellationToken cancellationToken)
    {
        var principal = httpContextAccessor.HttpContext?.User;
        if (principal == null || principal.IsAnonymous())
        {
            throw new NotAccessibleException("Authentication required.");
        }

        if (!principal.IsAdmin())
        {
            throw new NotAccessibleException("Admin role required.");
        }

        var actorId = principal.GetUserId()
                      ?? throw new NotAccessibleException("Current user ID is required.");

        var org = await currentOrganizationAccessorService
            .RequireCurrentOrganizationAsync(cancellationToken: cancellationToken);

        if (!principal.IsSystemAdmin())
        {
            var isMember = await context.OrganizationMembers
                .AsNoTracking()
                .AnyAsync(m => m.UserId == actorId && m.OrganizationId == org.OrganizationId, cancellationToken);
            if (!isMember)
            {
                throw new NotAccessibleException("Not an admin member of the selected organization.");
            }
        }

        return (org, actorId);
    }

    private async Task<ApplicationUser> RequireContactableUserAsync(
        Guid userId,
        Organization org,
        CancellationToken cancellationToken)
    {
        // Same answer for unknown users and users outside the org, so existence doesn't leak.
        var user = await context.Users
            .Where(u => u.Id == userId)
            .Where(u => u.OrganizationMembership.Any(m => m.OrganizationId == org.OrganizationId) ||
                        u.Registrations.Any(r => r.EventInfo.OrganizationId == org.OrganizationId))
            .SingleOrDefaultAsync(cancellationToken);

        return user ?? throw new NotAccessibleException("The user is not accessible in the selected organization.");
    }
}
