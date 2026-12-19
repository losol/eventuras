import type { OrderStatus, RegistrationStatus } from '@/lib/eventuras-sdk';

/** The API rejects longer search terms. */
export const SEARCH_MAX_LENGTH = 100;

/** Status tabs on the admin order list, in display order. `all` sends no status filter. */
export const ORDER_STATUS_TABS = {
  all: [],
  draft: ['Draft'],
  verified: ['Verified'],
  invoiced: ['Invoiced'],
  cancelled: ['Cancelled'],
  refunded: ['Refunded'],
} as const satisfies Record<string, readonly OrderStatus[]>;

/** Status tabs on the admin registration list, in display order. */
export const REGISTRATION_STATUS_TABS = {
  all: [],
  draft: ['Draft'],
  verified: ['Verified'],
  waitingList: ['WaitingList'],
  attended: ['Attended', 'Finished'],
  notAttended: ['NotAttended'],
  cancelled: ['Cancelled'],
} as const satisfies Record<string, readonly RegistrationStatus[]>;

export type OrderStatusTab = keyof typeof ORDER_STATUS_TABS;
export type RegistrationStatusTab = keyof typeof REGISTRATION_STATUS_TABS;

export type ListFilters<Tab extends string> = {
  status: Tab;
  q?: string;
  eventId?: number;
  page: number;
};

type RawParams = Record<string, string | string[] | undefined>;

const first = (value: string | string[] | undefined) => (Array.isArray(value) ? value[0] : value);

const positiveInt = (value: string | undefined): number | undefined => {
  if (!value || !/^\d+$/.test(value)) return undefined;
  const n = Number.parseInt(value, 10);
  return n >= 1 && Number.isSafeInteger(n) ? n : undefined;
};

/** Read `?status=&q=&event=&page=` leniently: unknown or malformed values fall back to the defaults. */
export function parseListFilters<Tab extends string>(
  params: RawParams,
  tabs: Record<Tab, readonly string[]>
): ListFilters<Tab> {
  const status = first(params.status);
  const q = first(params.q)?.trim().slice(0, SEARCH_MAX_LENGTH).trim();
  return {
    status: (status && Object.hasOwn(tabs, status) ? status : 'all') as Tab,
    q: q || undefined,
    eventId: positiveInt(first(params.event)),
    page: positiveInt(first(params.page)) ?? 1,
  };
}

export type ListFilterChange = { status?: string; q?: string; eventId?: number | null };

/**
 * The query string after a filter change. Keeps unrelated params, drops
 * defaults, and resets the page, since the old page may be out of range.
 */
export function listFilterHref(current: URLSearchParams | string, change: ListFilterChange) {
  const params = new URLSearchParams(current);
  const set = (key: string, value: string | undefined) =>
    value ? params.set(key, value) : params.delete(key);

  if ('status' in change) set('status', change.status === 'all' ? undefined : change.status);
  if ('q' in change) set('q', change.q?.trim().slice(0, SEARCH_MAX_LENGTH).trim());
  if ('eventId' in change) set('event', change.eventId ? String(change.eventId) : undefined);
  params.delete('page');

  const qs = params.toString();
  return qs ? `?${qs}` : '?';
}

/** Filter part of the `getV3Orders` / `getV3Registrations` query. */
export function toListQuery<Tab extends string, S extends string>(
  filters: ListFilters<Tab>,
  tabs: Record<Tab, readonly S[]>
) {
  const statuses = tabs[filters.status];
  return {
    ...(statuses.length > 0 && { Statuses: [...statuses] }),
    ...(filters.q && { Search: filters.q }),
    ...(filters.eventId && { EventId: filters.eventId }),
    Descending: true,
  };
}

export const hasActiveFilters = (filters: ListFilters<string>) =>
  filters.status !== 'all' || !!filters.q || !!filters.eventId;
