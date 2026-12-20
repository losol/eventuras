import { describe, expect, it } from 'vitest';

import type { EventInvoicingSetupDto } from '@/lib/eventuras-sdk';

import {
  canInvoice,
  productBadge,
  productKey,
  projectBadge,
  projectNote,
  setupGate,
} from './invoicingSetup';

const product = (state: 'Exists' | 'Missing') => ({ productId: 1, code: 'P1', state });

describe('setupGate and canInvoice', () => {
  it('skips the check without an accounting system', () => {
    const setup: EventInvoicingSetupDto = { configured: false, ready: false, products: [] };
    expect(setupGate(setup)).toBe('skip');
    expect(canInvoice(setup)).toBe(true);
  });

  it('is ready when nothing is missing', () => {
    const setup: EventInvoicingSetupDto = {
      configured: true,
      ready: true,
      project: { state: 'Exists', code: 'EV-42' },
      products: [product('Exists')],
    };
    expect(setupGate(setup)).toBe('ready');
    expect(canInvoice(setup)).toBe(true);
  });

  it('lets an unavailable project through when the products exist', () => {
    const setup: EventInvoicingSetupDto = {
      configured: true,
      ready: true,
      project: { state: 'Unavailable', message: 'No access' },
      products: [product('Exists')],
    };
    expect(setupGate(setup)).toBe('ready');
  });

  it('blocks invoicing while something is missing', () => {
    expect(
      setupGate({ configured: true, ready: false, project: { state: 'Missing', code: 'EV-1' } })
    ).toBe('missing');
    const missingProduct: EventInvoicingSetupDto = {
      configured: true,
      ready: false,
      products: [product('Exists'), product('Missing')],
    };
    expect(setupGate(missingProduct)).toBe('missing');
    expect(canInvoice(missingProduct)).toBe(false);
  });

  it('never trusts ready over a missing product', () => {
    expect(setupGate({ configured: true, ready: true, products: [product('Missing')] })).toBe(
      'missing'
    );
  });
});

describe('projectNote', () => {
  it('describes the project for the one-line note', () => {
    expect(projectNote({ state: 'Exists', code: 'EV-42' })).toEqual({
      kind: 'code',
      code: 'EV-42',
    });
    expect(projectNote({ state: 'Disabled', code: 'X' })).toEqual({ kind: 'disabled' });
    expect(projectNote({ state: 'Unavailable', message: 'Not allowed' })).toEqual({
      kind: 'unavailable',
      message: 'Not allowed',
    });
    expect(projectNote({ state: 'Unavailable' })).toEqual({ kind: 'unavailable', message: null });
    expect(projectNote(null)).toEqual({ kind: 'none' });
    expect(projectNote({ state: 'Exists' })).toEqual({ kind: 'none' });
  });
});

describe('badges', () => {
  it('maps states to badge text and colour', () => {
    expect(projectBadge('Missing')).toEqual({ key: 'missing', status: 'warning' });
    expect(projectBadge('Disabled')?.key).toBe('disabled');
    expect(projectBadge('Unavailable')?.key).toBe('unavailable');
    expect(projectBadge(undefined)).toBeNull();
    expect(productBadge('Exists')).toEqual({ key: 'exists', status: 'success' });
    expect(productBadge('Missing')?.key).toBe('missing');
  });
});

describe('productKey', () => {
  it('tells variants of one product apart', () => {
    expect(productKey({ productId: 3 })).toBe('3-base');
    expect(productKey({ productId: 3, productVariantId: 9 })).toBe('3-9');
  });
});
