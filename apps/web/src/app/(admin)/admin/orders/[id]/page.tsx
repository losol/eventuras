import { getTranslations } from 'next-intl/server';

import { Logger } from '@eventuras/logger';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Container } from '@eventuras/ratio-ui/layout/Container';
import { Section } from '@eventuras/ratio-ui/layout/Section';

import BusinessEventsTimeline from '@/components/admin/BusinessEventsTimeline';
import { getV3OrdersById } from '@/lib/eventuras-sdk';

import OrderDetails from '../OrderDetails';

const logger = Logger.create({
  namespace: 'web:admin:orders',
  context: { page: 'OrderDetailPage' },
});

type OrderDetailPageProps = {
  params: Promise<{ id: string }>;
};

export default async function OrderDetailPage(props: Readonly<OrderDetailPageProps>) {
  const { id } = await props.params;
  const orderId = Number(id);
  const t = await getTranslations();
  const response = await getV3OrdersById({
    path: { id: orderId },
    query: { IncludeRegistration: true, IncludeUser: true },
  });

  if (!response.data) {
    logger.error({ orderId, error: response.error }, 'Failed to fetch order');
    return (
      <Container>
        <p>{t('admin.orders.labels.notFound')}</p>
      </Container>
    );
  }

  const order = response.data;
  return (
    <>
      <Section className="pb-8">
        <Container>
          <Heading as="h1">
            {t('admin.orders.details.title', { id: order.orderId ?? orderId })}
          </Heading>
        </Container>
      </Section>
      <Section className="py-12">
        <Container>
          <OrderDetails order={order} admin />
          {order.uuid && (
            <div className="mt-6">
              <BusinessEventsTimeline subjectType="order" subjectUuid={order.uuid} />
            </div>
          )}
        </Container>
      </Section>
    </>
  );
}
