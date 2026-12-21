import type {
  EventInvoicePaymentStatusDto,
  EventInvoicePaymentStatusItemDto,
} from '@/lib/eventuras-sdk';

/** Per-state counts in the order they appear in the summary. */
export const SYNC_COUNT_KEYS = [
  'paid',
  'unpaid',
  'credited',
  'writtenOff',
  'settled',
  'reversed',
  'notSent',
  'unknown',
  'failed',
] as const;

export type SyncCountKey = (typeof SYNC_COUNT_KEYS)[number];

/** Translates keys under admin.economy.invoiceSync. */
export type SyncTranslate = (
  key: 'checked' | `counts.${SyncCountKey}`,
  values: { count: number }
) => string;

/** The non-zero state counts of a sync result. */
export const syncCounts = (
  result: EventInvoicePaymentStatusDto
): { key: SyncCountKey; count: number }[] =>
  SYNC_COUNT_KEYS.map(key => ({ key, count: result[key] ?? 0 })).filter(c => c.count > 0);

/** One line for the toast, e.g. "12 invoices checked: 8 paid, 3 unpaid, 1 failed". */
export const syncSummary = (result: EventInvoicePaymentStatusDto, t: SyncTranslate): string => {
  const head = t('checked', { count: result.checked ?? 0 });
  const parts = syncCounts(result).map(({ key, count }) => t(`counts.${key}`, { count }));
  return parts.length > 0 ? `${head}: ${parts.join(', ')}` : head;
};

/** An invoice the API could not check; it has an error, or no status. */
export const isFailedInvoice = (item: EventInvoicePaymentStatusItemDto): boolean =>
  Boolean(item.error) || item.status == null;

export const failedInvoices = (
  result: EventInvoicePaymentStatusDto
): EventInvoicePaymentStatusItemDto[] => (result.invoices ?? []).filter(isFailedInvoice);

export const changedInvoices = (
  result: EventInvoicePaymentStatusDto
): EventInvoicePaymentStatusItemDto[] =>
  (result.invoices ?? []).filter(item => item.changed && !isFailedInvoice(item));
