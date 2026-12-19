import { getTranslations } from 'next-intl/server';

import { Unauthorized } from '@eventuras/ratio-ui/blocks/Unauthorized';
import { EmptyState } from '@eventuras/ratio-ui/core/EmptyState';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Container } from '@eventuras/ratio-ui/layout/Container';
import { Section } from '@eventuras/ratio-ui/layout/Section';
import { Link } from '@eventuras/ratio-ui-next/Link';

import { AdminListFilters } from '@/components/admin/AdminListFilters';
import FatalError from '@/components/FatalError';
import {
  hasActiveFilters,
  ORDER_STATUS_TABS,
  parseListFilters,
  toListQuery,
} from '@/lib/admin-list-filters';
import { checkAuthorization } from '@/utils/auth/checkAuthorization';

import { getOrders } from './actions';
import OrdersTable from './OrdersTable';
import { fetchEventTitle } from '../actions/events';

type PageProps = {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
};
export default async function AdminOrdersPage({ searchParams }: Readonly<PageProps>) {
  // Check authorization
  const authResult = await checkAuthorization('Admin');
  if (!authResult.authorized) {
    return <Unauthorized />;
  }
  const t = await getTranslations();
  const filters = parseListFilters(await searchParams, ORDER_STATUS_TABS);
  const pageSize = 50;
  const [response, eventTitle] = await Promise.all([
    getOrders(filters.page, pageSize, toListQuery(filters, ORDER_STATUS_TABS)),
    filters.eventId ? fetchEventTitle(filters.eventId) : Promise.resolve(null),
  ]);
  if (!response.ok || !response.data) {
    return (
      <Container>
        <Heading as="h1">{t('admin.orders.page.title')}</Heading>
        <FatalError title="Failed to load orders" description={response.error || 'Unknown error'} />
      </Container>
    );
  }
  const orders = response.data.data ?? [];
  const filtered = hasActiveFilters(filters);
  return (
    <>
      <Container>
        <Heading as="h1">{t('admin.orders.page.title')}</Heading>
      </Container>
      <Section>
        <Container>
          <AdminListFilters
            tabs={Object.keys(ORDER_STATUS_TABS)}
            tabsLabelKey="orderStatus"
            status={filters.status}
            q={filters.q}
            event={filters.eventId ? { id: filters.eventId, title: eventTitle } : undefined}
            listName={t('admin.orders.page.title')}
          />
          {orders.length > 0 ? (
            <OrdersTable
              orders={orders}
              currentPage={filters.page}
              totalPages={response.data.pages}
            />
          ) : (
            <EmptyState
              role="status"
              title={
                filtered
                  ? t('admin.listFilters.empty.orders')
                  : t('admin.listFilters.empty.noOrders')
              }
              action={
                filtered ? (
                  <Link href="/admin/orders" variant="button-outline">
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
