import type { OrderDto, OrderLineDto, OrderStatus, PaymentProvider } from '@/lib/eventuras-sdk';

/** Payment methods that can be sent to the accounting system as an invoice. */
export const INVOICEABLE_PAYMENT_METHODS: readonly PaymentProvider[] = [
  'PowerOfficeEmailInvoice',
  'PowerOfficeEHFInvoice',
];

/** The API only accepts changes to Draft and Verified orders. */
export const canEditOrder = (status?: OrderStatus | null): boolean =>
  status === 'Draft' || status === 'Verified';

export const canVerifyOrder = (status?: OrderStatus | null): boolean => status === 'Draft';

/** The domain allows cancelling from any status; the UI keeps it to orders not yet invoiced. */
export const canCancelOrder = (status?: OrderStatus | null): boolean => canEditOrder(status);

export const hasInvoiceablePaymentMethod = (method?: PaymentProvider | null): boolean =>
  method != null && INVOICEABLE_PAYMENT_METHODS.includes(method);

export const canInvoiceOrder = (order: Pick<OrderDto, 'status' | 'paymentMethod'>): boolean =>
  order.status === 'Verified' && hasInvoiceablePaymentMethod(order.paymentMethod);

export const orderBadgeStatus = (status?: OrderStatus | null) => {
  switch (status) {
    case 'Verified':
    case 'Invoiced':
      return 'success' as const;
    case 'Cancelled':
    case 'Refunded':
      return 'error' as const;
    default:
      return 'neutral' as const;
  }
};

/** Translation key for an order status: Verified → common.order.status.labels.verified. */
export const orderStatusLabelKey = (status?: OrderStatus | null): string =>
  `common.order.status.labels.${status ? status.charAt(0).toLowerCase() + status.slice(1) : 'unknown'}`;

export type OrderTotals = { exVat: number; vat: number; incVat: number };

const lineExVat = (line: OrderLineDto) => (line.price ?? 0) * (line.quantity ?? 0);

/** The order's totals as the API gives them, summed from the lines when it does not. */
export const orderTotals = (order: Pick<OrderDto, 'items' | 'totalExVat' | 'totalIncVat'>) => {
  const lines = order.items ?? [];
  const exVat = order.totalExVat ?? lines.reduce((sum, line) => sum + lineExVat(line), 0);
  const incVat = order.totalIncVat ?? lines.reduce((sum, line) => sum + (line.lineTotal ?? 0), 0);
  return { exVat, vat: incVat - exVat, incVat } satisfies OrderTotals;
};
