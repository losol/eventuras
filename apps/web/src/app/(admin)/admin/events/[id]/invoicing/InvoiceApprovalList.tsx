'use client';

import { useLocale, useTranslations } from 'next-intl';

import { formatPrice } from '@eventuras/core/currency';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Card } from '@eventuras/ratio-ui/core/Card';
import { DescriptionList } from '@eventuras/ratio-ui/core/DescriptionList';
import { Heading } from '@eventuras/ratio-ui/core/Heading';
import { Panel, type PanelStatus } from '@eventuras/ratio-ui/core/Panel';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { Stack } from '@eventuras/ratio-ui/layout/Stack';

import type { InvoicePreviewDto, OrderDto } from '@/lib/eventuras-sdk';

import { FieldChoices, needsReview } from './customerFieldChoices';
import { CustomerFieldReview } from './CustomerFieldReview';
import {
  canSend,
  invoiceCustomer,
  isHandled,
  type SendResult,
  type SendStatus,
} from './invoiceApproval';
import { type DeliveryChannel, directDelivery } from './invoiceDelivery';
import { OrderLines } from '../../../orders/OrderDetails';

export type InvoiceApprovalListProps = {
  orders: OrderDto[];
  previews: Record<number, InvoicePreviewDto>;
  choices: Record<number, FieldChoices>;
  results: Record<number, SendResult>;
  /** Orders that could not be previewed, with the reason; they can't be sent. */
  failures: Record<number, string>;
  sendingId: number | null;
  onChoicesChange: (orderId: number, choices: FieldChoices) => void;
  onSend: (order: OrderDto) => void;
};

/** One card per invoice; each is reviewed and sent on its own. */
export function InvoiceApprovalList({
  orders,
  previews,
  choices,
  results,
  failures,
  sendingId,
  onChoicesChange,
  onSend,
}: Readonly<InvoiceApprovalListProps>) {
  const t = useTranslations('admin.economy.invoicing.approve');
  const remaining = orders.filter(
    o => !failures[o.orderId!] && !isHandled(results[o.orderId!])
  ).length;

  return (
    <Stack gap="md">
      <Text>{t('intro')}</Text>
      <Text>{t('remaining', { count: remaining })}</Text>
      {orders.map(order =>
        failures[order.orderId!] ? (
          <PreviewFailedCard
            key={order.orderId}
            order={order}
            message={failures[order.orderId!]!}
          />
        ) : (
          <InvoiceApprovalCard
            key={order.orderId}
            order={order}
            preview={previews[order.orderId!]}
            choices={choices[order.orderId!] ?? {}}
            result={results[order.orderId!]}
            sending={sendingId === order.orderId}
            canSendNow={canSend(results[order.orderId!], sendingId)}
            onChoicesChange={value => onChoicesChange(order.orderId!, value)}
            onSend={() => onSend(order)}
          />
        )
      )}
    </Stack>
  );
}

type InvoiceApprovalCardProps = {
  order: OrderDto;
  preview: InvoicePreviewDto | undefined;
  choices: FieldChoices;
  result: SendResult | undefined;
  sending: boolean;
  canSendNow: boolean;
  onChoicesChange: (choices: FieldChoices) => void;
  onSend: () => void;
};

function InvoiceApprovalCard({
  order,
  preview,
  choices,
  result,
  sending,
  canSendNow,
  onChoicesChange,
  onSend,
}: Readonly<InvoiceApprovalCardProps>) {
  const t = useTranslations('admin.economy.invoicing');
  const locale = useLocale();
  const price = (amount: number) => formatPrice(amount, undefined, locale);
  const customer = invoiceCustomer(order);
  const channel = directDelivery(preview);
  const handled = isHandled(result);
  const headingId = `invoice-approval-${order.orderId}`;

  return (
    <Card as="article" border padding="md" gap="sm" aria-labelledby={headingId}>
      <Card.Header>
        <Heading as="h3" size="sm" id={headingId}>
          {customer.name ?? t('approve.unknownCustomer')} · #{order.orderId}
        </Heading>
      </Card.Header>
      <Card.Body>
        <Stack gap="sm">
          <CustomerDetails order={order} channel={channel} />
          <div className="overflow-x-auto">
            <OrderLines order={order} price={price} />
          </div>
          {!handled && preview && needsReview(preview) && (
            <>
              <Text>{t('differs')}</Text>
              <CustomerFieldReview
                fields={preview.fields ?? []}
                choices={choices}
                onChange={onChoicesChange}
                name={`choice-${order.orderId}`}
              />
            </>
          )}
        </Stack>
      </Card.Body>
      <Card.Footer>
        <output className="min-w-0">{result && <ApprovalResult result={result} />}</output>
        {!handled && (
          <Button
            variant="primary"
            loading={sending}
            disabled={!canSendNow}
            onClick={onSend}
            testId={`invoice-approve-send-${order.orderId}`}
          >
            {channel ? t('approve.send') : t('createDraft')}
          </Button>
        )}
      </Card.Footer>
    </Card>
  );
}

/** An order the accounting system could not check; the admin goes on with the others. */
function PreviewFailedCard({ order, message }: Readonly<{ order: OrderDto; message: string }>) {
  const t = useTranslations('admin.economy.invoicing');
  const customer = invoiceCustomer(order);
  const headingId = `invoice-approval-${order.orderId}`;

  return (
    <Card as="article" border padding="md" gap="sm" aria-labelledby={headingId}>
      <Card.Header>
        <Heading as="h3" size="sm" id={headingId}>
          {customer.name ?? t('approve.unknownCustomer')} · #{order.orderId}
        </Heading>
      </Card.Header>
      <Card.Body>
        <Panel status="error" accent="flush">
          <p>{t('previewFailed')}</p>
          <p>{message}</p>
        </Panel>
      </Card.Body>
    </Card>
  );
}

function CustomerDetails({
  order,
  channel,
}: Readonly<{ order: OrderDto; channel: DeliveryChannel | null }>) {
  const t = useTranslations();
  const customer = invoiceCustomer(order);
  const to = channel === 'ehf' ? customer.orgNumber : customer.email;
  const rows = [
    { term: t('common.order.labels.vatNumber'), value: customer.orgNumber },
    {
      term: t('admin.economy.invoicing.approve.delivery'),
      value: channel
        ? t('admin.economy.invoicing.approve.deliveryTo', { channel, to: to ?? '–' })
        : t('admin.economy.invoicing.draftNotice'),
    },
    { term: t('common.order.labels.invoiceReference'), value: customer.reference },
    { term: t('admin.economy.invoicing.approve.contact'), value: customer.contact },
    { term: t('common.order.labels.participant'), value: customer.participant },
  ].filter(row => Boolean(row.value));

  return (
    <DescriptionList>
      {rows.map(row => (
        <DescriptionList.Description key={row.term} term={row.term}>
          {row.value}
        </DescriptionList.Description>
      ))}
    </DescriptionList>
  );
}

const PANEL_STATUS: Record<SendStatus, PanelStatus> = {
  sent: 'success',
  created: 'success',
  queued: 'info',
  sendFailed: 'warning',
  failed: 'error',
};

function ApprovalResult({ result }: Readonly<{ result: SendResult }>) {
  const t = useTranslations('admin.economy.invoicing.approve');

  return (
    <Panel status={PANEL_STATUS[result.status]} accent="flush">
      <p>{t('result', { status: result.status })}</p>
      {result.message && <p>{result.message}</p>}
      {result.notes?.map(note => (
        <p key={note}>{note}</p>
      ))}
    </Panel>
  );
}
