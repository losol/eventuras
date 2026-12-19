import { describe, expect, it } from 'vitest';

import type { OrderDto, RegistrationDto } from '@/lib/eventuras-sdk';

import { computeOrderStatistics, orderTotal, registrationTotal } from './orderStatistics';

const order = (status: OrderDto['status'], extra: Partial<OrderDto> = {}): OrderDto => ({
  status,
  items: [{ price: 100, quantity: 2, lineTotal: 250 }],
  ...extra,
});

const registration = (
  orders: OrderDto[],
  status: RegistrationDto['status'] = 'Verified'
): RegistrationDto => ({ status, orders });

describe('orderTotal', () => {
  it('sums line prices excluding VAT', () => {
    expect(orderTotal(order('Draft'))).toBe(200);
  });

  it('prefers the totals the API gives', () => {
    expect(orderTotal(order('Draft', { totalExVat: 180 }))).toBe(180);
  });
});

describe('registrationTotal', () => {
  it('leaves out cancelled and refunded orders', () => {
    const reg = registration([order('Verified'), order('Cancelled'), order('Refunded')]);
    expect(registrationTotal(reg)).toBe(200);
  });
});

describe('computeOrderStatistics', () => {
  const stats = computeOrderStatistics([
    registration([order('Draft'), order('Verified')]),
    registration([
      order('Invoiced', { invoice: { paid: true } }),
      order('Invoiced', { invoice: { paid: false } }),
      order('Invoiced'),
    ]),
    registration([order('Cancelled'), order('Refunded')]),
    registration([order('Verified')], 'Cancelled'),
  ]);

  it('counts every order once by status', () => {
    expect(stats).toMatchObject({
      totalOrders: 8,
      draftOrders: 1,
      verifiedOrders: 2,
      invoicedOrders: 3,
      cancelledOrders: 1,
      refundedOrders: 1,
    });
    const byStatus =
      stats.draftOrders +
      stats.verifiedOrders +
      stats.invoicedOrders +
      stats.cancelledOrders +
      stats.refundedOrders;
    expect(byStatus).toBe(stats.totalOrders);
  });

  it('splits invoiced orders by the paid flag; no invoice counts as unpaid', () => {
    expect(stats.paidOrders).toBe(1);
    expect(stats.unpaidOrders).toBe(2);
    expect(stats.paidOrders + stats.unpaidOrders).toBe(stats.invoicedOrders);
  });

  it('skips cancelled registrations and cancelled or refunded orders in revenue', () => {
    expect(stats.totalRevenue).toBe(5 * 200);
    expect(stats.totalRevenueIncVat).toBe(5 * 250);
  });

  it('is all zero without registrations', () => {
    expect(computeOrderStatistics([]).totalOrders).toBe(0);
  });
});
