import type { Metadata } from 'next';
import { getTranslations } from 'next-intl/server';

import { Logger } from '@eventuras/logger';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { Container } from '@eventuras/ratio-ui/layout/Container';
import { Section } from '@eventuras/ratio-ui/layout/Section';

import { SearchResultItem } from '@/components/search/SearchResultItem';
import { apiErrorFromResponse } from '@/lib/api-error-response';
import { getV3Search, type SearchResultGroupDto } from '@/lib/eventuras-sdk';
import {
  isSearchable,
  itemKey,
  normalizeQuery,
  SEARCH_MAX_LENGTH,
  SEARCH_MIN_LENGTH,
  SEARCH_PAGE_LIMIT,
  totalHits,
  visibleGroups,
} from '@/lib/search-results';
import { getOrganizationId } from '@/utils/organization';

const logger = Logger.create({
  namespace: 'web:search',
  context: { page: 'SearchPage' },
});

// Results depend on who is signed in.
export const dynamic = 'force-dynamic';

interface SearchPageProps {
  searchParams: Promise<{ q?: string | string[] }>;
}

export async function generateMetadata(): Promise<Metadata> {
  const t = await getTranslations('common.search');
  return { title: t('pageTitle') };
}

type SearchOutcome = { groups: SearchResultGroupDto[]; error?: undefined } | { error: string };

async function runSearch(query: string, fallback: string): Promise<SearchOutcome> {
  try {
    const response = await getV3Search({
      headers: { 'Eventuras-Org-Id': getOrganizationId() },
      query: { Q: query, Limit: SEARCH_PAGE_LIMIT },
    });
    if (!response.data) {
      logger.warn(
        { error: response.error, status: response.response?.status, queryLength: query.length },
        'Search failed'
      );
      return { error: await apiErrorFromResponse(response.error, response.response, fallback) };
    }
    return { groups: visibleGroups(response.data) };
  } catch (error) {
    logger.error({ error, queryLength: query.length }, 'Unexpected error while searching');
    return { error: fallback };
  }
}

export default async function SearchPage({ searchParams }: Readonly<SearchPageProps>) {
  const params = await searchParams;
  const query = normalizeQuery(Array.isArray(params.q) ? params.q[0] : params.q);
  const t = await getTranslations('common.search');
  const labels = { open: t('open'), admin: t('admin') };
  const outcome = isSearchable(query) ? await runSearch(query, t('error')) : null;

  let message: string | null;
  if (!outcome) {
    message = query ? t('minLength', { min: SEARCH_MIN_LENGTH }) : null;
  } else if (outcome.error !== undefined) {
    message = outcome.error;
  } else {
    message =
      outcome.groups.length === 0
        ? t('empty', { query })
        : t('count', { count: totalHits(outcome.groups) });
  }

  return (
    <Section paddingY="lg">
      <Container>
        <Heading as="h1">{t('pageTitle')}</Heading>
        <Text variant="subtle" marginBottom="md">
          {t('pageIntro')}
        </Text>

        <form role="search" method="get" action="/search" className="mb-6 flex gap-2">
          <input
            type="search"
            name="q"
            aria-label={t('label')}
            defaultValue={query}
            minLength={SEARCH_MIN_LENGTH}
            maxLength={SEARCH_MAX_LENGTH}
            required
            placeholder={t('placeholder')}
            className="w-full rounded-lg border border-border-1 bg-transparent px-3 py-2 text-base text-(--text) placeholder:text-(--text-subtle)"
          />
          <Button type="submit" variant="primary">
            {t('submit')}
          </Button>
        </form>

        {message && (
          <output className="mb-6 block text-(--text-subtle)" data-testid="search-page-status">
            {message}
          </output>
        )}

        {outcome?.error === undefined &&
          outcome?.groups.map(group => (
            <section
              key={group.type}
              aria-labelledby={`search-group-${group.type}`}
              className="mb-8"
            >
              <Heading as="h2" size="sm" id={`search-group-${group.type}`} className="mb-1">
                {t('groupHeading', { label: t(`types.${group.type}`), total: group.total })}
              </Heading>
              {group.total > group.items.length && (
                <Text size="sm" variant="subtle" marginBottom="sm">
                  {t('shownOf', { shown: group.items.length, total: group.total })}
                </Text>
              )}
              <ul className="divide-y divide-border-1">
                {group.items.map(item => (
                  <li key={itemKey(item)} className="py-3">
                    <SearchResultItem item={item} inAdmin={false} labels={labels} />
                  </li>
                ))}
              </ul>
            </section>
          ))}
      </Container>
    </Section>
  );
}
