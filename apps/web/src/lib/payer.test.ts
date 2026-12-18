import { describe, expect, it } from 'vitest';

import type { PaymentMethodOptionDto, RegistrationDto, UserDto } from '@/lib/eventuras-sdk';

import {
  choosePaymentMethod,
  isNorway,
  isValidNorwegianOrganizationNumber,
  normalizeOrganizationNumber,
  paymentFormValuesFromRegistration,
  paymentMethodForPayer,
} from './payer';

const user: UserDto = { name: 'Kari Nordmann', email: 'kari@example.com' } as UserDto;

describe('isValidNorwegianOrganizationNumber', () => {
  it.each(['974760673', '974 760 673', 'NO 974 760 673 MVA', '123456785'])('accepts %s', value => {
    expect(isValidNorwegianOrganizationNumber(value)).toBe(true);
  });

  it.each(['974760674', '12345678', '1234567890', 'abc', ''])('rejects %s', value => {
    expect(isValidNorwegianOrganizationNumber(value)).toBe(false);
  });
});

describe('normalizeOrganizationNumber', () => {
  it('keeps only the digits', () => {
    expect(normalizeOrganizationNumber('NO 974 760 673 MVA')).toBe('974760673');
  });
});

describe('isNorway', () => {
  it.each(['Norway', 'norge', ' NO '])('treats %s as Norway', value => {
    expect(isNorway(value)).toBe(true);
  });

  it('treats other countries as foreign', () => {
    expect(isNorway('Sweden')).toBe(false);
  });
});

describe('paymentMethodForPayer', () => {
  it('sends EHF to organizations and email to people', () => {
    expect(paymentMethodForPayer('Private')).toBe('PowerOfficeEmailInvoice');
    expect(paymentMethodForPayer('OwnCompany')).toBe('PowerOfficeEHFInvoice');
    expect(paymentMethodForPayer('OtherOrganization')).toBe('PowerOfficeEHFInvoice');
  });
});

describe('paymentFormValuesFromRegistration', () => {
  it('restores an organization payer', () => {
    const values = paymentFormValuesFromRegistration(user, {
      payerType: 'OtherOrganization',
      customerName: 'Oslo kommune',
      customerEmail: 'per.hansen@example.com',
      customerVatNumber: '974760673',
      customerInvoiceReference: '12345',
      customerContactName: 'Per Hansen',
      customerAddress: 'Rådhusplassen 1',
      customerZip: '0037',
      customerCity: 'Oslo',
      customerCountry: 'Norway',
    } as RegistrationDto);

    expect(values).toMatchObject({
      payerType: 'OtherOrganization',
      organizationName: 'Oslo kommune',
      contactName: 'Per Hansen',
      contactEmail: 'per.hansen@example.com',
      invoiceReference: '12345',
      address: 'Rådhusplassen 1',
    });
  });

  it('treats an old business registration as own company without its name', () => {
    const values = paymentFormValuesFromRegistration(user, {
      customerName: 'Kari Nordmann',
      customerEmail: 'kari@example.com',
      customerVatNumber: '974760673',
    } as RegistrationDto);

    expect(values).toMatchObject({
      payerType: 'OwnCompany',
      organizationName: '',
      vatNumber: '974760673',
      contactName: 'Kari Nordmann',
      contactEmail: 'kari@example.com',
    });
  });

  it('treats an old registration without organization number as private', () => {
    const values = paymentFormValuesFromRegistration(user, {
      customerZip: '0150',
      customerCity: 'Oslo',
    } as RegistrationDto);

    expect(values).toMatchObject({
      payerType: 'Private',
      vatNumber: '',
      zip: '0150',
      city: 'Oslo',
      country: 'Norway',
    });
  });
});

describe('choosePaymentMethod', () => {
  const option = (provider: PaymentMethodOptionDto['provider'], isDefault = false) =>
    ({ provider, isDefault }) as PaymentMethodOptionDto;

  it('keeps the usual method when there is no list', () => {
    expect(choosePaymentMethod('Private')).toBe('PowerOfficeEmailInvoice');
  });

  it('keeps the usual method when the organization offers it', () => {
    const options = [option('PowerOfficeEmailInvoice', true), option('PowerOfficeEHFInvoice')];
    expect(choosePaymentMethod('OwnCompany', options)).toBe('PowerOfficeEHFInvoice');
  });

  it('falls back to the default when the usual method is not offered', () => {
    const options = [option('EmailInvoice'), option('StripeInvoice', true)];
    expect(choosePaymentMethod('Private', options)).toBe('StripeInvoice');
  });

  it('falls back to the first method when there is no default', () => {
    expect(choosePaymentMethod('Private', [option('EmailInvoice')])).toBe('EmailInvoice');
  });
});
