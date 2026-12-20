import { describe, expect, it } from 'vitest';

import type { OrderDto } from '@/lib/eventuras-sdk';

import {
  canSend,
  feedbackNotes,
  invoiceCustomer,
  isHandled,
  notApprovedOf,
  type SendResult,
  sendResultOf,
} from './invoiceApproval';

describe('sendResultOf', () => {
  it('reads the send outcome from the feedback', () => {
    expect(
      sendResultOf([
        { code: 'customer.updated', message: 'Updated', severity: 'Info' },
        { code: 'invoice.sent', message: 'Sent by email', severity: 'Info' },
      ])
    ).toEqual({ status: 'sent', message: 'Sent by email', notes: ['Updated'] });
    expect(sendResultOf([{ code: 'invoice.send.queued', message: 'Queued' }]).status).toBe(
      'queued'
    );
    expect(sendResultOf([{ code: 'invoice.send.failed', message: 'No email' }])).toEqual({
      status: 'sendFailed',
      message: 'No email',
    });
  });

  it('is created when no send outcome is reported', () => {
    expect(sendResultOf(undefined)).toEqual({ status: 'created' });
    expect(sendResultOf([{ code: 'customer.created', message: 'New' }])).toEqual({
      status: 'created',
      notes: ['New'],
    });
  });
});

describe('feedbackNotes', () => {
  it('keeps what the accounting system said besides the send outcome', () => {
    expect(
      feedbackNotes([
        { code: 'customer.delivery.fallback', message: 'Sent by email', severity: 'Warning' },
        { code: 'invoice.sent', message: 'Sent', severity: 'Info' },
        { code: 'customer.updated', message: '', severity: 'Info' },
      ])
    ).toEqual(['Sent by email']);
    expect(feedbackNotes(undefined)).toEqual([]);
  });
});

describe('isHandled and canSend', () => {
  const sent: SendResult = { status: 'sent' };
  const failed: SendResult = { status: 'failed', message: 'Error' };

  it('treats a created invoice as handled, a failed one as open for retry', () => {
    expect(isHandled(undefined)).toBe(false);
    expect(isHandled(failed)).toBe(false);
    expect(isHandled(sent)).toBe(true);
    expect(isHandled({ status: 'sendFailed' })).toBe(true);
  });

  it('allows one send at a time, and never twice', () => {
    expect(canSend(undefined, null)).toBe(true);
    expect(canSend(failed, null)).toBe(true);
    expect(canSend(undefined, 7)).toBe(false);
    expect(canSend(sent, null)).toBe(false);
  });
});

describe('notApprovedOf', () => {
  it('lists the orders nobody tried to send', () => {
    const orders: OrderDto[] = [{ orderId: 1 }, { orderId: 2 }, { orderId: 3 }];
    const results: Record<number, SendResult> = {
      1: { status: 'queued' },
      2: { status: 'failed' },
    };

    expect(notApprovedOf(orders, results).map(o => o.orderId)).toEqual([3]);
  });
});

describe('invoiceCustomer', () => {
  it('prefers the payer snapshot on the order', () => {
    const customer = invoiceCustomer({
      customerName: 'Acme AS',
      customerEmail: 'invoice@acme.example',
      customerVatNumber: '999888777',
      customerInvoiceReference: 'PO-1',
      registration: { customerName: 'Old name', customerContactName: 'Kari' },
      user: { name: 'Ola' },
    });

    expect(customer).toEqual({
      name: 'Acme AS',
      email: 'invoice@acme.example',
      orgNumber: '999888777',
      reference: 'PO-1',
      contact: 'Kari',
      participant: 'Ola',
    });
  });

  it('falls back to the registration and the participant', () => {
    expect(invoiceCustomer({ registration: { customerEmail: 'a@b.example' } })).toMatchObject({
      name: null,
      email: 'a@b.example',
    });
    expect(invoiceCustomer({ user: { name: 'Ola' } }).name).toBe('Ola');
  });
});
