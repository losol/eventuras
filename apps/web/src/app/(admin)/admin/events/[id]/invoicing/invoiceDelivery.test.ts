import { describe, expect, it } from 'vitest';

import { directDelivery, directSummary, needsConfirmation } from './invoiceDelivery';

describe('directDelivery', () => {
  it('is null when invoicing creates a draft', () => {
    expect(directDelivery({ sendsDirectly: false, delivery: null })).toBeNull();
    expect(directDelivery(undefined)).toBeNull();
  });

  it('maps the delivery when sent directly', () => {
    expect(directDelivery({ sendsDirectly: true, delivery: 'Email' })).toBe('email');
    expect(directDelivery({ sendsDirectly: true, delivery: 'Ehf' })).toBe('ehf');
    expect(directDelivery({ sendsDirectly: true, delivery: 'Other' })).toBe('other');
    expect(directDelivery({ sendsDirectly: true, delivery: null })).toBe('other');
  });
});

describe('directSummary', () => {
  const previews = {
    1: { sendsDirectly: true, delivery: 'Email' as const },
    2: { sendsDirectly: true, delivery: 'Ehf' as const },
    3: { sendsDirectly: false, delivery: null },
  };

  it('counts and sums the orders sent directly', () => {
    const summary = directSummary(
      [
        { orderId: 1, totalIncVat: 1000 },
        { orderId: 2, totalIncVat: 250.5 },
        { orderId: 3, totalIncVat: 99 },
      ],
      previews
    );

    expect(summary).toEqual({ count: 2, total: 1250.5 });
    expect(needsConfirmation(summary)).toBe(true);
  });

  it('leaves out the total when an order lacks one', () => {
    expect(
      directSummary(
        [
          { orderId: 1, totalIncVat: 1000 },
          { orderId: 2, totalIncVat: null },
        ],
        previews
      )
    ).toEqual({ count: 2, total: null });
  });

  it('needs no confirmation for drafts only', () => {
    const summary = directSummary([{ orderId: 3, totalIncVat: 99 }], previews);

    expect(summary.count).toBe(0);
    expect(needsConfirmation(summary)).toBe(false);
  });
});
