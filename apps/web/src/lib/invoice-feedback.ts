import type { InvoiceFeedbackDto } from '@/lib/eventuras-sdk';

type ToastOptions = { description?: string };
type FeedbackToast = {
  success: (message: string, options?: ToastOptions) => unknown;
  info: (message: string, options?: ToastOptions) => unknown;
  warning: (message: string, options?: ToastOptions) => unknown;
};

/** Translated headlines for the send outcomes; the API message becomes the description. */
export type InvoiceFeedbackLabels = {
  sent: string;
  queued: string;
  sendFailed: string;
};

export const SEND_OUTCOME_CODES = ['invoice.sent', 'invoice.send.queued', 'invoice.send.failed'];

/** Whether the feedback says how sending the invoice to the customer went. */
export const hasSendOutcome = (feedback: InvoiceFeedbackDto[] | undefined) =>
  (feedback ?? []).some(item => SEND_OUTCOME_CODES.includes(item.code));

/** Shows what the accounting system reported about a created invoice, one toast per item. */
export function showInvoiceFeedback(
  toast: FeedbackToast,
  feedback: InvoiceFeedbackDto[] | undefined,
  labels?: InvoiceFeedbackLabels
) {
  for (const item of feedback ?? []) {
    const description = { description: item.message };
    if (labels && item.code === 'invoice.sent') {
      toast.success(labels.sent, description);
    } else if (labels && item.code === 'invoice.send.queued') {
      toast.info(labels.queued, description);
    } else if (labels && item.code === 'invoice.send.failed') {
      toast.warning(labels.sendFailed, description);
    } else if (item.severity === 'Warning') {
      toast.warning(item.message);
    } else {
      toast.info(item.message);
    }
  }
}
