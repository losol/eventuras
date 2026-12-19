'use client';

import { useState } from 'react';
import { useRouter } from 'next/navigation';
import { useLocale, useTranslations } from 'next-intl';

import { formatPrice } from '@eventuras/core/currency';
import { formatDate } from '@eventuras/core/datetime';
import { Logger } from '@eventuras/logger';
import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { useToast } from '@eventuras/ratio-ui/toast';

import type { InvoicePaymentStatusDto } from '@/lib/eventuras-sdk';
import { paidFlagBadge, paymentStateBadge } from '@/lib/invoice-payment-status';

import { refreshPaymentStatus } from './actions';

const logger = Logger.create({
  namespace: 'web:admin:orders',
  context: { component: 'InvoicePaymentStatus' },
});

type InvoicePaymentStatusProps = {
  invoiceId: number;
  paid?: boolean;
  /** Show the refresh button; only invoices sent to an accounting system can be checked. */
  canRefresh: boolean;
  onChanged?: () => void;
};

/** The invoice's paid badge, with a button that checks the status in the accounting system. */
export function InvoicePaymentStatus({
  invoiceId,
  paid,
  canRefresh,
  onChanged,
}: Readonly<InvoicePaymentStatusProps>) {
  const t = useTranslations('admin.orders.details');
  const locale = useLocale();
  const toast = useToast();
  const router = useRouter();
  const [checked, setChecked] = useState<InvoicePaymentStatusDto | null>(null);
  const [loading, setLoading] = useState(false);

  const badge = checked ? paymentStateBadge(checked.status) : paidFlagBadge(paid);
  const date = (value: string, showTime = false) => formatDate(value, { locale, showTime });
  const details: string[] = [];
  if (checked?.invoiceNo) details.push(t('accountingInvoiceNo', { no: checked.invoiceNo }));
  if (checked?.status === 'Unpaid' && checked.outstandingAmount != null) {
    const amount = formatPrice(checked.outstandingAmount, undefined, locale);
    details.push(t('outstanding', { amount }));
  }
  if (checked?.status === 'Unpaid' && checked.dueDate) {
    details.push(t('dueDate', { date: date(checked.dueDate) }));
  }
  if (checked?.message) details.push(checked.message);
  if (checked?.checkedAt) details.push(t('checkedAt', { time: date(checked.checkedAt, true) }));

  const refresh = async () => {
    setLoading(true);
    try {
      const result = await refreshPaymentStatus(invoiceId);
      if (!result.success) {
        logger.warn({ invoiceId, error: result.error }, 'Payment status check failed');
        toast.error(result.error.message || t('paymentStatusFailed'));
        return;
      }
      setChecked(result.data);
      router.refresh();
      onChanged?.();
    } finally {
      setLoading(false);
    }
  };

  return (
    <span className="flex flex-col gap-1">
      <span className="flex flex-wrap items-center gap-2" aria-live="polite">
        <Badge variant="soft" status={badge.status}>
          {t(badge.labelKey)}
        </Badge>
        {canRefresh && (
          <Button
            variant="text"
            size="sm"
            loading={loading}
            isDisabled={loading}
            onPress={refresh}
            aria-label={t('refreshPaymentStatus')}
          >
            {t('refresh')}
          </Button>
        )}
      </span>
      {details.length > 0 && (
        <Text as="span" size="sm" variant="muted">
          {details.join(' · ')}
        </Text>
      )}
    </span>
  );
}
