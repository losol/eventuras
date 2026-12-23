import type {
  NotificationCapabilitiesDto,
  NotificationType,
  UserDto,
  UserNotificationStatus,
} from '@/lib/eventuras-sdk';

export type NotificationChannel = 'email' | 'sms';

export const EMAIL_SUBJECT_MIN = 3;
export const EMAIL_BODY_MIN = 10;
export const SMS_MESSAGE_MIN = 10;
/** Past this the SMS field warns; sending is still allowed. */
export const SMS_MAX_SEGMENTS = 3;
/** History rows per page in the user drawer. */
export const NOTIFICATION_PAGE_SIZE = 5;

/** Why a channel can't be used for this user, or null when it can. Keys under `communication.unavailable`. */
export type SendUnavailableReason =
  'noEmail' | 'noPhone' | 'noEmailCapability' | 'noSmsCapability' | 'capabilitiesUnknown';

const filled = (value?: string | null) => Boolean(value?.trim());

export function sendUnavailableReason(
  channel: NotificationChannel,
  user: Pick<UserDto, 'email' | 'phoneNumber'>,
  capabilities: NotificationCapabilitiesDto | null
): SendUnavailableReason | null {
  if (channel === 'email' && !filled(user.email)) return 'noEmail';
  if (channel === 'sms' && !filled(user.phoneNumber)) return 'noPhone';
  if (capabilities === null) return 'capabilitiesUnknown';
  if (channel === 'email' && !capabilities.email) return 'noEmailCapability';
  if (channel === 'sms' && !capabilities.sms) return 'noSmsCapability';
  return null;
}

/** Validation keys under `communication.errors`; an empty object means the draft can be sent. */
export type EmailDraftErrors = { subject?: 'subjectTooShort'; body?: 'bodyTooShort' };
export type SmsDraftErrors = { message?: 'messageTooShort' };

export function validateEmailDraft(draft: { subject: string; body: string }): EmailDraftErrors {
  const errors: EmailDraftErrors = {};
  if (draft.subject.trim().length < EMAIL_SUBJECT_MIN) errors.subject = 'subjectTooShort';
  if (draft.body.trim().length < EMAIL_BODY_MIN) errors.body = 'bodyTooShort';
  return errors;
}

export function validateSmsDraft(message: string): SmsDraftErrors {
  return message.trim().length < SMS_MESSAGE_MIN ? { message: 'messageTooShort' } : {};
}

export const hasErrors = (errors: object): boolean => Object.keys(errors).length > 0;

export const notificationStatusBadge = (status?: UserNotificationStatus | null) => {
  switch (status) {
    case 'Sent':
      return 'success' as const;
    case 'Failed':
      return 'error' as const;
    case 'Queued':
      return 'info' as const;
    default:
      return 'neutral' as const;
  }
};

/** Keys under `communication`; unknown values fall back to a neutral label. */
export const notificationStatusLabelKey = (status?: UserNotificationStatus | null) => {
  switch (status) {
    case 'Sent':
      return 'status.sent' as const;
    case 'Failed':
      return 'status.failed' as const;
    case 'Queued':
      return 'status.queued' as const;
    default:
      return 'status.unknown' as const;
  }
};

export const notificationTypeLabelKey = (type?: NotificationType | null) =>
  type === 'Sms' ? ('type.sms' as const) : ('type.email' as const);
