import { describe, expect, it } from 'vitest';

import {
  canCancelOrder,
  canEditOrder,
  canInvoiceOrder,
  canVerifyOrder,
  orderBadgeStatus,
  orderStatusLabelKey,
  orderTotals,
} from './order-rules';

describe('order actions per status', () => {
  it.each([
    ['Draft', true, true, true],
    ['Verified', true, false, true],
    ['Invoiced', false, false, false],
    ['Cancelled', false, false, false],
    ['Refunded', false, false, false],
    [undefined, false, false, false],
  ] as const)('%s: edit %s, verify %s, cancel %s', (status, edit, verify, cancel) => {
    expect(canEditOrder(status)).toBe(edit);
    expect(canVerifyOrder(status)).toBe(verify);
    expect(canCancelOrder(status)).toBe(cancel);
  });

  it('invoices only verified orders with an accounting payment method', () => {
    expect(canInvoiceOrder({ status: 'Verified', paymentMethod: 'PowerOfficeEHFInvoice' })).toBe(
      true
    );
    expect(canInvoiceOrder({ status: 'Verified', paymentMethod: 'PowerOfficeEmailInvoice' })).toBe(
      true
    );
    expect(canInvoiceOrder({ status: 'Verified', paymentMethod: 'StripeDirect' })).toBe(false);
    expect(canInvoiceOrder({ status: 'Verified', paymentMethod: null })).toBe(false);
    expect(canInvoiceOrder({ status: 'Draft', paymentMethod: 'PowerOfficeEHFInvoice' })).toBe(
      false
    );
    expect(canInvoiceOrder({ status: 'Invoiced', paymentMethod: 'PowerOfficeEHFInvoice' })).toBe(
      false
    );
  });
});

describe('order status presentation', () => {
  it('maps status to badge tone and label key', () => {
    expect(orderBadgeStatus('Invoiced')).toBe('success');
    expect(orderBadgeStatus('Cancelled')).toBe('error');
    expect(orderBadgeStatus('Draft')).toBe('neutral');
    expect(orderStatusLabelKey('Verified')).toBe('common.order.status.labels.verified');
    expect(orderStatusLabelKey(undefined)).toBe('common.order.status.labels.unknown');
  });
});

describe('orderTotals', () => {
  it('uses the totals from the API when present', () => {
    expect(orderTotals({ totalExVat: 1000, totalIncVat: 1250, items: [] })).toEqual({
      exVat: 1000,
      vat: 250,
      incVat: 1250,
    });
  });

  it('sums the line snapshots when the API leaves totals out', () => {
    const totals = orderTotals({
      items: [
        { price: 800, quantity: 2, lineTotal: 2000 },
        { price: 800, quantity: -1, lineTotal: -1000, isRefund: true },
      ],
    });
    expect(totals).toEqual({ exVat: 800, vat: 200, incVat: 1000 });
  });
});
