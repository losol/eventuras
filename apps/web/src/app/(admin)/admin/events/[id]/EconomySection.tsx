'use client';

import { Fragment, useMemo, useState } from 'react';
import { usePathname, useRouter, useSearchParams } from 'next/navigation';
import { useLocale, useTranslations } from 'next-intl';

import { formatPrice } from '@eventuras/core/currency';
import { createColumnHelper, DataTable } from '@eventuras/datatable';
import { Logger } from '@eventuras/logger';
import { Badge } from '@eventuras/ratio-ui/core/Badge';
import { Button } from '@eventuras/ratio-ui/core/Button';
import { Text } from '@eventuras/ratio-ui/core/Text';
import { ToggleButtonGroup } from '@eventuras/ratio-ui/core/ToggleButtonGroup';
import { AlertTriangle } from '@eventuras/ratio-ui/icons';
import { AlertDialog } from '@eventuras/ratio-ui/layout/Dialog';
import { Stack } from '@eventuras/ratio-ui/layout/Stack';
import { useToast } from '@eventuras/ratio-ui/toast';
import { Link } from '@eventuras/ratio-ui-next/Link';

import type { RegistrationDto } from '@/lib/eventuras-sdk';
import { paidFlagBadge, paymentStateBadge } from '@/lib/invoice-payment-status';
import { orderBadgeStatus, orderStatusLabelKey } from '@/lib/order-rules';
import { getPaymentMethodLabel } from '@/lib/paymentMethod';

import {
  buildEconomyRows,
  canVerifyAnyway,
  ECONOMY_FILTERS,
  type EconomyFilter,
  economyFilterCounts,
  type EconomyRow,
  isBlockingProblem,
  isEconomyFilter,
  matchesEconomyFilter,
  needsReview,
  partitionDrafts,
  paymentChannel,
} from './economyRows';
import { EventInvoiceSync } from './invoicing/EventInvoiceSync';
import { InvoiceWizard } from './invoicing/InvoiceWizard';
import { computeOrderStatistics } from './orderStatistics';
import { verifyOrderAction } from '../../orders/actions';
import { OrderButton, OrderDrawer } from '../../orders/OrderDrawer';

const logger = Logger.create({
  namespace: 'web:admin:economy',
  context: { component: 'EconomySection' },
});

/** URL parameter for the filter tab, next to `tab=economy`. */
const FILTER_PARAM = 'econ';

type Translate = ReturnType<typeof useTranslations>;

type EconomySectionProps = {
  eventId: number;
  participants: RegistrationDto[];
};

const columnHelper = createColumnHelper<EconomyRow>();

// Module-level cells, so the table doesn't remount them on every render.
const ParticipantCell = ({ row }: Readonly<{ row: EconomyRow }>) => {
  const t = useTranslations('admin.economy');
  return (
    <div>
      <Text as="span" weight="medium">
        {row.participantName ?? '–'}
      </Text>
      {row.participantEmail && (
        <Text size="xs" variant="subtle">
          {row.participantEmail}
        </Text>
      )}
      {row.problems.length > 0 && (
        <Text size="xs" color="warning" icon={<AlertTriangle size={14} aria-hidden />}>
          {row.problems.map(problem => t(`problems.${problem}`)).join(' · ')}
        </Text>
      )}
    </div>
  );
};

const PayerCell = ({ row }: Readonly<{ row: EconomyRow }>) => {
  const t = useTranslations('admin.economy.payer');
  const { payer } = row;
  if (payer.kind === 'private') {
    return (
      <div>
        <Text as="span">{t('private')}</Text>
        {payer.name && payer.name !== row.participantName && (
          <Text size="xs" variant="subtle">
            {payer.name}
          </Text>
        )}
      </div>
    );
  }
  return (
    <div>
      <Text as="span">{payer.name ?? t('missing')}</Text>
      {payer.orgNumber && (
        <Text size="xs" variant="subtle">
          {t('orgNumber', { number: payer.orgNumber })}
        </Text>
      )}
    </div>
  );
};

const PaymentCell = ({ row }: Readonly<{ row: EconomyRow }>) => {
  const t = useTranslations('admin.economy.paymentChannels');
  const channel = paymentChannel(row.paymentMethod);
  const full = getPaymentMethodLabel(row.paymentMethod);
  if (!channel) return <span>{full || '–'}</span>;
  return <span title={full}>{t(channel)}</span>;
};

const OrderCell = ({
  row,
  onOpen,
}: Readonly<{ row: EconomyRow; onOpen: (orderId: number) => void }>) => {
  const t = useTranslations();
  return (
    <div className="flex flex-wrap items-center gap-2">
      <OrderButton orderId={row.orderId} onOpen={onOpen} />
      <Badge variant="soft" status={orderBadgeStatus(row.status)}>
        {t(orderStatusLabelKey(row.status))}
      </Badge>
    </div>
  );
};

const InvoiceCell = ({ row }: Readonly<{ row: EconomyRow }>) => {
  const t = useTranslations('admin');
  if (!row.invoice) {
    return (
      <Text as="span" variant="subtle">
        {t('economy.invoice.none')}
      </Text>
    );
  }
  const badge =
    row.status === 'Refunded' ? paymentStateBadge('Credited') : paidFlagBadge(row.invoice.paid);
  return (
    <div className="flex flex-wrap items-center gap-2">
      {row.invoice.invoiceId != null && (
        <span className="whitespace-nowrap">
          {t('economy.invoice.number', { id: row.invoice.invoiceId })}
        </span>
      )}
      <Badge variant="soft" status={badge.status}>
        {t(`orders.details.${badge.labelKey}`)}
      </Badge>
    </div>
  );
};

type ActionsCellProps = {
  row: EconomyRow;
  busy: boolean;
  onVerify: (row: EconomyRow) => void;
  onReview: (row: EconomyRow) => void;
};

const ActionsCell = ({ row, busy, onVerify, onReview }: Readonly<ActionsCellProps>) => {
  const t = useTranslations('admin.economy.verify');
  if (!canVerifyAnyway(row)) return <NoOrderLinesHint row={row} />;
  if (row.status !== 'Draft') return null;
  if (needsReview(row)) {
    return (
      <div className="flex flex-wrap items-center gap-2">
        {row.registrationId != null && (
          <Link href={`/admin/registrations/${row.registrationId}`} className="text-sm">
            {row.verifyBlocker === 'registrationCancelled'
              ? t('review.seeRegistration')
              : t('review.fixPayer')}
          </Link>
        )}
        <Button
          variant="outline"
          size="sm"
          loading={busy}
          onPress={() => onReview(row)}
          aria-label={t('review.anywayLabel', { id: row.orderId })}
          testId={`economy-verify-anyway-${row.orderId}`}
        >
          {t('review.anyway')}
        </Button>
      </div>
    );
  }
  return (
    <Button
      variant="outline"
      size="sm"
      loading={busy}
      onPress={() => onVerify(row)}
      aria-label={t('label', { id: row.orderId })}
      testId={`economy-verify-${row.orderId}`}
    >
      {t('button')}
    </Button>
  );
};

/** Nothing to invoice: the order needs products, or cancelling. Verifying anyway can't fix it. */
const NoOrderLinesHint = ({ row }: Readonly<{ row: EconomyRow }>) => {
  const t = useTranslations('admin.economy.verify.review');
  return (
    <div className="flex flex-wrap items-center gap-2">
      <Text as="span" size="sm">
        {t('noOrderLines')}
      </Text>
      {row.registrationId != null && (
        <Link href={`/admin/registrations/${row.registrationId}`} className="text-sm">
          {t('seeRegistration')}
        </Link>
      )}
    </div>
  );
};

type ColumnHandlers = {
  locale: string;
  onOpen: (orderId: number) => void;
  onVerify: (row: EconomyRow) => void;
  onReview: (row: EconomyRow) => void;
  busyIds: ReadonlySet<number>;
};

const buildColumns = (
  t: Translate,
  { locale, onOpen, onVerify, onReview, busyIds }: ColumnHandlers
) => [
  columnHelper.accessor('participantName', {
    header: t('admin.economy.columns.participant').toString(),
    cell: info => <ParticipantCell row={info.row.original} />,
  }),
  columnHelper.display({
    id: 'payer',
    header: t('admin.economy.columns.payer').toString(),
    cell: info => <PayerCell row={info.row.original} />,
  }),
  columnHelper.display({
    id: 'payment',
    header: t('admin.economy.columns.payment').toString(),
    cell: info => <PaymentCell row={info.row.original} />,
  }),
  columnHelper.accessor('amount', {
    header: t('admin.economy.columns.amount').toString(),
    cell: info => (
      <span className="whitespace-nowrap tabular-nums">
        {formatPrice(info.getValue(), undefined, locale)}
      </span>
    ),
  }),
  columnHelper.display({
    id: 'order',
    header: t('admin.economy.columns.order').toString(),
    cell: info => <OrderCell row={info.row.original} onOpen={onOpen} />,
  }),
  columnHelper.display({
    id: 'invoice',
    header: t('admin.economy.columns.invoice').toString(),
    cell: info => <InvoiceCell row={info.row.original} />,
  }),
  columnHelper.display({
    id: 'actions',
    header: t('admin.economy.columns.actions').toString(),
    cell: info => (
      <ActionsCell
        row={info.row.original}
        busy={busyIds.has(info.row.original.orderId)}
        onVerify={onVerify}
        onReview={onReview}
      />
    ),
  }),
];

type SummaryItem = { filter: EconomyFilter; key: string; count: number };

/** Orders for the event as a filterable table, with the invoice and verify actions on top. */
const EconomySection = ({ eventId, participants }: Readonly<EconomySectionProps>) => {
  const t = useTranslations();
  const locale = useLocale();
  const toast = useToast();
  const router = useRouter();
  const pathname = usePathname();
  const searchParams = useSearchParams();

  const [openOrderId, setOpenOrderId] = useState<number | null>(null);
  const [busyIds, setBusyIds] = useState<ReadonlySet<number>>(new Set());
  const [reviewRow, setReviewRow] = useState<EconomyRow | null>(null);

  const param = searchParams.get(FILTER_PARAM);
  const filter: EconomyFilter = isEconomyFilter(param) ? param : 'all';

  const statistics = useMemo(() => computeOrderStatistics(participants), [participants]);
  const rows = useMemo(() => buildEconomyRows(participants), [participants]);
  const counts = economyFilterCounts(statistics, rows);
  const visibleRows = useMemo(
    () => rows.filter(row => matchesEconomyFilter(row, filter)),
    [rows, filter]
  );
  const drafts = useMemo(() => partitionDrafts(rows), [rows]);

  const setFilter = (next: EconomyFilter) => {
    const params = new URLSearchParams(searchParams.toString());
    if (next === 'all') params.delete(FILTER_PARAM);
    else params.set(FILTER_PARAM, next);
    router.replace(`${pathname}?${params.toString()}`, { scroll: false });
  };

  /** Verifies the orders one by one; the caller reports the outcome. */
  const runVerify = async (toVerify: EconomyRow[]) => {
    const ids = toVerify.map(row => row.orderId);
    setBusyIds(new Set(ids));
    let verified = 0;
    let lastError: string | undefined;
    for (const orderId of ids) {
      const result = await verifyOrderAction(orderId).catch(error => {
        logger.error({ error, orderId }, 'Unexpected error verifying order');
        return null;
      });
      if (result?.success) {
        verified++;
      } else {
        logger.error({ orderId, error: result?.error }, 'Failed to verify order');
        lastError = result?.error.message;
      }
    }
    setBusyIds(new Set());
    if (verified > 0) logger.info({ eventId, verified }, 'Draft orders verified');

    const failed = ids.length - verified;
    if (failed > 0) {
      // One order: the API's reason says more than a count.
      toast.error(
        failed === 1 && ids.length === 1 && lastError
          ? lastError
          : t('admin.economy.verify.failed', { count: failed })
      );
    }
    router.refresh();
    return verified;
  };

  const verify = async (toVerify: EconomyRow[]) => {
    const verified = await runVerify(toVerify);
    if (verified > 0) toast.success(t('admin.economy.verify.done', { count: verified }));
  };

  const verifyAll = async () => {
    const verified = await runVerify(drafts.verifiable);
    const review = drafts.review.length;
    if (review === 0) {
      if (verified > 0) toast.success(t('admin.economy.verify.done', { count: verified }));
      return;
    }
    // The toast has no action button, so take the admin to the drafts left over.
    toast.warning(t('admin.economy.verify.doneWithReview', { verified, review }));
    setFilter('review');
  };

  const confirmReview = () => {
    if (!reviewRow) return;
    logger.info({ eventId, orderId: reviewRow.orderId }, 'Verifying draft held for review');
    setReviewRow(null);
    void verify([reviewRow]);
  };

  const columns = buildColumns(t, {
    locale,
    onOpen: setOpenOrderId,
    onVerify: row => void verify([row]),
    onReview: setReviewRow,
    busyIds,
  });

  const summaryItems: SummaryItem[] = [
    { filter: 'draft', key: 'draft', count: counts.draft },
    { filter: 'ready', key: 'ready', count: counts.ready },
    { filter: 'unpaid', key: 'unpaid', count: counts.unpaid },
    { filter: 'paid', key: 'paid', count: counts.paid },
    { filter: 'cancelled', key: 'cancelled', count: counts.cancelled },
  ].filter((item): item is SummaryItem => item.count > 0);

  // The review tab only shows while something needs review, or it is the one open.
  const filterOptions = ECONOMY_FILTERS.filter(
    key => key !== 'review' || counts.review > 0 || filter === 'review'
  ).map(key => ({
    value: key,
    label: t(`admin.economy.filters.${key}`),
    count: counts[key],
  }));

  return (
    <Stack gap="md" className="py-8">
      <div className="flex flex-wrap items-start gap-2">
        <InvoiceWizard eventId={eventId} />
        <EventInvoiceSync eventId={eventId} />
        {drafts.verifiable.length > 0 && (
          <Button
            variant="outline"
            onPress={() => void verifyAll()}
            loading={busyIds.size > 1}
            isDisabled={busyIds.size > 0}
            testId="economy-verify-all"
          >
            {t('admin.economy.verify.all', { count: drafts.verifiable.length })}
          </Button>
        )}
      </div>

      <p
        className="flex flex-wrap items-baseline gap-x-3 text-sm"
        aria-label={t('admin.economy.summary.label')}
        data-testid="economy-summary"
      >
        {counts.review > 0 && (
          <>
            <SummaryButton active={filter === 'review'} onPress={() => setFilter('review')}>
              <Text
                as="span"
                color="warning"
                weight="medium"
                icon={<AlertTriangle size={14} aria-hidden />}
              >
                {t('admin.economy.summary.review', { count: counts.review })}
              </Text>
            </SummaryButton>
            <Separator />
          </>
        )}
        <SummaryButton active={filter === 'all'} onPress={() => setFilter('all')}>
          {t('admin.economy.summary.orders', { count: statistics.totalOrders })}
        </SummaryButton>
        <Separator />
        <span className="tabular-nums">
          {t('admin.economy.summary.revenue', {
            amount: formatPrice(statistics.totalRevenueIncVat, undefined, locale),
          })}
        </span>
        {summaryItems.map(item => (
          <Fragment key={item.key}>
            <Separator />
            <SummaryButton active={filter === item.filter} onPress={() => setFilter(item.filter)}>
              {t(`admin.economy.summary.${item.key}`, { count: item.count })}
            </SummaryButton>
          </Fragment>
        ))}
      </p>

      <div className="overflow-x-auto">
        <ToggleButtonGroup
          options={filterOptions}
          selectedKeys={[filter]}
          onSelectionChange={keys => {
            const [next] = keys;
            if (isEconomyFilter(next) && next !== filter) setFilter(next);
          }}
          disallowEmptySelection
          aria-label={t('admin.economy.filters.label')}
          testId="economy-filter"
        />
      </div>

      <DataTable
        data={visibleRows}
        columns={columns}
        getRowId={row => row.id}
        onRowClick={row => setOpenOrderId(row.original.orderId)}
        clientsidePagination
        pageSize={50}
        emptyState={t(`admin.economy.empty.${filter}`)}
      />

      <AlertDialog
        isOpen={reviewRow !== null}
        onClose={() => setReviewRow(null)}
        variant="warning"
        title={t('admin.economy.verify.review.title', { id: reviewRow?.orderId ?? '' })}
        primaryActionLabel={t('admin.economy.verify.review.anyway')}
        cancelLabel={t('admin.economy.verify.review.cancel')}
        autoFocusButton="cancel"
        onPrimaryAction={confirmReview}
        testId="economy-review-dialog"
      >
        <Stack gap="sm">
          <p>{t('admin.economy.verify.review.intro')}</p>
          <ul className="list-disc pl-5">
            {reviewRow?.problems.filter(isBlockingProblem).map(problem => (
              <li key={problem}>{t(`admin.economy.verify.review.reasons.${problem}`)}</li>
            ))}
          </ul>
          <p>{t('admin.economy.verify.review.outro')}</p>
        </Stack>
      </AlertDialog>

      <OrderDrawer
        orderId={openOrderId}
        onClose={() => {
          setOpenOrderId(null);
          router.refresh();
        }}
      />
    </Stack>
  );
};

const Separator = () => <span aria-hidden="true">·</span>;

const SummaryButton = ({
  active,
  onPress,
  children,
}: Readonly<{ active: boolean; onPress: () => void; children: React.ReactNode }>) => (
  <button
    type="button"
    aria-pressed={active}
    onClick={onPress}
    className={
      active
        ? 'cursor-pointer font-medium underline underline-offset-2'
        : 'cursor-pointer underline decoration-current/30 underline-offset-2 hover:decoration-current'
    }
  >
    {children}
  </button>
);

export default EconomySection;
