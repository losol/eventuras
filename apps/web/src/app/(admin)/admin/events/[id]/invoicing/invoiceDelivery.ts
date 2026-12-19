import type { InvoicePreviewDto } from '@/lib/eventuras-sdk';

export type DeliveryChannel = 'email' | 'ehf' | 'other';

/** How the invoice reaches the customer, or null when invoicing creates a draft. */
export const directDelivery = (
  preview: Pick<InvoicePreviewDto, 'sendsDirectly' | 'delivery'> | null | undefined
): DeliveryChannel | null => {
  if (!preview?.sendsDirectly) return null;
  if (preview.delivery === 'Email') return 'email';
  if (preview.delivery === 'Ehf') return 'ehf';
  return 'other';
};

export type InvoicingMode = 'approve' | 'draft';

/**
 * From the previews, never from UI state: when invoices go straight to the customer, each one is
 * approved and sent on its own; otherwise they become drafts to approve in the accounting system.
 */
export const invoicingMode = (
  previews: Pick<InvoicePreviewDto, 'sendsDirectly' | 'delivery'>[]
): InvoicingMode => (previews.some(p => directDelivery(p) !== null) ? 'approve' : 'draft');
