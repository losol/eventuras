import type { OrderDto, OrderStatus, PaymentProvider, RegistrationDto } from '@/lib/eventuras-sdk';
import { orderTotals } from '@/lib/order-rules';
import { isOrganizationPayer, normalizeOrganizationNumber } from '@/lib/payer';

import type { OrderStatistics } from './orderStatistics';

/** Filter tabs on the economy table, in display order. */
export const ECONOMY_FILTERS = [
  'all',
  'review',
  'ready',
  'unpaid',
  'paid',
  'draft',
  'cancelled',
] as const;
export type EconomyFilter = (typeof ECONOMY_FILTERS)[number];

export const isEconomyFilter = (value: unknown): value is EconomyFilter =>
  typeof value === 'string' && (ECONOMY_FILTERS as readonly string[]).includes(value);

/** Things to fix before the order can be invoiced. Keys under admin.economy.problems. */
export type EconomyProblem =
  'noOrderLines' | 'noPayer' | 'ehfWithoutOrgNumber' | 'registrationCancelled' | 'draft';

export type EconomyPayer = {
  kind: 'private' | 'organization';
  name?: string;
  orgNumber?: string;
};

export type EconomyRow = {
  /** Unique per order. */
  id: string;
  orderId: number;
  registrationId?: number;
  participantName?: string;
  participantEmail?: string;
  payer: EconomyPayer;
  paymentMethod?: PaymentProvider | null;
  /** Including VAT: what the invoice comes to. */
  amount: number;
  status?: OrderStatus;
  invoice?: { invoiceId?: number; paid: boolean };
  problems: EconomyProblem[];
  /** Why the order can't be verified now; undefined when it can (or isn't a draft). */
  verifyBlocker?: EconomyProblem;
};

const blank = (value?: string | null) => !value?.trim();
const firstFilled = (...values: (string | null | undefined)[]) =>
  values.find(value => !blank(value))?.trim();

/** Payer from the order, which copies it from the registration, falling back to the registration. */
export function payerOf(registration: RegistrationDto, order: OrderDto): EconomyPayer {
  const orgNumber = firstFilled(order.customerVatNumber, registration.customerVatNumber);
  // Registrations from before the payer step have no type: an org number meant a business.
  const isOrganization = registration.payerType
    ? isOrganizationPayer(registration.payerType)
    : orgNumber !== undefined;

  if (isOrganization) {
    return {
      kind: 'organization',
      name: firstFilled(order.customerName, registration.customerName),
      orgNumber,
    };
  }
  return {
    kind: 'private',
    name: firstFilled(order.customerName, registration.customerName, registration.user?.name),
  };
}

const isActive = (status?: OrderStatus) => status === 'Draft' || status === 'Verified';

/** Loaded lines, and none of them: nothing to invoice. Unloaded lines (undefined) don't count. */
export const hasNoOrderLines = (order: Pick<OrderDto, 'items'>) =>
  Array.isArray(order.items) && order.items.length === 0;

/** Problems with an order, in the order to show them. Only open orders get payer problems. */
export function problemsOf(
  registration: RegistrationDto,
  order: OrderDto,
  payer: EconomyPayer
): EconomyProblem[] {
  if (!isActive(order.status)) return [];

  const problems: EconomyProblem[] = [];
  // First, so it is the blocker: no override can invoice an order without lines.
  if (hasNoOrderLines(order)) problems.push('noOrderLines');
  if (registration.status === 'Cancelled') problems.push('registrationCancelled');

  const email = firstFilled(
    order.customerEmail,
    registration.customerEmail,
    registration.user?.email
  );
  if (blank(payer.name) && (payer.kind === 'organization' || blank(email))) {
    problems.push('noPayer');
  }

  const method = order.paymentMethod ?? registration.paymentMethod;
  if (
    method === 'PowerOfficeEHFInvoice' &&
    normalizeOrganizationNumber(payer.orgNumber ?? '') === ''
  ) {
    problems.push('ehfWithoutOrgNumber');
  }

  if (order.status === 'Draft') problems.push('draft');
  return problems;
}

/** Problems that hold a draft for the admin to review: verifying would likely send a bad invoice on. */
const BLOCKING: ReadonlySet<EconomyProblem> = new Set<EconomyProblem>([
  'noOrderLines',
  'registrationCancelled',
  'noPayer',
  'ehfWithoutOrgNumber',
]);

export const isBlockingProblem = (problem: EconomyProblem) => BLOCKING.has(problem);

/** Verifying anyway can't help: the order has to change first. */
export const canVerifyAnyway = (row: EconomyRow) => !row.problems.includes('noOrderLines');

/** Drafts the bulk action skips, and any open order without lines, for the admin to fix. */
export const needsReview = (row: EconomyRow) =>
  (row.status === 'Draft' && !!row.verifyBlocker) || row.problems.includes('noOrderLines');

export function buildEconomyRows(registrations: RegistrationDto[]): EconomyRow[] {
  const rows: EconomyRow[] = [];
  for (const registration of registrations) {
    for (const order of registration.orders ?? []) {
      if (order.orderId == null) continue;
      const payer = payerOf(registration, order);
      const problems = problemsOf(registration, order, payer);
      rows.push({
        id: `${registration.registrationId ?? 'r'}-${order.orderId}`,
        orderId: order.orderId,
        registrationId: registration.registrationId,
        participantName: firstFilled(registration.user?.name),
        participantEmail: firstFilled(registration.user?.email),
        payer,
        paymentMethod: order.paymentMethod ?? registration.paymentMethod,
        amount: orderTotals(order).incVat,
        status: order.status,
        invoice: order.invoice
          ? { invoiceId: order.invoice.invoiceId ?? undefined, paid: !!order.invoice.paid }
          : undefined,
        problems,
        verifyBlocker: order.status === 'Draft' ? problems.find(p => BLOCKING.has(p)) : undefined,
      });
    }
  }
  return rows.sort(
    (a, b) =>
      (a.participantName ?? '').localeCompare(b.participantName ?? '', 'nb') ||
      a.orderId - b.orderId
  );
}

export function matchesEconomyFilter(row: EconomyRow, filter: EconomyFilter): boolean {
  switch (filter) {
    case 'all':
      return true;
    case 'review':
      return needsReview(row);
    case 'ready':
      return row.status === 'Verified';
    case 'unpaid':
      return row.status === 'Invoiced' && !row.invoice?.paid;
    case 'paid':
      return row.status === 'Invoiced' && !!row.invoice?.paid;
    case 'draft':
      return row.status === 'Draft';
    case 'cancelled':
      return row.status === 'Cancelled' || row.status === 'Refunded';
  }
}

/** Orders in each filter tab, from the same statistics the summary shows; review needs the rows. */
export function economyFilterCounts(
  stats: OrderStatistics,
  rows: EconomyRow[]
): Record<EconomyFilter, number> {
  return {
    all: stats.totalOrders,
    review: rows.filter(needsReview).length,
    ready: stats.verifiedOrders,
    unpaid: stats.unpaidOrders,
    paid: stats.paidOrders,
    draft: stats.draftOrders,
    cancelled: stats.cancelledOrders + stats.refundedOrders,
  };
}

/** Drafts the bulk action can verify, and those it leaves for the admin to review. */
export function partitionDrafts(rows: EconomyRow[]) {
  return {
    verifiable: rows.filter(row => row.status === 'Draft' && !row.verifyBlocker),
    review: rows.filter(row => row.status === 'Draft' && needsReview(row)),
  };
}

/** Short channel for the payment column; key under admin.economy.paymentChannels. */
export type PaymentChannel = 'email' | 'ehf' | 'card' | 'vipps';

export function paymentChannel(method?: PaymentProvider | null): PaymentChannel | undefined {
  switch (method) {
    case 'EmailInvoice':
    case 'PowerOfficeEmailInvoice':
      return 'email';
    case 'PowerOfficeEHFInvoice':
      return 'ehf';
    case 'StripeInvoice':
    case 'StripeDirect':
      return 'card';
    case 'VippsInvoice':
    case 'VippsDirect':
      return 'vipps';
    default:
      return undefined;
  }
}
