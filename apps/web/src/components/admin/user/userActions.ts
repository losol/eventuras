'use server';

import { getTranslations } from 'next-intl/server';

import { actionError, actionSuccess, ServerActionResult } from '@eventuras/core-nextjs/actions';
import { Logger } from '@eventuras/logger';

import { apiErrorFromResponse } from '@/lib/api-error-response';
import { client } from '@/lib/eventuras-client';
import {
  getV3NotificationsCapabilities,
  getV3Orders,
  getV3Registrations,
  getV3UsersById,
  getV3UsersByIdNotifications,
  NotificationCapabilitiesDto,
  OrderDto,
  postV3NotificationsEmail,
  postV3NotificationsSms,
  RegistrationDto,
  UserDto,
  UserNotificationDto,
} from '@/lib/eventuras-sdk';
import {
  hasErrors,
  NOTIFICATION_PAGE_SIZE,
  validateEmailDraft,
  validateSmsDraft,
} from '@/lib/user-notification-rules';
import { getOrganizationId } from '@/utils/organization';

const logger = Logger.create({
  namespace: 'web:admin:users',
  context: { module: 'userActions' },
});

/** A section that failed to load is null, so the drawer can say so without hiding the rest. */
export interface UserOverview {
  user: UserDto;
  registrations: { items: RegistrationDto[]; total: number } | null;
  orders: { items: OrderDto[]; total: number } | null;
  /** What the organization can send; null when it could not be checked. */
  capabilities: NotificationCapabilitiesDto | null;
}

/** Newest first; the drawer is a summary, and the full lists are a click away. */
const OVERVIEW_LIMIT = 50;

/**
 * Everything the admin user drawer shows about one person: their profile, and their
 * registrations and orders in the current organization.
 */
export async function getUserOverview(userId: string): Promise<ServerActionResult<UserOverview>> {
  const organizationId = getOrganizationId();
  const orgHeader = { 'Eventuras-Org-Id': organizationId };

  try {
    const [user, registrations, orders, capabilities] = await Promise.all([
      getV3UsersById({ client, path: { id: userId } }),
      getV3Registrations({
        client,
        headers: orgHeader,
        query: {
          UserId: userId,
          IncludeEventInfo: true,
          Count: OVERVIEW_LIMIT,
          Ordering: ['registrationId:desc'],
        },
      }),
      getV3Orders({
        client,
        headers: orgHeader,
        query: {
          UserId: userId,
          OrganizationId: organizationId,
          Count: OVERVIEW_LIMIT,
          Ordering: ['time:desc'],
        },
      }),
      getV3NotificationsCapabilities({ client, headers: orgHeader }),
    ]);

    if (!user.data) {
      logger.error({ userId, error: user.error }, 'Failed to load user for overview');
      return actionError('Could not load the user');
    }
    if (registrations.error) {
      logger.warn(
        { userId, error: registrations.error },
        'Failed to load registrations for overview'
      );
    }
    if (orders.error) {
      logger.warn({ userId, error: orders.error }, 'Failed to load orders for overview');
    }
    if (capabilities.error) {
      logger.warn({ error: capabilities.error }, 'Failed to load notification capabilities');
    }

    // The orders endpoint returns a PageResponseDto<OrderDto> but declares no response
    // type, so the SDK types it `unknown`; the registrations endpoint is typed.
    const orderPage = orders.data as
      | { data?: OrderDto[] | null; total?: number }
      | null
      | undefined;

    return actionSuccess({
      user: user.data,
      registrations: registrations.data
        ? { items: registrations.data.data ?? [], total: registrations.data.total ?? 0 }
        : null,
      orders: orderPage ? { items: orderPage.data ?? [], total: orderPage.total ?? 0 } : null,
      capabilities: capabilities.data ?? null,
    });
  } catch (error) {
    logger.error({ userId, error }, 'Unexpected error loading user overview');
    return actionError('An unexpected error occurred');
  }
}

export interface UserNotificationsPage {
  items: UserNotificationDto[];
  page: number;
  total: number;
}

/** One page of the e-mails and SMS sent to a user from the current organization, newest first. */
export async function getUserNotifications(
  userId: string,
  page = 1
): Promise<ServerActionResult<UserNotificationsPage>> {
  const t = await getTranslations('admin.users.drawer.communication.errors');
  try {
    const response = await getV3UsersByIdNotifications({
      client,
      headers: { 'Eventuras-Org-Id': getOrganizationId() },
      path: { id: userId },
      query: { Page: page, Count: NOTIFICATION_PAGE_SIZE },
    });
    if (!response.data) {
      logger.error({ userId, page, error: response.error }, 'Failed to load user notifications');
      return actionError(
        await apiErrorFromResponse(response.error, response.response, t('historyFailed'))
      );
    }
    return actionSuccess({
      items: response.data.data ?? [],
      page: response.data.page ?? page,
      total: response.data.total ?? 0,
    });
  } catch (error) {
    logger.error({ userId, page, error }, 'Unexpected error loading user notifications');
    return actionError(t('historyFailed'));
  }
}

type NotificationChannel = 'email' | 'sms';

type NotificationResponse = {
  data?: { notificationId?: number } | null;
  error?: unknown;
  response?: Response;
};

const CHANNEL_KEYS = {
  email: { sent: 'emailSent', failed: 'errors.emailFailed', label: 'e-mail' },
  sms: { sent: 'smsSent', failed: 'errors.smsFailed', label: 'SMS' },
} as const;

// Shared by e-mail and SMS; the message text never reaches the logs.
async function sendToUser(
  channel: NotificationChannel,
  userId: string,
  isValid: boolean,
  send: (orgId: number) => Promise<NotificationResponse>
): Promise<ServerActionResult<void>> {
  const t = await getTranslations('admin.users.drawer.communication');
  const keys = CHANNEL_KEYS[channel];
  if (!isValid) return actionError(t('errors.invalidDraft'), 'VALIDATION');

  try {
    const response = await send(getOrganizationId());
    if (!response.data) {
      logger.error(
        { userId, channel, status: response.response?.status, error: response.error },
        `Failed to send ${keys.label} to user`
      );
      return actionError(
        await apiErrorFromResponse(response.error, response.response, t(keys.failed))
      );
    }
    logger.info(
      { userId, channel, notificationId: response.data.notificationId },
      `${keys.label} sent to user`
    );
    return actionSuccess(undefined, t(keys.sent));
  } catch (error) {
    logger.error({ userId, channel, error }, `Unexpected error sending ${keys.label} to user`);
    return actionError(t(keys.failed));
  }
}

/** Sends one e-mail to the user. */
export async function sendEmailToUser(
  userId: string,
  draft: { subject: string; bodyMarkdown: string }
): Promise<ServerActionResult<void>> {
  const valid = !hasErrors(
    validateEmailDraft({ subject: draft.subject, body: draft.bodyMarkdown })
  );
  return sendToUser('email', userId, valid, orgId =>
    postV3NotificationsEmail({
      client,
      headers: { 'Eventuras-Org-Id': orgId },
      body: { subject: draft.subject.trim(), bodyMarkdown: draft.bodyMarkdown.trim(), userId },
    })
  );
}

/** Sends one SMS to the user. */
export async function sendSmsToUser(
  userId: string,
  message: string
): Promise<ServerActionResult<void>> {
  return sendToUser('sms', userId, !hasErrors(validateSmsDraft(message)), orgId =>
    postV3NotificationsSms({
      client,
      headers: { 'Eventuras-Org-Id': orgId },
      body: { message: message.trim(), userId },
    })
  );
}
