import { getTranslations } from 'next-intl/server';

import { apiErrorMessage } from './api-error';
import { readCorrelationIdFromResponse } from './correlation-id';

/** For server actions: the message for a failed SDK call, with the reference on server errors. */
export async function apiErrorFromResponse(
  error: unknown,
  response: Response | undefined,
  fallback: string
): Promise<string> {
  const t = await getTranslations('common.errors');
  return apiErrorMessage(error, fallback, {
    status: response?.status,
    correlationId: response ? readCorrelationIdFromResponse(response) : undefined,
    serverError: reference =>
      reference ? t('serverErrorWithReference', { reference }) : t('serverError'),
  });
}
