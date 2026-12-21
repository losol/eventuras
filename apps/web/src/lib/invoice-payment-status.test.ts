import { describe, expect, it } from 'vitest';

import { paidFlagBadge, paymentStateBadge } from './invoice-payment-status';

describe('paymentStateBadge', () => {
  it.each([
    ['Paid', 'success', 'paid'],
    ['Unpaid', 'warning', 'unpaid'],
    ['NotSent', 'info', 'notSentFromAccounting'],
    ['Credited', 'info', 'credited'],
    ['WrittenOff', 'neutral', 'writtenOff'],
    ['Settled', 'success', 'settled'],
    ['Reversed', 'neutral', 'reversed'],
    ['Unknown', 'neutral', 'paymentUnknown'],
  ] as const)('maps %s to a %s badge', (state, status, labelKey) => {
    expect(paymentStateBadge(state)).toEqual({ status, labelKey });
  });

  it('treats a missing or unrecognised status as unknown', () => {
    expect(paymentStateBadge(undefined)).toEqual({ status: 'neutral', labelKey: 'paymentUnknown' });
    expect(paymentStateBadge('SomethingNew')).toEqual({
      status: 'neutral',
      labelKey: 'paymentUnknown',
    });
  });
});

describe('paidFlagBadge', () => {
  it('shows paid or unpaid from the stored flag', () => {
    expect(paidFlagBadge(true).labelKey).toBe('paid');
    expect(paidFlagBadge(false).labelKey).toBe('unpaid');
    expect(paidFlagBadge(undefined).labelKey).toBe('unpaid');
  });
});
