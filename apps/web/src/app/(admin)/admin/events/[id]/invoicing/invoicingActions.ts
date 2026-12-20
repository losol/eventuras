'use server';

import { revalidatePath } from 'next/cache';

import { actionError, actionSuccess, ServerActionResult } from '@eventuras/core-nextjs/actions';
import { Logger } from '@eventuras/logger';

import { apiErrorFromResponse } from '@/lib/api-error-response';
import {
  CustomerField,
  EventInvoicePaymentStatusDto,
  EventInvoicingSetupDto,
  getV3EventsByIdInvoicingSetup,
  getV3Orders,
  InvoiceFeedbackDto,
  InvoicePreviewDto,
  OrderDto,
  postV3EventsByIdInvoicesPaymentStatusRefresh,
  postV3EventsByIdInvoicingSetup,
  postV3Invoices,
  postV3InvoicesPreview,
} from '@/lib/eventuras-sdk';
import { getOrganizationId } from '@/utils/organization';

const logger = Logger.create({
  namespace: 'web:admin:invoicing',
  context: { module: 'invoicingActions' },
});

const PAGE_SIZE = 250;

/** Verified orders on the event, ready to invoice. */
export async function getInvoiceableOrders(
  eventId: number
): Promise<ServerActionResult<OrderDto[]>> {
  return getEventOrders(eventId, 'Verified');
}

/** Orders on the event still in draft, to verify before invoicing. */
export async function getDraftOrders(eventId: number): Promise<ServerActionResult<OrderDto[]>> {
  return getEventOrders(eventId, 'Draft');
}

async function getEventOrders(
  eventId: number,
  status: 'Draft' | 'Verified'
): Promise<ServerActionResult<OrderDto[]>> {
  try {
    const organizationId = getOrganizationId();
    const orders: OrderDto[] = [];

    // The API returns at most 250 per page.
    for (let page = 1; ; page++) {
      const response = await getV3Orders({
        headers: { 'Eventuras-Org-Id': organizationId },
        query: {
          EventId: eventId,
          Status: status,
          OrganizationId: organizationId,
          IncludeRegistration: true,
          IncludeUser: true,
          Page: page,
          Count: PAGE_SIZE,
          // Keep the wizard's oldest-first order; the API now defaults to newest first.
          Descending: false,
        },
      });

      if (!response.data) {
        logger.error({ eventId, page, error: response.error }, 'Failed to load orders to invoice');
        return actionError(
          await apiErrorFromResponse(response.error, response.response, 'Failed to load orders')
        );
      }

      // The list endpoint's response is untyped in the SDK.
      const batch = (response.data as unknown as { data?: OrderDto[] }).data ?? [];
      orders.push(...batch);
      if (batch.length < PAGE_SIZE) return actionSuccess(orders);
    }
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
      return actionError(
        await apiErrorFromResponse(
          response.error,
          response.response,
          'Failed to look up the customer'
        )
      );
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
      return actionError(
        await apiErrorFromResponse(response.error, response.response, 'Failed to create invoice')
      );
    }

    logger.info({ orderId, fields: customerFieldsToUpdate }, 'Invoice sent to accounting system');
    revalidatePath(`/admin/events/${eventId}`);
    return actionSuccess(response.data.feedback ?? [], 'Invoice sent');
  } catch (error) {
    logger.error({ error, orderId }, 'Unexpected error creating invoice');
    return actionError('An unexpected error occurred');
  }
}

/** Check every invoice on the event in the accounting system; the API updates paid flags. */
export async function refreshEventPaymentStatus(
  eventId: number
): Promise<ServerActionResult<EventInvoicePaymentStatusDto>> {
  try {
    const orgId = getOrganizationId();
    const response = await postV3EventsByIdInvoicesPaymentStatusRefresh({
      headers: { 'Eventuras-Org-Id': orgId },
      path: { id: eventId },
    });

    if (!response.data) {
      logger.error({ eventId, error: response.error }, 'Failed to sync invoice payment status');
      return actionError(
        await apiErrorFromResponse(response.error, response.response, 'Failed to sync invoices')
      );
    }

    const { checked, changed, failed } = response.data;
    logger.info({ eventId, checked, changed, failed }, 'Invoice payment status synced');
    revalidatePath(`/admin/events/${eventId}`);
    revalidatePath('/admin/orders');
    return actionSuccess(response.data);
  } catch (error) {
    logger.error({ error, eventId }, 'Unexpected error syncing invoice payment status');
    return actionError('An unexpected error occurred');
  }
}

/** What the event's invoices need in the accounting system: project and products. */
export async function getInvoicingSetup(
  eventId: number
): Promise<ServerActionResult<EventInvoicingSetupDto>> {
  try {
    const response = await getV3EventsByIdInvoicingSetup({
      headers: { 'Eventuras-Org-Id': getOrganizationId() },
      path: { id: eventId },
    });

    if (!response.data) {
      logger.error({ eventId, error: response.error }, 'Failed to check invoicing setup');
      return actionError(
        await apiErrorFromResponse(
          response.error,
          response.response,
          'Failed to check the accounting setup'
        )
      );
    }

    return actionSuccess(response.data);
  } catch (error) {
    logger.error({ error, eventId }, 'Unexpected error checking invoicing setup');
    return actionError('An unexpected error occurred');
  }
}

/** Creates the missing project and products in the accounting system. Safe to repeat. */
export async function createInvoicingSetup(
  eventId: number
): Promise<ServerActionResult<EventInvoicingSetupDto>> {
  try {
    const response = await postV3EventsByIdInvoicingSetup({
      headers: { 'Eventuras-Org-Id': getOrganizationId() },
      path: { id: eventId },
    });

    if (!response.data) {
      logger.error({ eventId, error: response.error }, 'Failed to create invoicing setup');
      return actionError(
        await apiErrorFromResponse(
          response.error,
          response.response,
          'Failed to create the accounting setup'
        )
      );
    }

    const { ready, provider } = response.data;
    logger.info({ eventId, provider, ready }, 'Invoicing setup created');
    return actionSuccess(response.data);
  } catch (error) {
    logger.error({ error, eventId }, 'Unexpected error creating invoicing setup');
    return actionError('An unexpected error occurred');
  }
}
