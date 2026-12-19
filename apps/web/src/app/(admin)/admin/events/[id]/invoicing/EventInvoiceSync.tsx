'use client';

import { useState } from 'react';
import { useRouter } from 'next/navigation';
import { useLocale, useTranslations } from 'next-intl';

import { formatDate } from '@eventuras/core/datetime';
import { Logger } from '@eventuras/logger';
import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Panel } from '@eventuras/ratio-ui/core/Panel';
import { Table } from '@eventuras/ratio-ui/core/Table';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { useToast } from '@eventuras/ratio-ui/toast';

import {
  changedInvoices,
  failedInvoices,
  syncSummary,
  type SyncTranslate,
} from '@/lib/event-invoice-sync';
import type {
  EventInvoicePaymentStatusDto,
  EventInvoicePaymentStatusItemDto,
} from '@/lib/eventuras-sdk';
import { paymentStateBadge } from '@/lib/invoice-payment-status';

import { refreshEventPaymentStatus } from './invoicingActions';

const logger = Logger.create({
  namespace: 'web:admin:invoicing',
  context: { component: 'EventInvoiceSync' },
});

type InvoiceRowsProps = {
  caption: string;
  items: EventInvoicePaymentStatusItemDto[];
  failed?: boolean;
};

const InvoiceRows = ({ caption, items, failed }: InvoiceRowsProps) => {
  const t = useTranslations('admin.economy.invoiceSync');
  const tStatus = useTranslations('admin.orders.details');

  return (
    <Table>
      <Table.Caption>{caption}</Table.Caption>
      <Table.Header>
        <Table.Row>
          <Table.HeadCell scope="col">{t('invoice')}</Table.HeadCell>
          <Table.HeadCell scope="col">{failed ? t('error') : t('status')}</Table.HeadCell>
        </Table.Row>
      </Table.Header>
      <Table.Body>
        {items.map(item => {
          const badge = paymentStateBadge(item.status);
          return (
            <Table.Row key={item.invoiceId}>
              <Table.Cell>
                {item.invoiceNo
                  ? t('invoiceNo', { no: item.invoiceNo })
                  : t('invoiceId', { id: item.invoiceId ?? '' })}
              </Table.Cell>
              <Table.Cell>
                {failed ? (
                  (item.error ?? t('unknownError'))
                ) : (
                  <Badge variant="soft" status={badge.status}>
                    {tStatus(badge.labelKey)}
                  </Badge>
                )}
              </Table.Cell>
            </Table.Row>
          );
        })}
      </Table.Body>
    </Table>
  );
};

type EventInvoiceSyncProps = {
  eventId: number;
};

/** Checks payment status for all of the event's invoices in the accounting system. */
export function EventInvoiceSync({ eventId }: Readonly<EventInvoiceSyncProps>) {
  const t = useTranslations('admin.economy.invoiceSync');
  const locale = useLocale();
  const toast = useToast();
  const router = useRouter();
  const [loading, setLoading] = useState(false);
  const [result, setResult] = useState<EventInvoicePaymentStatusDto | null>(null);
  const translate: SyncTranslate = (key, values) => t(key, values);

  const sync = async () => {
    setLoading(true);
    try {
      const response = await refreshEventPaymentStatus(eventId);
      if (!response.success) {
        logger.warn({ eventId, error: response.error }, 'Invoice sync failed');
        toast.error(response.error.message || t('failed'));
        return;
      }
      const data = response.data;
      setResult(data);
      const summary = syncSummary(data, translate);
      if ((data.failed ?? 0) > 0) toast.warning(summary);
      else toast.success(summary);
      router.refresh();
    } finally {
      setLoading(false);
    }
  };

  const failed = result ? failedInvoices(result) : [];
  const changed = result ? changedInvoices(result) : [];

  return (
    <>
      <Button
        variant="secondary"
        loading={loading}
        isDisabled={loading}
        onPress={sync}
        testId="event-invoice-sync"
      >
        {t('button')}
      </Button>
      {result && (
        <Panel
          status={failed.length > 0 ? 'warning' : 'info'}
          accent="flush"
          size="sm"
          role="status"
          className="w-full"
        >
          <div className="flex flex-col gap-2">
            <Text as="p">{syncSummary(result, translate)}</Text>
            {result.checkedAt && (
              <Text as="p" size="sm" variant="muted">
                {t('checkedAt', { time: formatDate(result.checkedAt, { locale, showTime: true }) })}
              </Text>
            )}
            {failed.length > 0 && (
              <InvoiceRows caption={t('failedCaption')} items={failed} failed />
            )}
            {changed.length > 0 && <InvoiceRows caption={t('changedCaption')} items={changed} />}
          </div>
        </Panel>
      )}
    </>
  );
}
