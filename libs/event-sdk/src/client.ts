/** The HTTP client behind the generated functions. Errors are returned, not thrown. */

type HeaderValue = string | number | boolean | null | undefined;
type HeaderInput = Headers | Record<string, HeaderValue>;

export interface ClientOptions {
  baseUrl?: string;
}

export interface Config extends ClientOptions, Omit<RequestInit, 'body' | 'headers' | 'method'> {
  fetch?: typeof fetch;
  headers?: HeaderInput;
}

export interface RequestOptions extends Config {
  client?: Client;
  method?: string;
  url?: string;
  path?: Record<string, unknown>;
  query?: object;
  body?: unknown;
}

type ResolvedOptions = RequestOptions & { headers: Headers; url: string };

/** The operation's own headers keep their types; others are free. */
type TypedHeaders<H> = Headers | (Record<string, HeaderValue> & H);

/** Options for one operation: its typed parameters plus per-call fetch settings. */
export type Options<TParams> = Omit<
  RequestOptions,
  'body' | 'headers' | 'method' | 'path' | 'query' | 'url'
> &
  Omit<TParams, 'headers'> &
  (TParams extends { headers: infer H }
    ? { headers: TypedHeaders<H> }
    : { headers?: TParams extends { headers?: infer H } ? TypedHeaders<H> : HeaderInput });

export type RequestResult<TData, TError> = Promise<
  ({ data: TData; error: undefined } | { data: undefined; error: TError }) & {
    /** Undefined when the request never got a response. */
    response?: Response;
  }
>;

type RequestInterceptor = (options: ResolvedOptions) => void | Promise<void>;
type ResponseInterceptor = (
  response: Response,
  options: ResolvedOptions
) => Response | Promise<Response>;
type ErrorInterceptor = (
  error: unknown,
  response: Response | undefined,
  options: RequestOptions
) => unknown;

const interceptorList = <T>() => {
  const fns: T[] = [];
  return { fns, use: (fn: T) => void fns.push(fn) };
};

const mergeHeaders = (...sources: (HeaderInput | undefined)[]) => {
  const merged = new Headers();
  for (const source of sources) {
    const entries = source instanceof Headers ? [...source] : Object.entries(source ?? {});
    for (const [key, value] of entries) {
      if (value === null) merged.delete(key);
      else if (value !== undefined) merged.set(key, String(value));
    }
  }
  return merged;
};

const mergeConfig = (a: Config, b: Config): Config => {
  const config = { ...a, ...b, headers: mergeHeaders(a.headers, b.headers) };
  config.baseUrl = config.baseUrl?.replace(/\/$/, '');
  return config;
};

const buildUrl = ({ baseUrl = '', path = {}, query = {}, url }: ResolvedOptions) => {
  const pathname = url.replace(/\{(\w+)\}/g, (placeholder, name) => {
    const value = path[name];
    return value === undefined || value === null ? placeholder : encodeURIComponent(String(value));
  });
  const search = Object.entries(query).flatMap(([name, value]) =>
    (Array.isArray(value) ? value : [value])
      .filter(item => item !== undefined && item !== null)
      .map(
        item =>
          `${name}=${encodeURIComponent(item instanceof Date ? item.toISOString() : String(item))}`
      )
  );
  return (
    baseUrl +
    (pathname.startsWith('/') ? '' : '/') +
    pathname +
    (search.length ? `?${search.join('&')}` : '')
  );
};

const parseBody = async (response: Response) => {
  const type = response.headers.get('Content-Type')?.split(';')[0]?.trim().toLowerCase() ?? '';
  const isJson = type === 'application/json' || type.endsWith('+json');
  if (type && !isJson) return type.startsWith('text/') ? response.text() : response.blob();
  if (!type) {
    if (!response.body) return null;
    const blob = await response.blob();
    return blob.size ? blob : {};
  }
  const text = await response.text();
  return text ? JSON.parse(text) : {};
};

const parseError = async (response: Response) => {
  const text = await response.text();
  try {
    return JSON.parse(text) as unknown;
  } catch {
    return text;
  }
};

export const createConfig = (config: Config = {}): Config => config;

export const createClient = (initial: Config = {}) => {
  let config = mergeConfig({}, initial);
  const interceptors = {
    request: interceptorList<RequestInterceptor>(),
    response: interceptorList<ResponseInterceptor>(),
    error: interceptorList<ErrorInterceptor>(),
  };

  const request = async <TData, TError>(
    options: RequestOptions & { url: string }
  ): RequestResult<TData, TError> => {
    let response: Response | undefined;
    try {
      const resolved: ResolvedOptions = {
        ...config,
        ...options,
        fetch: options.fetch ?? config.fetch,
        headers: mergeHeaders(config.headers, options.headers),
      };
      const hasBody = options.body !== undefined;
      if (hasBody && !resolved.headers.has('Content-Type')) {
        resolved.headers.set('Content-Type', 'application/json');
      }
      const url = buildUrl(resolved);
      for (const intercept of interceptors.request.fns) await intercept(resolved);

      response = await (resolved.fetch ?? globalThis.fetch)(url, {
        ...resolved,
        body: hasBody ? JSON.stringify(resolved.body) : undefined,
      });
      for (const intercept of interceptors.response.fns) {
        response = await intercept(response, resolved);
      }
      if (!response.ok) throw await parseError(response);
      return { data: (await parseBody(response)) as TData, error: undefined, response };
    } catch (caught) {
      let error: unknown = caught;
      for (const intercept of interceptors.error.fns) {
        error = await intercept(error, response, options);
      }
      return { data: undefined, error: (error || {}) as TError, response };
    }
  };

  return {
    interceptors,
    request,
    getConfig: () => ({ ...config }),
    setConfig: (next: Config) => (config = mergeConfig(config, next)),
  };
};

export type Client = ReturnType<typeof createClient>;

/** Shared instance, used unless a call passes its own `client`. */
export const client = createClient();

export const request = <TData, TError>(method: string, url: string, options: RequestOptions = {}) =>
  (options.client ?? client).request<TData, TError>({ ...options, method, url });
