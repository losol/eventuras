import { describe, expect, it } from 'vitest';

import type { EventInvoicePaymentStatusDto } from '@/lib/eventuras-sdk';

import {
  changedInvoices,
  failedInvoices,
  syncCounts,
  syncSummary,
  type SyncTranslate,
} from './event-invoice-sync';

const t: SyncTranslate = (key, { count }) =>
  key === 'checked' ? `${count} checked` : `${count} ${key.replace('counts.', '')}`;

const result: EventInvoicePaymentStatusDto = {
  checked: 12,
  changed: 2,
  paid: 8,
  unpaid: 3,
  failed: 1,
  credited: 0,
  settled: 2,
  invoices: [
    { invoiceId: 1, invoiceNo: '1001', status: 'Paid', paid: true, changed: true },
    { invoiceId: 2, invoiceNo: '1002', status: 'Unpaid', paid: false, changed: false },
    { invoiceId: 3, invoiceNo: null, status: null, changed: false, error: 'Timeout' },
    { invoiceId: 4, invoiceNo: '1004', status: 'Credited', changed: true },
  ],
};

describe('syncCounts', () => {
  it('keeps non-zero counts in summary order', () => {
    expect(syncCounts(result)).toEqual([
      { key: 'paid', count: 8 },
      { key: 'unpaid', count: 3 },
      { key: 'settled', count: 2 },
      { key: 'failed', count: 1 },
    ]);
  });
});

describe('syncSummary', () => {
  it('lists the checked total and each non-zero state', () => {
    expect(syncSummary(result, t)).toBe('12 checked: 8 paid, 3 unpaid, 2 settled, 1 failed');
  });

  it('shows only the total when nothing was checked', () => {
    expect(syncSummary({ checked: 0, invoices: [] }, t)).toBe('0 checked');
    expect(syncSummary({}, t)).toBe('0 checked');
  });
});

describe('failedInvoices and changedInvoices', () => {
  it('splits out failed invoices and changed ones that were checked', () => {
    expect(failedInvoices(result).map(i => i.invoiceId)).toEqual([3]);
    expect(changedInvoices(result).map(i => i.invoiceId)).toEqual([1, 4]);
  });

  it('handles a result without invoices', () => {
    expect(failedInvoices({})).toEqual([]);
    expect(changedInvoices({})).toEqual([]);
  });
});
