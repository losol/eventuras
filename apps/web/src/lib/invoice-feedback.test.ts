import { describe, expect, it, vi } from 'vitest';

import { showInvoiceFeedback } from './invoice-feedback';

describe('showInvoiceFeedback', () => {
  it('shows warnings as warnings and the rest as info', () => {
    const toast = { info: vi.fn(), warning: vi.fn() };

    showInvoiceFeedback(toast, [
      { code: 'customer.delivery.fallback', severity: 'Warning', message: 'Sent by email' },
      { code: 'other', severity: 'Info', message: 'Note' },
    ]);

    expect(toast.warning).toHaveBeenCalledWith('Sent by email');
    expect(toast.info).toHaveBeenCalledWith('Note');
  });

  it('does nothing without feedback', () => {
    const toast = { info: vi.fn(), warning: vi.fn() };

    showInvoiceFeedback(toast, undefined);

    expect(toast.info).not.toHaveBeenCalled();
    expect(toast.warning).not.toHaveBeenCalled();
  });
});
