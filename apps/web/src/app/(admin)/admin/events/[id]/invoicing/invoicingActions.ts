'use server';

import { revalidatePath } from 'next/cache';

import { formatApiError } from '@eventuras/core/errors';
import { actionError, actionSuccess, ServerActionResult } from '@eventuras/core-nextjs/actions';
import { Logger } from '@eventuras/logger';

import {
  CustomerField,
  getV3Orders,
  InvoiceFeedbackDto,
  InvoicePreviewDto,
  OrderDto,
  postV3Invoices,
  postV3InvoicesPreview,
} from '@/lib/eventuras-sdk';
import { getOrganizationId } from '@/utils/organization';

const logger = Logger.create({
  namespace: 'web:admin:invoicing',
  context: { module: 'invoicingActions' },
});

/** Verified orders on the event, ready to invoice. */
export async function getInvoiceableOrders(
  eventId: number
): Promise<ServerActionResult<OrderDto[]>> {
  try {
    const organizationId = getOrganizationId();
    const response = await getV3Orders({
      headers: { 'Eventuras-Org-Id': organizationId },
      query: {
        EventId: eventId,
        Status: 'Verified',
        OrganizationId: organizationId,
        IncludeRegistration: true,
        IncludeUser: true,
        Count: 500,
      },
    });

    if (!response.data) {
      logger.error({ eventId, error: response.error }, 'Failed to load orders to invoice');
      return actionError(formatApiError(response.error, 'Failed to load orders'));
    }

    // The list endpoint's response is untyped in the SDK.
    const page = response.data as unknown as { data?: OrderDto[] };
    return actionSuccess(page.data ?? []);
  } catch (error) {
    logger.error({ error, eventId }, 'Unexpected error loading orders to invoice');
    return actionError('An unexpected error occurred');
  }
}

/** The payer's customer in the accounting system, before anything is sent. */
export async function previewInvoice(
  orderId: number
): Promise<ServerActionResult<InvoicePreviewDto>> {
  try {
    const response = await postV3InvoicesPreview({
      headers: { 'Eventuras-Org-Id': getOrganizationId() },
      body: { orderIds: [orderId] },
    });

    if (!response.data) {
      logger.error({ orderId, error: response.error }, 'Failed to preview invoice');
      return actionError(formatApiError(response.error, 'Failed to look up the customer'));
    }

    return actionSuccess(response.data);
  } catch (error) {
    logger.error({ error, orderId }, 'Unexpected error previewing invoice');
    return actionError('An unexpected error occurred');
  }
}

/** Sends the order to the accounting system, overwriting the chosen customer fields. */
export async function sendInvoice(
  eventId: number,
  orderId: number,
  customerFieldsToUpdate: CustomerField[]
): Promise<ServerActionResult<InvoiceFeedbackDto[]>> {
  try {
    const response = await postV3Invoices({
      headers: { 'Eventuras-Org-Id': getOrganizationId() },
      body: { orderIds: [orderId], customerFieldsToUpdate },
    });

    if (!response.data) {
      logger.error({ orderId, error: response.error }, 'Failed to create invoice');
      return actionError(formatApiError(response.error, 'Failed to create invoice'));
    }

    logger.info({ orderId, fields: customerFieldsToUpdate }, 'Invoice sent to accounting system');
    revalidatePath(`/admin/events/${eventId}`);
    return actionSuccess(response.data.feedback ?? [], 'Invoice sent');
  } catch (error) {
    logger.error({ error, orderId }, 'Unexpected error creating invoice');
    return actionError('An unexpected error occurred');
  }
}
