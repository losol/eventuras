import { describe, expect, it } from 'vitest';

import { apiErrorMessage, validationMessages } from './api-error';

const serverError = (reference?: string) =>
  reference ? `Noe gikk galt. Referanse: ${reference}` : 'Noe gikk galt.';

describe('apiErrorMessage', () => {
  it('shows the message of a ValidationProblemDetails without the field name or title', () => {
    const body = {
      title: 'One or more validation errors occurred.',
      status: 400,
      errors: { '': ['Order 65 has no order lines.'] },
    };
    expect(apiErrorMessage(body, 'Failed', { status: 400, serverError })).toBe(
      'Order 65 has no order lines.'
    );
  });

  it('joins messages from several fields', () => {
    const body = {
      errors: { orderIds: ['Order 65 has no order lines.'], name: 'Name is required.' },
    };
    expect(apiErrorMessage(body, 'Failed', { status: 400, serverError })).toBe(
      'Order 65 has no order lines. Name is required.'
    );
  });

  it('uses a plain string body', () => {
    expect(apiErrorMessage('Order 65 was not found', 'Failed', { status: 404, serverError })).toBe(
      'Order 65 was not found'
    );
  });

  it('shows the server error with the header reference for a 500', () => {
    const body = { title: 'An error occurred while processing your request.', status: 500 };
    expect(
      apiErrorMessage(body, 'Failed', { status: 500, correlationId: 'abc-123', serverError })
    ).toBe('Noe gikk galt. Referanse: abc-123');
  });

  it('falls back to the reference in the body', () => {
    const body = { title: 'Oops', status: 500, correlationId: 'from-body' };
    expect(apiErrorMessage(body, 'Failed', { serverError })).toBe(
      'Noe gikk galt. Referanse: from-body'
    );
  });

  it('shows the server error without a reference when there is none', () => {
    expect(apiErrorMessage(undefined, 'Failed', { status: 502, serverError })).toBe(
      'Noe gikk galt.'
    );
  });

  it('prefers detail over title for a 4xx', () => {
    const body = { title: 'Bad Request', detail: 'The event has no project.' };
    expect(apiErrorMessage(body, 'Failed', { status: 400, serverError })).toBe(
      'The event has no project.'
    );
  });

  it('falls back when there is nothing readable', () => {
    expect(apiErrorMessage({}, 'Failed to send', { status: 403, serverError })).toBe(
      'Failed to send'
    );
    expect(apiErrorMessage('  ', 'Failed to send', { status: 400, serverError })).toBe(
      'Failed to send'
    );
  });
});

describe('validationMessages', () => {
  it('drops empty and repeated messages', () => {
    expect(validationMessages({ a: ['Same.', ''], b: ['Same.'], c: null })).toEqual(['Same.']);
  });

  it('handles a missing map', () => {
    expect(validationMessages(undefined)).toEqual([]);
  });
});
