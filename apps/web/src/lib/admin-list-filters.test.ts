import { describe, expect, it } from 'vitest';

import {
  hasActiveFilters,
  listFilterHref,
  ORDER_STATUS_TABS,
  parseListFilters,
  REGISTRATION_STATUS_TABS,
  SEARCH_MAX_LENGTH,
  toListQuery,
} from './admin-list-filters';

describe('parseListFilters', () => {
  it('defaults to all statuses, no search, page 1', () => {
    expect(parseListFilters({}, ORDER_STATUS_TABS)).toEqual({
      status: 'all',
      q: undefined,
      eventId: undefined,
      page: 1,
    });
  });

  it('reads known values', () => {
    expect(
      parseListFilters(
        { status: 'invoiced', q: '  Ola  ', event: '42', page: '3' },
        ORDER_STATUS_TABS
      )
    ).toEqual({ status: 'invoiced', q: 'Ola', eventId: 42, page: 3 });
  });

  it.each([
    ['unknown status', { status: 'waitingList' }],
    ['prototype key', { status: 'toString' }],
  ])('falls back to all on %s', (_, params) => {
    expect(parseListFilters(params, ORDER_STATUS_TABS).status).toBe('all');
  });

  it.each(['0', '-1', '1.5', 'abc', '9999999999999999999'])(
    'ignores malformed numbers like %s',
    value => {
      const filters = parseListFilters({ event: value, page: value }, ORDER_STATUS_TABS);
      expect(filters.eventId).toBeUndefined();
      expect(filters.page).toBe(1);
    }
  );

  it('takes the first value of a repeated param', () => {
    expect(parseListFilters({ q: ['a', 'b'] }, ORDER_STATUS_TABS).q).toBe('a');
  });

  it('treats a blank search as none and clips long ones to the API limit', () => {
    expect(parseListFilters({ q: '   ' }, ORDER_STATUS_TABS).q).toBeUndefined();
    expect(parseListFilters({ q: 'x'.repeat(150) }, ORDER_STATUS_TABS).q).toHaveLength(
      SEARCH_MAX_LENGTH
    );
  });
});

describe('listFilterHref', () => {
  it('resets the page and keeps the other filters', () => {
    expect(listFilterHref('status=draft&q=ola&page=4', { eventId: 7 })).toBe(
      '?status=draft&q=ola&event=7'
    );
  });

  it('drops defaults instead of writing them', () => {
    expect(
      listFilterHref('status=draft&q=ola&event=7', { status: 'all', q: ' ', eventId: null })
    ).toBe('?');
  });

  it('sets a trimmed search term', () => {
    expect(listFilterHref('', { q: '  kari ' })).toBe('?q=kari');
  });
});

describe('toListQuery', () => {
  it('sends only newest-first for the default view', () => {
    const filters = parseListFilters({}, ORDER_STATUS_TABS);
    expect(toListQuery(filters, ORDER_STATUS_TABS)).toEqual({ Descending: true });
  });

  it('maps a tab to its statuses and passes search and event', () => {
    const filters = parseListFilters(
      { status: 'attended', q: 'kurs', event: '5' },
      REGISTRATION_STATUS_TABS
    );
    expect(toListQuery(filters, REGISTRATION_STATUS_TABS)).toEqual({
      Statuses: ['Attended', 'Finished'],
      Search: 'kurs',
      EventId: 5,
      Descending: true,
    });
  });
});

describe('hasActiveFilters', () => {
  it('is false for the default view and true once anything narrows it', () => {
    expect(hasActiveFilters(parseListFilters({ page: '2' }, ORDER_STATUS_TABS))).toBe(false);
    expect(hasActiveFilters(parseListFilters({ q: 'x' }, ORDER_STATUS_TABS))).toBe(true);
    expect(hasActiveFilters(parseListFilters({ event: '1' }, ORDER_STATUS_TABS))).toBe(true);
  });
});
