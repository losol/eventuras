using System;
using System.Threading;
using System.Threading.Tasks;
using Eventuras.Domain;
using Eventuras.Services.Exceptions;

namespace Eventuras.Services.Notifications;

/// <summary>
///     Notifications sent by an admin to one user, scoped to the current organization.
/// </summary>
public interface IUserNotificationService
{
    /// <exception cref="NotAccessibleException">The user can't be contacted from the current organization.</exception>
    /// <exception cref="InputException">The user has no e-mail address.</exception>
    Task<EmailNotification> CreateEmailNotificationForUserAsync(
        Guid userId,
        string subject,
        string body,
        CancellationToken cancellationToken = default);

    /// <exception cref="NotAccessibleException">The user can't be contacted from the current organization.</exception>
    /// <exception cref="InputException">The user has no phone number.</exception>
    Task<SmsNotification> CreateSmsNotificationForUserAsync(
        Guid userId,
        string message,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///     Lists recipient rows for the user in the current organization, newest first,
    ///     with the notification and its sender loaded.
    /// </summary>
    Task<Paging<NotificationRecipient>> ListNotificationsForUserAsync(
        Guid userId,
        PagingRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    ///     Which channels have a sender enabled in the current organization's settings.
    /// </summary>
    Task<NotificationCapabilities> GetCapabilitiesAsync(CancellationToken cancellationToken = default);
}

public sealed record NotificationCapabilities(bool Email, bool Sms);
