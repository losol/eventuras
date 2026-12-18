'use server';

import { formatApiError } from '@eventuras/core/errors';
import { actionError, actionSuccess, ServerActionResult } from '@eventuras/core-nextjs/actions';
import { Logger } from '@eventuras/logger';

import { readCorrelationIdFromResponse } from '@/lib/correlation-id';
import {
  type OrganizationPaymentMethodDto,
  type OrganizationPaymentMethodFormDto,
  type PaymentProvider,
  putV3OrganizationPaymentMethodsByProvider,
} from '@/lib/eventuras-sdk';
import { getOrganizationId } from '@/utils/organization';

const logger = Logger.create({
  namespace: 'web:admin:payment-methods',
  context: { module: 'actions' },
});

/** Saves the full state of one of the current organization's payment methods. */
export async function updatePaymentMethod(
  provider: PaymentProvider,
  body: OrganizationPaymentMethodFormDto
): Promise<ServerActionResult<OrganizationPaymentMethodDto>> {
  try {
    const organizationId = getOrganizationId();
    const response = await putV3OrganizationPaymentMethodsByProvider({
      path: { provider },
      headers: { 'Eventuras-Org-Id': organizationId },
      body,
    });

    if (!response.data) {
      logger.error(
        { provider, organizationId, input: body, error: response.error },
        'Failed to update payment method'
      );
      return actionError(
        formatApiError(
          response.error,
          'Failed to save the payment method',
          response.response?.status,
          response.response ? readCorrelationIdFromResponse(response.response) : undefined
        )
      );
    }

    logger.info({ provider, organizationId, ...body }, 'Payment method updated');
    return actionSuccess(response.data);
  } catch (error) {
    logger.error({ provider, input: body, error }, 'Unexpected error updating payment method');
    return actionError('An unexpected error occurred');
  }
}
