'use server';

import { revalidatePath } from 'next/cache';

import { formatApiError } from '@eventuras/core/errors';
import { actionError, actionSuccess, ServerActionResult } from '@eventuras/core-nextjs/actions';
import { Logger } from '@eventuras/logger';

import { putV3OrganizationsByOrganizationIdSettings } from '@/lib/eventuras-sdk';
import { getOrganizationId } from '@/utils/organization';

const logger = Logger.create({
  namespace: 'web:admin:system',
  context: { module: 'organizationSettingsActions' },
});

/** Stores one setting. A blank value clears it. The value itself is never logged. */
export async function updateOrganizationSetting(
  name: string,
  value: string
): Promise<ServerActionResult<void>> {
  try {
    const organizationId = getOrganizationId();
    const response = await putV3OrganizationsByOrganizationIdSettings({
      path: { organizationId },
      body: { name, value },
    });

    if (response.error) {
      logger.error({ name, organizationId, error: response.error }, 'Failed to update setting');
      return actionError(formatApiError(response.error, 'Failed to save the setting'));
    }

    logger.info({ name, organizationId, cleared: value.trim() === '' }, 'Setting updated');
    revalidatePath('/admin/system');
    return actionSuccess(undefined);
  } catch (error) {
    logger.error({ name, error }, 'Unexpected error updating setting');
    return actionError('An unexpected error occurred');
  }
}
