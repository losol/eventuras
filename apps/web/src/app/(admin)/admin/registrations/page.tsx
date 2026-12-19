import { getTranslations } from 'next-intl/server';

import { EmptyState } from '@eventuras/ratio-ui/core/EmptyState';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Container } from '@eventuras/ratio-ui/layout/Container';
import { Section } from '@eventuras/ratio-ui/layout/Section';
import { Link } from '@eventuras/ratio-ui-next/Link';

import { AdminListFilters } from '@/components/admin/AdminListFilters';
import FatalError from '@/components/FatalError';
import {
  hasActiveFilters,
  parseListFilters,
  REGISTRATION_STATUS_TABS,
  toListQuery,
} from '@/lib/admin-list-filters';

import { getRegistrations } from './actions';
import RegistrationsTable from './RegistrationsTable';
import { fetchEventTitle } from '../actions/events';

type PageProps = {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
};
export default async function AdminRegistrationsPage({ searchParams }: Readonly<PageProps>) {
  const t = await getTranslations();
  const filters = parseListFilters(await searchParams, REGISTRATION_STATUS_TABS);
  const pageSize = 50;
  const [response, eventTitle] = await Promise.all([
    getRegistrations(filters.page, pageSize, toListQuery(filters, REGISTRATION_STATUS_TABS)),
    filters.eventId ? fetchEventTitle(filters.eventId) : Promise.resolve(null),
  ]);
  if (!response.ok || !response.data) {
    return (
      <Container>
        <Heading as="h1">{t('common.registrations.page.title')}</Heading>
        <FatalError
          title="Failed to load registrations"
          description={response.error || 'Unknown error'}
        />
      </Container>
    );
  }
  const registrations = response.data.data ?? [];
  const filtered = hasActiveFilters(filters);
  return (
    <>
      <Container>
        <Heading as="h1">{t('common.registrations.page.title')}</Heading>
      </Container>
      <Section>
        <Container>
          <AdminListFilters
            tabs={Object.keys(REGISTRATION_STATUS_TABS)}
            tabsLabelKey="registrationStatus"
            status={filters.status}
            q={filters.q}
            event={filters.eventId ? { id: filters.eventId, title: eventTitle } : undefined}
            listName={t('common.registrations.page.title')}
          />
          {registrations.length > 0 ? (
            <RegistrationsTable
              registrations={registrations}
              currentPage={filters.page}
              totalPages={response.data.pages ?? 0}
            />
          ) : (
            <EmptyState
              role="status"
              title={
                filtered
                  ? t('admin.listFilters.empty.registrations')
                  : t('admin.listFilters.empty.noRegistrations')
              }
              action={
                filtered ? (
                  <Link href="/admin/registrations" variant="button-outline">
                    {t('admin.listFilters.reset')}
                  </Link>
                ) : undefined
              }
            />
          )}
        </Container>
      </Section>
    </>
  );
}
