'use server';

import { getTranslations } from 'next-intl/server';

import { actionError, actionSuccess, ServerActionResult } from '@eventuras/core-nextjs/actions';
import { Logger } from '@eventuras/logger';

import { apiErrorFromResponse } from '@/lib/api-error-response';
import { getV3Search, type SearchResultDto } from '@/lib/eventuras-sdk';
import { isSearchable, normalizeQuery, QUICK_SEARCH_LIMIT } from '@/lib/search-results';
import { getOrganizationId } from '@/utils/organization';

const logger = Logger.create({
  namespace: 'web:search',
  context: { module: 'searchActions' },
});

/** Quick search for the navbar dialog. Anonymous callers get the public groups only. */
export async function searchSite(
  rawQuery: string,
  limit: number = QUICK_SEARCH_LIMIT
): Promise<ServerActionResult<SearchResultDto>> {
  const query = normalizeQuery(rawQuery);
  if (!isSearchable(query)) return actionSuccess({ groups: [] });

  const t = await getTranslations('common.search');
  try {
    const response = await getV3Search({
      headers: { 'Eventuras-Org-Id': getOrganizationId() },
      query: { Q: query, Limit: limit },
    });

    if (!response.data) {
      logger.warn(
        { error: response.error, status: response.response?.status, queryLength: query.length },
        'Search failed'
      );
      return actionError(await apiErrorFromResponse(response.error, response.response, t('error')));
    }

    return actionSuccess(response.data);
  } catch (error) {
    logger.error({ error, queryLength: query.length }, 'Unexpected error while searching');
    return actionError(t('error'));
  }
}
