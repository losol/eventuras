import type { InvoicePreviewDto, OrderDto } from '@/lib/eventuras-sdk';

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

/** Orders invoiced straight to the customer, and their total; total is null when one lacks it. */
export const directSummary = (
  orders: Pick<OrderDto, 'orderId' | 'totalIncVat'>[],
  previews: Record<number, Pick<InvoicePreviewDto, 'sendsDirectly' | 'delivery'>>
) => {
  const direct = orders.filter(o => directDelivery(previews[o.orderId!]) !== null);
  const total = direct.every(o => typeof o.totalIncVat === 'number')
    ? direct.reduce((sum, o) => sum + (o.totalIncVat ?? 0), 0)
    : null;
  return { count: direct.length, total };
};

/** Sending to customers can't be undone, so it needs a confirmation first. */
export const needsConfirmation = (summary: { count: number }) => summary.count > 0;
