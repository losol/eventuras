import { describe, expect, it } from 'vitest';

import type { OrderDto, RegistrationDto } from '@/lib/eventuras-sdk';

import {
  buildEconomyRows,
  canVerifyAnyway,
  ECONOMY_FILTERS,
  economyFilterCounts,
  isEconomyFilter,
  matchesEconomyFilter,
  needsReview,
  partitionDrafts,
  payerOf,
  paymentChannel,
} from './economyRows';
import { computeOrderStatistics } from './orderStatistics';

const order = (orderId: number, extra: Partial<OrderDto> = {}): OrderDto => ({
  orderId,
  status: 'Verified',
  paymentMethod: 'PowerOfficeEmailInvoice',
  items: [{ price: 100, quantity: 1, vatPercent: 25, lineTotal: 125 }],
  ...extra,
});

const registration = (
  orders: OrderDto[],
  extra: Partial<RegistrationDto> = {}
): RegistrationDto => ({
  registrationId: 1,
  status: 'Verified',
  payerType: 'Private',
  user: { name: 'Kari Nordmann', email: 'kari@example.com' },
  orders,
  ...extra,
});

describe('payerOf', () => {
  it('uses the organization and org number from the order', () => {
    const reg = registration([], { payerType: 'OwnCompany', customerName: 'Old AS' });
    const payer = payerOf(
      reg,
      order(1, { customerName: 'Firma AS', customerVatNumber: '974760673' })
    );
    expect(payer).toEqual({ kind: 'organization', name: 'Firma AS', orgNumber: '974760673' });
  });

  it('treats a legacy registration with an org number as an organization', () => {
    const reg = registration([], { payerType: null, customerVatNumber: '974760673' });
    expect(payerOf(reg, order(1)).kind).toBe('organization');
  });

  it('falls back to the participant for a private payer', () => {
    expect(payerOf(registration([]), order(1))).toEqual({ kind: 'private', name: 'Kari Nordmann' });
  });
});

describe('buildEconomyRows', () => {
  it('makes one row per order, sorted by participant', () => {
    const rows = buildEconomyRows([
      registration([order(2), order(3)], { registrationId: 2, user: { name: 'Ola' } }),
      registration([order(1)], { registrationId: 1, user: { name: 'Anne' } }),
      registration([], { registrationId: 3 }),
    ]);
    expect(rows.map(r => r.orderId)).toEqual([1, 2, 3]);
    expect(rows[0]).toMatchObject({ amount: 125, participantName: 'Anne', problems: [] });
  });

  it('flags a payer with neither name nor email', () => {
    const [row] = buildEconomyRows([
      registration([order(1, { status: 'Draft' })], { user: { name: '', email: '' } }),
    ]);
    expect(row.problems).toEqual(['noPayer', 'draft']);
    expect(row.verifyBlocker).toBe('noPayer');
  });

  it('flags an organization without a name', () => {
    const [row] = buildEconomyRows([
      registration([order(1, { customerVatNumber: '974760673' })], { payerType: 'OwnCompany' }),
    ]);
    expect(row.problems).toContain('noPayer');
  });

  it('flags EHF without an org number', () => {
    const [row] = buildEconomyRows([
      registration(
        [order(1, { paymentMethod: 'PowerOfficeEHFInvoice', customerVatNumber: 'MVA' })],
        {
          payerType: 'OtherOrganization',
          customerName: 'Firma AS',
        }
      ),
    ]);
    expect(row.problems).toEqual(['ehfWithoutOrgNumber']);
  });

  it('flags open orders on cancelled registrations and blocks verifying them', () => {
    const [row] = buildEconomyRows([
      registration([order(1, { status: 'Draft' })], { status: 'Cancelled' }),
    ]);
    expect(row.problems).toEqual(['registrationCancelled', 'draft']);
    expect(row.verifyBlocker).toBe('registrationCancelled');
  });

  it('lets a plain draft be verified', () => {
    const [row] = buildEconomyRows([registration([order(1, { status: 'Draft' })])]);
    expect(row.problems).toEqual(['draft']);
    expect(row.verifyBlocker).toBeUndefined();
  });

  it('flags an open order without order lines and puts it up for review', () => {
    const rows = buildEconomyRows([
      registration([order(1, { items: [] }), order(2, { status: 'Draft', items: [] })]),
    ]);
    expect(rows[0]).toMatchObject({ problems: ['noOrderLines'], verifyBlocker: undefined });
    expect(rows[1]).toMatchObject({
      problems: ['noOrderLines', 'draft'],
      verifyBlocker: 'noOrderLines',
    });
    expect(rows.every(needsReview)).toBe(true);
    expect(rows.some(canVerifyAnyway)).toBe(false);
  });

  it('makes no order lines the blocker over other problems', () => {
    const [row] = buildEconomyRows([
      registration([order(1, { status: 'Draft', items: [] })], { status: 'Cancelled' }),
    ]);
    expect(row.problems).toEqual(['noOrderLines', 'registrationCancelled', 'draft']);
    expect(row.verifyBlocker).toBe('noOrderLines');
  });

  it('does not flag an order whose lines were not loaded', () => {
    const [row] = buildEconomyRows([registration([order(1, { items: undefined })])]);
    expect(row.problems).toEqual([]);
  });

  it('leaves invoiced and cancelled orders without problems', () => {
    const rows = buildEconomyRows([
      registration([order(1, { status: 'Invoiced' }), order(2, { status: 'Cancelled' })], {
        user: {},
      }),
    ]);
    expect(rows.every(r => r.problems.length === 0)).toBe(true);
  });
});

describe('filters', () => {
  const registrations = [
    registration([
      order(1, { status: 'Draft' }),
      order(2, { status: 'Verified' }),
      order(3, { status: 'Invoiced', invoice: { invoiceId: 7, paid: false } }),
      order(4, { status: 'Invoiced', invoice: { invoiceId: 8, paid: true } }),
      order(5, { status: 'Cancelled' }),
      order(6, { status: 'Refunded', invoice: { invoiceId: 9, paid: true } }),
    ]),
    registration([order(7, { status: 'Draft' }), order(8, { status: 'Cancelled' })], {
      registrationId: 2,
      status: 'Cancelled',
    }),
  ];
  const rows = buildEconomyRows(registrations);
  const ids = (filter: (typeof ECONOMY_FILTERS)[number]) =>
    rows.filter(r => matchesEconomyFilter(r, filter)).map(r => r.orderId);

  it('puts each order in the right tab', () => {
    expect(ids('all')).toEqual([1, 2, 3, 4, 5, 6, 7, 8]);
    expect(ids('review')).toEqual([7]);
    expect(ids('ready')).toEqual([2]);
    expect(ids('unpaid')).toEqual([3]);
    expect(ids('paid')).toEqual([4]);
    expect(ids('draft')).toEqual([1, 7]);
    expect(ids('cancelled')).toEqual([5, 6, 8]);
  });

  it('counts the same orders the tabs show', () => {
    const counts = economyFilterCounts(computeOrderStatistics(registrations), rows);
    for (const filter of ECONOMY_FILTERS) expect(counts[filter]).toBe(ids(filter).length);
  });

  it('recognises filter keys from the URL', () => {
    expect(isEconomyFilter('ready')).toBe(true);
    expect(isEconomyFilter('review')).toBe(true);
    expect(isEconomyFilter('nope')).toBe(false);
    expect(isEconomyFilter(null)).toBe(false);
  });
});

describe('partitionDrafts', () => {
  const rows = buildEconomyRows([
    registration([order(1, { status: 'Draft' })], { registrationId: 1 }),
    registration([order(2, { status: 'Draft' })], { registrationId: 2, status: 'Cancelled' }),
    registration([order(3)], { registrationId: 3 }),
    registration([order(4, { status: 'Draft' })], {
      registrationId: 4,
      user: { name: '', email: '' },
    }),
    registration([order(5, { status: 'Verified' })], { registrationId: 5, status: 'Cancelled' }),
    registration([order(6, { status: 'Draft', items: [] })], { registrationId: 6 }),
    registration([order(7, { items: [] })], { registrationId: 7 }),
    registration([order(8, { status: 'Invoiced', items: [] })], { registrationId: 8 }),
  ]);

  it('separates drafts that can be verified from those to review', () => {
    const { verifiable, review } = partitionDrafts(rows);
    expect(verifiable.map(r => r.orderId)).toEqual([1]);
    expect(review.map(r => r.orderId).sort()).toEqual([2, 4, 6]);
  });

  it('only asks to review drafts, not verified orders with problems', () => {
    const verified = rows.find(r => r.orderId === 5)!;
    expect(verified.problems).toContain('registrationCancelled');
    expect(needsReview(verified)).toBe(false);
  });

  it('puts verified orders without lines up for review, but not invoiced ones', () => {
    expect(needsReview(rows.find(r => r.orderId === 7)!)).toBe(true);
    expect(needsReview(rows.find(r => r.orderId === 8)!)).toBe(false);
  });

  it('matches the review tab and its count', () => {
    const reviewIds = rows.filter(r => matchesEconomyFilter(r, 'review')).map(r => r.orderId);
    expect(reviewIds.sort()).toEqual([2, 4, 6, 7]);
    expect(economyFilterCounts(computeOrderStatistics([]), rows).review).toBe(4);
  });
});

describe('paymentChannel', () => {
  it.each([
    ['PowerOfficeEmailInvoice', 'email'],
    ['EmailInvoice', 'email'],
    ['PowerOfficeEHFInvoice', 'ehf'],
    ['StripeDirect', 'card'],
    ['VippsInvoice', 'vipps'],
    [null, undefined],
  ] as const)('%s → %s', (method, channel) => {
    expect(paymentChannel(method)).toBe(channel);
  });
});
