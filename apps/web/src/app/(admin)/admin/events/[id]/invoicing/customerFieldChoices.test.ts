import { describe, expect, it } from 'vitest';

import type { CustomerFieldDifferenceDto } from '@/lib/eventuras-sdk';

import {
  defaultChoices,
  fieldsToUpdate,
  isFilledIn,
  needsReview,
  overwriteAll,
} from './customerFieldChoices';

const fields: CustomerFieldDifferenceDto[] = [
  {
    field: 'Email',
    accountingValue: 'faktura@firma.no',
    eventurasValue: 'ola@firma.no',
    updatedByDefault: false,
  },
  {
    field: 'Address',
    accountingValue: null,
    eventurasValue: 'Storgata 1, 0155 Oslo',
    updatedByDefault: true,
  },
];

describe('customer field choices', () => {
  it('starts from the default rules', () => {
    expect(defaultChoices(fields)).toEqual({ Email: 'keep', Address: 'update' });
  });

  it('overwrites every field when asked', () => {
    expect(fieldsToUpdate(overwriteAll(fields))).toEqual(['Email', 'Address']);
  });

  it('sends only the fields chosen for update', () => {
    expect(fieldsToUpdate({ Email: 'keep', Address: 'update', Name: 'update' })).toEqual([
      'Address',
      'Name',
    ]);
  });

  it('treats an empty accounting value as filled in', () => {
    expect(isFilledIn(fields[1])).toBe(true);
    expect(isFilledIn(fields[0])).toBe(false);
  });

  it('asks only when an existing customer has a field that differs', () => {
    expect(needsReview({ supportsCustomers: true, customerExists: true, fields })).toBe(true);
    expect(
      needsReview({ supportsCustomers: true, customerExists: true, fields: [fields[1]] })
    ).toBe(false);
    expect(needsReview({ supportsCustomers: true, customerExists: false, fields: [] })).toBe(false);
    expect(needsReview({ supportsCustomers: false, customerExists: false, fields: [] })).toBe(
      false
    );
  });
});
