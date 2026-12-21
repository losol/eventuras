export type PaymentBadge = {
  status: 'success' | 'warning' | 'info' | 'neutral';
  /** Key under admin.orders.details. */
  labelKey:
    | 'paid'
    | 'unpaid'
    | 'notSentFromAccounting'
    | 'credited'
    | 'writtenOff'
    | 'settled'
    | 'reversed'
    | 'paymentUnknown';
};

/**
 * Badge for an `InvoicePaymentState` checked in the accounting system.
 * Takes a string so a state the web does not know yet falls back to Unknown.
 */
export const paymentStateBadge = (state?: string | null): PaymentBadge => {
  switch (state) {
    case 'Paid':
      return { status: 'success', labelKey: 'paid' };
    case 'Unpaid':
      return { status: 'warning', labelKey: 'unpaid' };
    case 'NotSent':
      return { status: 'info', labelKey: 'notSentFromAccounting' };
    case 'Credited':
      return { status: 'info', labelKey: 'credited' };
    case 'WrittenOff':
      return { status: 'neutral', labelKey: 'writtenOff' };
    // Nothing outstanding, but not known whether it was paid, credited or written off.
    case 'Settled':
      return { status: 'success', labelKey: 'settled' };
    case 'Reversed':
      return { status: 'neutral', labelKey: 'reversed' };
    default:
      return { status: 'neutral', labelKey: 'paymentUnknown' };
  }
};

/** Badge for the invoice's stored paid flag, before anyone has checked. */
export const paidFlagBadge = (paid?: boolean | null): PaymentBadge =>
  paid ? paymentStateBadge('Paid') : paymentStateBadge('Unpaid');
