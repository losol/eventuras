import { describe, expect, it, vi } from 'vitest';

import { hasSendOutcome, showInvoiceFeedback } from './invoice-feedback';

const makeToast = () => ({ success: vi.fn(), info: vi.fn(), warning: vi.fn() });
const labels = { sent: 'Sent', queued: 'Queued', sendFailed: 'Not sent' };

describe('showInvoiceFeedback', () => {
  it('shows warnings as warnings and the rest as info', () => {
    const toast = makeToast();

    showInvoiceFeedback(toast, [
      { code: 'customer.delivery.fallback', severity: 'Warning', message: 'Sent by email' },
      { code: 'other', severity: 'Info', message: 'Note' },
    ]);

    expect(toast.warning).toHaveBeenCalledWith('Sent by email');
    expect(toast.info).toHaveBeenCalledWith('Note');
  });

  it('does nothing without feedback', () => {
    const toast = makeToast();

    showInvoiceFeedback(toast, undefined);

    expect(toast.info).not.toHaveBeenCalled();
    expect(toast.warning).not.toHaveBeenCalled();
  });

  it('gives send outcomes a translated headline and keeps the API text', () => {
    const toast = makeToast();

    showInvoiceFeedback(
      toast,
      [
        { code: 'invoice.sent', severity: 'Info', message: 'Invoice 10019 is sent.' },
        { code: 'invoice.send.queued', severity: 'Info', message: 'Queued in PowerOffice.' },
        { code: 'invoice.send.failed', severity: 'Warning', message: 'Kept as a draft.' },
      ],
      labels
    );

    expect(toast.success).toHaveBeenCalledWith('Sent', { description: 'Invoice 10019 is sent.' });
    expect(toast.info).toHaveBeenCalledWith('Queued', { description: 'Queued in PowerOffice.' });
    expect(toast.warning).toHaveBeenCalledWith('Not sent', { description: 'Kept as a draft.' });
  });

  it('shows send outcomes as plain messages without labels', () => {
    const toast = makeToast();

    showInvoiceFeedback(toast, [
      { code: 'invoice.send.failed', severity: 'Warning', message: 'Kept as a draft.' },
    ]);

    expect(toast.warning).toHaveBeenCalledWith('Kept as a draft.');
  });
});

describe('hasSendOutcome', () => {
  it('is true only when the feedback reports a send outcome', () => {
    expect(hasSendOutcome([{ code: 'invoice.sent', severity: 'Info', message: '' }])).toBe(true);
    expect(
      hasSendOutcome([{ code: 'project.create.failed', severity: 'Warning', message: '' }])
    ).toBe(false);
    expect(hasSendOutcome(undefined)).toBe(false);
  });
});
