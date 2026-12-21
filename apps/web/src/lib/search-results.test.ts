import { describe, expect, it } from 'vitest';

import type { SearchResultGroupDto, SearchResultItemDto } from '@/lib/eventuras-sdk';

import {
  flattenItems,
  isAdminPath,
  isSearchable,
  itemKey,
  itemLinks,
  itemText,
  moveIndex,
  normalizeQuery,
  safePath,
  searchPageHref,
  totalHits,
  visibleGroups,
  withItemOffsets,
} from './search-results';

const item = (overrides?: Partial<SearchResultItemDto>): SearchResultItemDto => ({
  type: 'Event',
  id: '1',
  uuid: null,
  title: 'Kurs i hjertesykdommer',
  subtitle: null,
  publicUrl: null,
  adminUrl: null,
  ...overrides,
});

const group = (
  type: SearchResultGroupDto['type'],
  items: SearchResultItemDto[],
  total = items.length
) => ({
  type,
  total,
  items,
});

describe('normalizeQuery and isSearchable', () => {
  it('trims and caps the query at 100 characters', () => {
    expect(normalizeQuery('  ab  ')).toBe('ab');
    expect(normalizeQuery('x'.repeat(150))).toHaveLength(100);
    expect(normalizeQuery(undefined)).toBe('');
  });

  it('needs at least two characters after trimming', () => {
    expect(isSearchable('a')).toBe(false);
    expect(isSearchable(' a ')).toBe(false);
    expect(isSearchable('ab')).toBe(true);
  });

  it('encodes the query in the search page link', () => {
    expect(searchPageHref(' Ola & Kari ')).toBe('/search?q=Ola%20%26%20Kari');
  });
});

describe('groups', () => {
  const groups = [
    group('Event', [item({ id: '1' }), item({ id: '2' })], 7),
    group('Collection', []),
    group('Order', [item({ type: 'Order', id: '9' })]),
  ];

  it('drops empty groups and keeps the API order', () => {
    expect(visibleGroups({ groups }).map(g => g.type)).toEqual(['Event', 'Order']);
    expect(visibleGroups(null)).toEqual([]);
  });

  it('flattens items in display order and sums totals', () => {
    expect(flattenItems(visibleGroups({ groups })).map(itemKey)).toEqual([
      'Event:1',
      'Event:2',
      'Order:9',
    ]);
    expect(totalHits(groups)).toBe(8);
  });

  it('gives each group the flat index of its first item', () => {
    expect(withItemOffsets(visibleGroups({ groups })).map(g => g.offset)).toEqual([0, 2]);
  });
});

describe('moveIndex', () => {
  it('starts at the first item going down and the last going up', () => {
    expect(moveIndex(-1, 1, 3)).toBe(0);
    expect(moveIndex(-1, -1, 3)).toBe(2);
  });

  it('wraps at both ends', () => {
    expect(moveIndex(2, 1, 3)).toBe(0);
    expect(moveIndex(0, -1, 3)).toBe(2);
    expect(moveIndex(1, 1, 3)).toBe(2);
  });

  it('has nothing to select in an empty list', () => {
    expect(moveIndex(0, 1, 0)).toBe(-1);
  });
});

describe('itemLinks', () => {
  const both = item({ publicUrl: '/events/1', adminUrl: '/admin/events/1' });

  it('opens the public page outside the admin area', () => {
    expect(itemLinks(both, false)).toMatchObject({
      primary: '/events/1',
      secondary: '/admin/events/1',
    });
  });

  it('opens the admin page inside the admin area', () => {
    expect(itemLinks(both, true)).toMatchObject({
      primary: '/admin/events/1',
      secondary: '/events/1',
    });
  });

  it('opens the only URL an item has, wherever the user is', () => {
    const adminOnly = item({ type: 'User', adminUrl: '/admin/users/abc' });
    expect(itemLinks(adminOnly, false)).toMatchObject({
      primary: '/admin/users/abc',
      secondary: null,
    });
    const publicOnly = item({ type: 'Collection', publicUrl: '/collections/3' });
    expect(itemLinks(publicOnly, true)).toMatchObject({
      primary: '/collections/3',
      secondary: null,
    });
  });

  it('ignores URLs that leave the site', () => {
    const external = item({ publicUrl: '//evil.example/x', adminUrl: 'https://evil.example' });
    expect(itemLinks(external, false).primary).toBeNull();
  });
});

describe('safePath', () => {
  it.each([
    ['/events/1', '/events/1'],
    ['//evil.example', null],
    ['/\\evil.example', null],
    ['javascript:alert(1)', null],
    [null, null],
  ])('%s -> %s', (input, expected) => {
    expect(safePath(input)).toBe(expected);
  });
});

describe('isAdminPath', () => {
  it.each([
    ['/admin', true],
    ['/admin/events/1', true],
    ['/administrator', false],
    ['/events', false],
    [null, false],
  ])('%s -> %s', (path, expected) => {
    expect(isAdminPath(path)).toBe(expected);
  });
});

describe('itemText', () => {
  it('puts the name next to the number for registrations and orders', () => {
    expect(itemText(item({ type: 'Order', title: '#17', subtitle: 'Ola Nordmann' }))).toEqual({
      title: '#17 · Ola Nordmann',
      subtitle: null,
    });
  });

  it('keeps title and subtitle apart for other types', () => {
    expect(itemText(item({ subtitle: '12. mars' }))).toEqual({
      title: 'Kurs i hjertesykdommer',
      subtitle: '12. mars',
    });
  });

  it('shows the bare number when a registration has no name', () => {
    expect(itemText(item({ type: 'Registration', title: '#3', subtitle: ' ' }))).toEqual({
      title: '#3',
      subtitle: null,
    });
  });
});
