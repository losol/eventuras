import type { InvoiceFeedbackDto, OrderDto } from '@/lib/eventuras-sdk';

/** How sending one approved invoice went. `failed` means nothing was created and it can be retried. */
export type SendStatus = 'sent' | 'queued' | 'sendFailed' | 'created' | 'failed';

export type SendResult = { status: SendStatus; message?: string; notes?: string[] };

const STATUS_BY_CODE: Record<string, SendStatus> = {
  'invoice.sent': 'sent',
  'invoice.send.queued': 'queued',
  'invoice.send.failed': 'sendFailed',
};

/** What the accounting system said besides how sending went, e.g. a delivery fallback. */
export const feedbackNotes = (feedback: InvoiceFeedbackDto[] | undefined): string[] =>
  (feedback ?? []).filter(f => !(f.code in STATUS_BY_CODE) && f.message).map(f => f.message);

/** The result of a created invoice, read from what the accounting system reported. */
export function sendResultOf(feedback: InvoiceFeedbackDto[] | undefined): SendResult {
  const item = (feedback ?? []).find(f => f.code in STATUS_BY_CODE);
  const notes = feedbackNotes(feedback);
  const result: SendResult = item
    ? { status: STATUS_BY_CODE[item.code]!, message: item.message }
    : { status: 'created' };
  return notes.length > 0 ? { ...result, notes } : result;
}

/** Done with: the invoice was created, whether or not it reached the customer. */
export const isHandled = (result: SendResult | undefined): boolean =>
  result !== undefined && result.status !== 'failed';

/** A card can send when it is not handled yet and no other send is in flight. */
export const canSend = (result: SendResult | undefined, sendingId: number | null): boolean =>
  sendingId === null && !isHandled(result);

/** Orders nobody tried to send: not approved, left untouched and still Verified. */
export const notApprovedOf = (
  orders: OrderDto[],
  results: Record<number, SendResult>
): OrderDto[] => orders.filter(o => results[o.orderId!] === undefined);

/** Who the invoice goes to, from the order's payer snapshot with the registration as fallback. */
export function invoiceCustomer(order: OrderDto) {
  const registration = order.registration;
  return {
    name: order.customerName ?? registration?.customerName ?? order.user?.name ?? null,
    email: order.customerEmail ?? registration?.customerEmail ?? null,
    orgNumber: order.customerVatNumber ?? registration?.customerVatNumber ?? null,
    reference: order.customerInvoiceReference ?? registration?.customerInvoiceReference ?? null,
    contact: registration?.customerContactName ?? null,
    participant: order.user?.name ?? null,
  };
}
