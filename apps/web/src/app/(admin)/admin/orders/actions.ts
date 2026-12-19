'use server';

import { revalidatePath } from 'next/cache';

import { formatApiError } from '@eventuras/core/errors';
import { actionError, actionSuccess, ServerActionResult } from '@eventuras/core-nextjs/actions';
import { Logger } from '@eventuras/logger';

import { readCorrelationIdFromResponse } from '@/lib/correlation-id';
import { client } from '@/lib/eventuras-client';
import {
  CustomerField,
  deleteV3OrdersById,
  getV3Orders,
  getV3OrdersById,
  type GetV3OrdersData,
  InvoiceFeedbackDto,
  InvoicePaymentStatusDto,
  InvoiceRequestDto,
  OrderDto,
  OrderPatchDto,
  patchV3OrdersById,
  postV3Invoices,
  postV3InvoicesByIdPaymentStatusRefresh,
} from '@/lib/eventuras-sdk';
import { getOrganizationId } from '@/utils/organization';

const logger = Logger.create({
  namespace: 'web:admin:orders',
  context: { module: 'actions' },
});

/** Filter and sort part of the list query; see `toListQuery`. */
export type OrderListQuery = Pick<
  NonNullable<GetV3OrdersData['query']>,
  'Statuses' | 'Search' | 'EventId' | 'Descending'
>;

export interface GetOrdersResult {
  data: OrderDto[];
  pages: number;
  count: number;
}

export async function getOrders(
  page: number = 1,
  pageSize: number = 50,
  filters: OrderListQuery = { Descending: true }
) {
  let organizationId: number | undefined;

  try {
    organizationId = getOrganizationId();

    const { data, error } = await getV3Orders({
      client,
      headers: {
        'Eventuras-Org-Id': organizationId,
      },
      query: {
        OrganizationId: organizationId,
        IncludeUser: true,
        IncludeRegistration: true,
        Page: page,
        Count: pageSize,
        ...filters,
      },
    });

    if (error) {
      logger.error(
        {
          error,
          organizationId,
          page,
          pageSize,
          filters,
        },
        'Failed to fetch orders'
      );
      return {
        ok: false as const,
        error: String(error),
        data: null,
      };
    }

    // Type assertion for the API response structure
    const responseData = data as unknown as GetOrdersResult;

    return {
      ok: true as const,
      data: responseData,
      error: null,
    };
  } catch (error) {
    logger.error(
      {
        error,
        organizationId,
        page,
        pageSize,
      },
      'Unexpected error fetching orders'
    );
    return {
      ok: false as const,
      error: error instanceof Error ? error.message : 'Unknown error',
      data: null,
    };
  }
}

/** Load one order with its registration, user, lines and invoice, for the order drawer. */
export async function getOrderDetail(orderId: number): Promise<ServerActionResult<OrderDto>> {
  try {
    const orgId = getOrganizationId();
    const response = await getV3OrdersById({
      client,
      headers: { 'Eventuras-Org-Id': orgId },
      path: { id: orderId },
      query: { IncludeRegistration: true, IncludeUser: true },
    });

    if (!response.data) {
      logger.error({ orderId, error: response.error }, 'Failed to fetch order');
      return actionError(
        formatApiError(
          response.error,
          'Failed to load order',
          response.response?.status,
          response.response ? readCorrelationIdFromResponse(response.response) : undefined
        )
      );
    }

    return actionSuccess(response.data);
  } catch (error) {
    logger.error({ error, orderId }, 'Unexpected error fetching order');
    return actionError('An unexpected error occurred');
  }
}

/** Cancel an order. DELETE is used because PATCH refuses to leave an editable status. */
export async function cancelOrderAction(orderId: number): Promise<ServerActionResult<void>> {
  logger.info({ orderId }, 'Cancelling order');

  try {
    const orgId = getOrganizationId();
    const response = await deleteV3OrdersById({
      client,
      headers: { 'Eventuras-Org-Id': orgId },
      path: { id: orderId },
    });

    if (!response.response?.ok) {
      logger.error({ orderId, error: response.error }, 'Failed to cancel order');
      return actionError(formatApiError(response.error, 'Failed to cancel order'));
    }

    logger.info({ orderId }, 'Order cancelled');
    revalidatePath('/admin/orders');
    revalidatePath(`/admin/orders/${orderId}`);
    return actionSuccess(undefined);
  } catch (error) {
    logger.error({ error, orderId }, 'Unexpected error cancelling order');
    return actionError('An unexpected error occurred');
  }
}

/**
 * Apply a partial update to an order via PATCH. Callers can pass any subset
 * of the {@link OrderPatchDto} shape (status, comments, paymentMethod).
 */
export async function patchOrder(
  orderId: number,
  patch: OrderPatchDto
): Promise<ServerActionResult<OrderDto>> {
  logger.info({ orderId, fields: Object.keys(patch) }, 'Patching order');

  try {
    const orgId = getOrganizationId();
    const response = await patchV3OrdersById({
      client,
      headers: { 'Eventuras-Org-Id': orgId },
      path: { id: orderId },
      body: patch,
    });

    if (!response.data) {
      logger.error({ orderId, error: response.error }, 'Failed to patch order');
      return actionError(formatApiError(response.error, 'Failed to update order'));
    }

    logger.info({ orderId }, 'Order patched successfully');
    revalidatePath('/admin/orders');
    revalidatePath(`/admin/orders/${orderId}`);
    // Callers supply context-specific success toast text via `result.message ?? '...'`.
    return actionSuccess(response.data);
  } catch (error) {
    logger.error({ error, orderId }, 'Unexpected error patching order');
    return actionError('An unexpected error occurred');
  }
}

/**
 * Narrow helper: flip an order's status to Verified. Thin wrapper over
 * `patchOrder` so existing callers keep working and get the same
 * formatted-error + revalidate behaviour.
 */
export async function verifyOrderAction(orderId: number): Promise<ServerActionResult<OrderDto>> {
  return patchOrder(orderId, { status: 'Verified' });
}

export async function invoiceOrderAction(
  orderId: number,
  customerFieldsToUpdate: CustomerField[] = []
): Promise<ServerActionResult<InvoiceFeedbackDto[]>> {
  logger.info({ orderId }, 'Creating invoice for order...');

  const orgId = getOrganizationId();

  try {
    const invoiceRequest: InvoiceRequestDto = {
      orderIds: [orderId],
      customerFieldsToUpdate,
    };

    const response = await postV3Invoices({
      client,
      headers: { 'Eventuras-Org-Id': orgId },
      body: invoiceRequest,
    });

    if (response.data) {
      logger.info({ orderId }, 'Invoice sent to accounting system successfully');
      revalidatePath('/admin/orders');
      return actionSuccess(response.data.feedback ?? [], 'Invoice sent to accounting system');
    }

    logger.error({ orderId, error: response.error }, 'Failed to create invoice');
    return actionError(formatApiError(response.error, 'Failed to create invoice'));
  } catch (error) {
    logger.error({ error, orderId }, 'Error creating invoice');
    return actionError(error instanceof Error ? error.message : 'An unexpected error occurred');
  }
}

/** Ask the accounting system whether an invoice is paid; the API updates the paid flag. */
export async function refreshPaymentStatus(
  invoiceId: number
): Promise<ServerActionResult<InvoicePaymentStatusDto>> {
  try {
    const orgId = getOrganizationId();
    const response = await postV3InvoicesByIdPaymentStatusRefresh({
      client,
      headers: { 'Eventuras-Org-Id': orgId },
      path: { id: invoiceId },
    });

    if (!response.data) {
      logger.error({ invoiceId, error: response.error }, 'Failed to refresh payment status');
      return actionError(
        formatApiError(
          response.error,
          'Failed to check payment status',
          response.response?.status,
          response.response ? readCorrelationIdFromResponse(response.response) : undefined
        )
      );
    }

    logger.info({ invoiceId, status: response.data.status }, 'Payment status refreshed');
    revalidatePath('/admin/orders');
    return actionSuccess(response.data);
  } catch (error) {
    logger.error({ error, invoiceId }, 'Unexpected error refreshing payment status');
    return actionError('An unexpected error occurred');
  }
}
