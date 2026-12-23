using System;
using Eventuras.Domain;
using NodaTime;

namespace Eventuras.WebApi.Controllers.v3.Notifications;

public enum UserNotificationStatus
{
    Queued,
    Sent,
    Failed
}

/// <summary>
///     A notification as received by one user. Holds no message body beyond a short summary.
/// </summary>
public class UserNotificationDto
{
    private const int SmsSummaryLength = 80;

    public UserNotificationDto(NotificationRecipient recipient)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        var notification = recipient.Notification
                           ?? throw new ArgumentException("Notification must be loaded", nameof(recipient));

        NotificationId = notification.NotificationId;
        NotificationUuid = notification.Uuid;
        Type = notification.Type;
        Summary = notification is EmailNotification email
            ? email.Subject
            : Truncate(notification.Message);
        Created = recipient.Created;
        Sent = recipient.Sent;
        Status = recipient.HasErrors
            ? UserNotificationStatus.Failed
            : recipient.IsSent
                ? UserNotificationStatus.Sent
                : UserNotificationStatus.Queued;
        SentByUserId = notification.CreatedByUserId;
        SentByName = notification.CreatedByUser?.Name;
    }

    public int NotificationId { get; }

    public Guid NotificationUuid { get; }

    public NotificationType Type { get; }

    /// <summary>E-mail subject, or the first 80 characters of an SMS.</summary>
    public string Summary { get; }

    public Instant Created { get; }

    public Instant? Sent { get; }

    public UserNotificationStatus Status { get; }

    public Guid SentByUserId { get; }

    public string SentByName { get; }

    private static string Truncate(string message) =>
        message == null || message.Length <= SmsSummaryLength
            ? message
            : message[..SmsSummaryLength];
}
