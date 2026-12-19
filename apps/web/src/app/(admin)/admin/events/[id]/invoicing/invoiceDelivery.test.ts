import { describe, expect, it } from 'vitest';

import { directDelivery, invoicingMode } from './invoiceDelivery';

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

describe('invoicingMode', () => {
  it('reviews each invoice when the send-invoices setting is on', () => {
    expect(
      invoicingMode([
        { sendsDirectly: true, delivery: 'Email' },
        { sendsDirectly: true, delivery: 'Ehf' },
      ])
    ).toBe('approve');
  });

  it('keeps the draft flow when the setting is off', () => {
    expect(invoicingMode([{ sendsDirectly: false, delivery: null }])).toBe('draft');
    // Delivery alone never makes an invoice go out.
    expect(invoicingMode([{ sendsDirectly: false, delivery: 'Email' }])).toBe('draft');
    expect(invoicingMode([])).toBe('draft');
  });
});
