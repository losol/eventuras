import { describe, expect, it } from 'vitest';

import type { OrganizationPaymentMethodDto } from '@/lib/eventuras-sdk';

import { applyChange, withChange } from './paymentMethodState';

const invoice: OrganizationPaymentMethodDto = {
  provider: 'EmailInvoice',
  active: true,
  adminOnly: false,
  isDefault: true,
};
const vipps: OrganizationPaymentMethodDto = {
  provider: 'VippsDirect',
  active: false,
  adminOnly: false,
  isDefault: false,
};

describe('applyChange', () => {
  it('sends the full state with the one field changed', () => {
    expect(applyChange(invoice, { field: 'adminOnly', value: true })).toEqual({
      active: true,
      adminOnly: true,
      isDefault: true,
    });
  });

  it('fills in missing fields as false', () => {
    expect(applyChange({ provider: 'StripeDirect' }, { field: 'active', value: true })).toEqual({
      active: true,
      adminOnly: false,
      isDefault: false,
    });
  });

  it('refuses to deactivate the default', () => {
    expect(applyChange(invoice, { field: 'active', value: false })).toBeNull();
  });

  it('refuses to make an inactive method the default', () => {
    expect(applyChange(vipps, { field: 'isDefault', value: true })).toBeNull();
  });
});

describe('withChange', () => {
  it('moves the default to the chosen method', () => {
    const active = { ...vipps, active: true };
    const result = withChange([invoice, active], active.provider, {
      field: 'isDefault',
      value: true,
    });
    expect(result.map(m => m.isDefault)).toEqual([false, true]);
  });

  it('leaves the other methods alone for other fields', () => {
    const result = withChange([invoice, vipps], vipps.provider, { field: 'active', value: true });
    expect(result).toEqual([invoice, { ...vipps, active: true }]);
  });
});
