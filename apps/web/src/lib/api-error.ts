/**
 * Turns an SDK error into a message an admin can act on. Unlike `formatApiError` from
 * `@eventuras/core/errors`, it drops validation field names and the ASP.NET generic titles, and
 * gives every server error the same short text with the request's reference.
 */

type ProblemBody = {
  errors?: Record<string, string[] | string | null | undefined> | null;
  detail?: string | null;
  title?: string | null;
  message?: string | null;
  status?: number | null;
  correlationId?: string | null;
};

export type ApiErrorOptions = {
  /** HTTP status of the response, when there was one. */
  status?: number | null;
  /** From the `X-Correlation-Id` response header; the body's `correlationId` is the fallback. */
  correlationId?: string | null;
  /** Text for a server error (5xx), in the user's language. */
  serverError: (reference?: string) => string;
};

const text = (value: unknown): string | undefined =>
  typeof value === 'string' && value.trim() ? value.trim() : undefined;

/** The messages in a ValidationProblemDetails `errors` map, without the field names. */
export function validationMessages(errors: ProblemBody['errors']): string[] {
  if (!errors || typeof errors !== 'object') return [];
  const messages = Object.values(errors)
    .flatMap(value => (Array.isArray(value) ? value : [value]))
    .map(text)
    .filter((message): message is string => message !== undefined);
  return [...new Set(messages)];
}

export function apiErrorMessage(raw: unknown, fallback: string, options: ApiErrorOptions): string {
  const body = raw && typeof raw === 'object' ? (raw as ProblemBody) : undefined;
  const reference = text(options.correlationId) ?? text(body?.correlationId);
  const status = options.status ?? body?.status ?? undefined;

  // A 5xx body is the server's internals, not something the admin can fix.
  if (status !== undefined && status >= 500) return options.serverError(reference);

  if (typeof raw === 'string') return text(raw) ?? fallback;
  if (!body) return fallback;

  const messages = validationMessages(body.errors);
  if (messages.length > 0) return messages.join(' ');

  return text(body.detail) ?? text(body.title) ?? text(body.message) ?? fallback;
}
