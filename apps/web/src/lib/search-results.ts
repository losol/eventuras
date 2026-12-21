import type {
  SearchResultDto,
  SearchResultGroupDto,
  SearchResultItemDto,
  SearchResultType,
} from '@/lib/eventuras-sdk';

/** The API answers 400 below this length, so the web never sends shorter queries. */
export const SEARCH_MIN_LENGTH = 2;
export const SEARCH_MAX_LENGTH = 100;
/** Items per group in the quick-search dialog and on the search page (the API's max is 20). */
export const QUICK_SEARCH_LIMIT = 5;
export const SEARCH_PAGE_LIMIT = 20;

export function normalizeQuery(raw: string | null | undefined): string {
  return (raw ?? '').trim().slice(0, SEARCH_MAX_LENGTH);
}

export function isSearchable(query: string): boolean {
  return normalizeQuery(query).length >= SEARCH_MIN_LENGTH;
}

export function searchPageHref(query: string): string {
  return `/search?q=${encodeURIComponent(normalizeQuery(query))}`;
}

/** Groups that have something to show, in the order the API returned them. */
export function visibleGroups(result: SearchResultDto | null | undefined): SearchResultGroupDto[] {
  return (result?.groups ?? []).filter(group => group.items.length > 0);
}

export function flattenItems(groups: readonly SearchResultGroupDto[]): SearchResultItemDto[] {
  return groups.flatMap(group => group.items);
}

/** Each group with the flat-list index of its first item, for option ids and the active row. */
export function withItemOffsets(
  groups: readonly SearchResultGroupDto[]
): { group: SearchResultGroupDto; offset: number }[] {
  let offset = 0;
  return groups.map(group => {
    const entry = { group, offset };
    offset += group.items.length;
    return entry;
  });
}

/** Sum of the groups' totals, which can exceed the items returned. */
export function totalHits(groups: readonly SearchResultGroupDto[]): number {
  return groups.reduce((sum, group) => sum + group.total, 0);
}

/** Next active index for arrow keys, wrapping at both ends; -1 when there is nothing to select. */
export function moveIndex(current: number, delta: number, count: number): number {
  if (count <= 0) return -1;
  if (current < 0) return delta > 0 ? 0 : count - 1;
  return (((current + delta) % count) + count) % count;
}

export function isAdminPath(pathname: string | null | undefined): boolean {
  return pathname === '/admin' || (pathname?.startsWith('/admin/') ?? false);
}

/** Only same-site paths are followed; anything else from the API is dropped. */
export function safePath(url: string | null | undefined): string | null {
  if (!url?.startsWith('/') || url.startsWith('//') || url.startsWith('/\\')) return null;
  return url;
}

export type SearchItemLinks = {
  publicUrl: string | null;
  adminUrl: string | null;
  /** What a click on the row or Enter opens: the admin page inside /admin, else the public one. */
  primary: string | null;
  /** The other URL when the item has both, opened with Shift+Enter. */
  secondary: string | null;
};

export function itemLinks(item: SearchResultItemDto, inAdmin: boolean): SearchItemLinks {
  const publicUrl = safePath(item.publicUrl);
  const adminUrl = safePath(item.adminUrl);
  const primary = inAdmin ? (adminUrl ?? publicUrl) : (publicUrl ?? adminUrl);
  let secondary: string | null = null;
  if (publicUrl && adminUrl) secondary = primary === adminUrl ? publicUrl : adminUrl;
  return { publicUrl, adminUrl, primary, secondary };
}

const NUMBERED_TYPES: ReadonlySet<SearchResultType> = new Set(['Registration', 'Order']);

/** Registrations and orders come as "#17" with the name in the subtitle; show them on one line. */
export function itemText(item: SearchResultItemDto): { title: string; subtitle: string | null } {
  const subtitle = item.subtitle?.trim() || null;
  if (NUMBERED_TYPES.has(item.type) && subtitle) {
    return { title: `${item.title} · ${subtitle}`, subtitle: null };
  }
  return { title: item.title, subtitle };
}

export function itemKey(item: SearchResultItemDto): string {
  return `${item.type}:${item.id}`;
}
