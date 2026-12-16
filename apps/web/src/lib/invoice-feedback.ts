import type { InvoiceFeedbackDto } from '@/lib/eventuras-sdk';

type FeedbackToast = {
  info: (message: string) => unknown;
  warning: (message: string) => unknown;
};

/** Shows what the accounting system reported about a created invoice, one toast per item. */
export function showInvoiceFeedback(
  toast: FeedbackToast,
  feedback: InvoiceFeedbackDto[] | undefined
) {
  for (const item of feedback ?? []) {
    if (item.severity === 'Warning') {
      toast.warning(item.message);
    } else {
      toast.info(item.message);
    }
  }
}
