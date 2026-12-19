'use client';

import type { ReactNode } from 'react';
import { useLocale, useTranslations } from 'next-intl';

import { formatPrice } from '@eventuras/core/currency';
import { formatDate } from '@eventuras/core/datetime';
import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { DescriptionList } from '@eventuras/ratio-ui/core/DescriptionList';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Table } from '@eventuras/ratio-ui/core/Table';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { Link } from '@eventuras/ratio-ui-next/Link';

import type { OrderDto, OrderLineDto } from '@/lib/eventuras-sdk';
import {
  canEditOrder,
  orderBadgeStatus,
  orderStatusLabelKey,
  orderTotals,
} from '@/lib/order-rules';
import { getPaymentMethodLabel } from '@/lib/paymentMethod';

import { InvoicePaymentStatus } from './InvoicePaymentStatus';
import { OrderActionsMenu } from './OrderActionsMenu';
import { OrderComments } from './OrderComments';
import OrderPaymentMethodSelect from './OrderPaymentMethodSelect';

export type OrderDetailsProps = {
  order: OrderDto;
  /** Show admin data (invoice, comments, log) and the actions an admin may take. */
  admin?: boolean;
  /** Rendered inside a drawer: overlays it opens stack on top without a second scrim. */
  inDrawer?: boolean;
  /** Called after the order was changed, so a caller that holds a copy can reload it. */
  onChanged?: () => void;
};

/** An order: status, payer snapshot, lines with VAT and totals, invoice and admin actions. */
export function OrderDetails({
  order,
  admin = false,
  inDrawer = false,
  onChanged,
}: Readonly<OrderDetailsProps>) {
  const t = useTranslations();
  const locale = useLocale();
  const price = (amount: number) => formatPrice(amount, undefined, locale);
  const editable = admin && canEditOrder(order.status);
  const registration = order.registration;
  const event = registration?.event;

  const payer = [
    { term: t('common.order.labels.payer'), value: order.customerName },
    { term: t('common.order.labels.email'), value: order.customerEmail },
    { term: t('common.order.labels.vatNumber'), value: order.customerVatNumber },
    { term: t('common.order.labels.invoiceReference'), value: order.customerInvoiceReference },
  ].filter(row => Boolean(row.value));

  return (
    <div className="space-y-6">
      <DescriptionList>
        <Row term={t('common.order.labels.status')}>
          <Badge status={orderBadgeStatus(order.status)}>
            {t(orderStatusLabelKey(order.status))}
          </Badge>
        </Row>
        {order.time && (
          <Row term={t('common.order.labels.date')}>
            {formatDate(order.time, { locale, showTime: true })}
          </Row>
        )}
        {admin && order.user?.name && (
          <Row term={t('common.order.labels.participant')}>{order.user.name}</Row>
        )}
        {admin && order.registrationId != null && (
          <Row term={t('common.order.labels.registration')}>
            <Link href={`/admin/registrations/${order.registrationId}`}>
              #{order.registrationId}
            </Link>
          </Row>
        )}
        {admin && event?.id != null && (
          <Row term={t('common.order.labels.event')}>
            <Link href={`/admin/events/${event.id}`}>{event.title ?? `#${event.id}`}</Link>
          </Row>
        )}
        {payer.map(row => (
          <Row key={row.term} term={row.term}>
            {row.value}
          </Row>
        ))}
        <Row term={t('common.order.labels.paymentMethod')}>
          {editable ? (
            <OrderPaymentMethodSelect order={order} onUpdate={onChanged} />
          ) : (
            getPaymentMethodLabel(order.paymentMethod) || '–'
          )}
        </Row>
        {admin && (
          <Row term={t('admin.orders.details.invoice')}>
            <InvoiceInfo order={order} onChanged={onChanged} />
          </Row>
        )}
      </DescriptionList>

      <section>
        <Heading as="h3" marginBottom="xs">
          {t('common.order.labels.items')}
        </Heading>
        {(order.items ?? []).length === 0 ? (
          <Text>{t('common.order.labels.noItems')}</Text>
        ) : (
          <div className="overflow-x-auto">
            <OrderLines order={order} price={price} />
          </div>
        )}
      </section>

      {admin && <OrderComments order={order} editable={editable} onSaved={onChanged} />}

      {admin && order.log && (
        <details>
          <summary className="cursor-pointer">{t('admin.orders.details.log')}</summary>
          <pre className="mt-2 text-sm whitespace-pre-wrap">{order.log}</pre>
        </details>
      )}

      {admin && (
        <section aria-label={t('admin.orders.details.actions')}>
          <OrderActionsMenu order={order} inDrawer={inDrawer} onChanged={onChanged} />
        </section>
      )}
    </div>
  );
}

const Row = ({ term, children }: { term: string; children: ReactNode }) => (
  <DescriptionList.Description term={term}>{children}</DescriptionList.Description>
);

function InvoiceInfo({ order, onChanged }: Readonly<{ order: OrderDto; onChanged?: () => void }>) {
  const t = useTranslations('admin.orders.details');
  const invoiceId = order.invoice?.invoiceId ?? order.invoiceId;
  if (invoiceId == null) {
    // Status can say invoiced without a linked invoice, e.g. when set by hand.
    const invoiced = order.status === 'Invoiced' || order.status === 'Refunded';
    return <>{t(invoiced ? 'invoicedWithoutInvoice' : 'notInvoiced')}</>;
  }
  const externalId = order.invoice?.externalInvoiceId;

  return (
    <span className="flex min-w-0 flex-col gap-1">
      <span className="flex flex-wrap items-center gap-2">
        {t('invoiceNumber', { id: invoiceId })}
        {order.invoice && (
          <InvoicePaymentStatus
            invoiceId={invoiceId}
            paid={order.invoice.paid}
            canRefresh={Boolean(externalId)}
            onChanged={onChanged}
          />
        )}
      </span>
      {externalId && (
        <span
          className="truncate max-w-full font-mono text-xs text-(--text-muted)"
          title={externalId}
        >
          {t('externalId', { id: externalId })}
        </span>
      )}
    </span>
  );
}

const lineName = (line: OrderLineDto) => {
  const product = line.productName ?? line.product?.name ?? '';
  const variant = line.productVariantName ?? line.productVariant?.name;
  return variant ? `${product} (${variant})` : product;
};

/** The order lines with VAT, and totals in the foot. */
export function OrderLines({
  order,
  price,
}: Readonly<{ order: OrderDto; price: (amount: number) => string }>) {
  const t = useTranslations('common.order.labels');
  const totals = orderTotals(order);
  const number = 'text-right tabular-nums whitespace-nowrap';

  return (
    <Table>
      <Table.Header>
        <Table.Row>
          <Table.HeadCell scope="col">{t('product')}</Table.HeadCell>
          <Table.HeadCell scope="col" className={number}>
            {t('quantity')}
          </Table.HeadCell>
          <Table.HeadCell scope="col" className={number}>
            {t('unitPrice')}
          </Table.HeadCell>
          <Table.HeadCell scope="col" className={number}>
            {t('vat')}
          </Table.HeadCell>
          <Table.HeadCell scope="col" className={number}>
            {t('lineTotal')}
          </Table.HeadCell>
        </Table.Row>
      </Table.Header>
      <Table.Body>
        {(order.items ?? []).map(line => (
          <Table.Row key={line.orderLineId}>
            <Table.Cell>
              <span className="flex flex-wrap items-center gap-2">
                {lineName(line)}
                {line.isRefund && (
                  <Badge variant="soft" status="info">
                    {t('refund')}
                  </Badge>
                )}
              </span>
            </Table.Cell>
            <Table.Cell className={number}>{line.quantity}</Table.Cell>
            <Table.Cell className={number}>{price(line.price ?? 0)}</Table.Cell>
            <Table.Cell className={number}>{line.vatPercent ?? 0} %</Table.Cell>
            <Table.Cell className={number}>{price(line.lineTotal ?? 0)}</Table.Cell>
          </Table.Row>
        ))}
      </Table.Body>
      <Table.Foot>
        <TotalRow label={t('totalExVat')} value={price(totals.exVat)} />
        <TotalRow label={t('vatTotal')} value={price(totals.vat)} />
        <TotalRow label={t('totalIncVat')} value={price(totals.incVat)} strong />
      </Table.Foot>
    </Table>
  );
}

const TotalRow = ({ label, value, strong }: { label: string; value: string; strong?: boolean }) => (
  <Table.Row className={strong ? 'font-semibold' : undefined}>
    <Table.HeadCell scope="row" colSpan={4} className="text-right">
      {label}
    </Table.HeadCell>
    <Table.Cell className="text-right tabular-nums whitespace-nowrap">{value}</Table.Cell>
  </Table.Row>
);

export default OrderDetails;
