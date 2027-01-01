import { describe, expect, it, vi } from 'vitest';

import { createClient, type Options, request, client as shared } from './client.js';

const JSON_TYPE = { 'Content-Type': 'application/json; charset=utf-8' };

const setup = (respond: () => Response = () => new Response('{}', { headers: JSON_TYPE })) => {
  const fetch = vi.fn(async (_url: unknown, _init?: RequestInit) => respond());
  const client = createClient({ baseUrl: 'http://api.test/', fetch, headers: { 'X-Base': '1' } });
  const sent = () => {
    const [url, init] = fetch.mock.calls[0]!;
    return {
      url,
      body: init?.body,
      method: init?.method,
      headers: Object.fromEntries(new Headers(init?.headers)),
    };
  };
  return { client, fetch, sent };
};

describe('requests', () => {
  it('builds the URL from path and query', async () => {
    const { client, sent } = setup();
    const query = {
      Search: 'a b&ø',
      Statuses: ['Draft', 'Verified'],
      Count: 0,
      Off: false,
      None: null,
      Unset: undefined,
    };
    await request('GET', '/v3/users/{id}', { client, path: { id: 'a/b' }, query });
    expect(sent().url).toBe(
      'http://api.test/v3/users/a%2Fb?Search=a%20b%26%C3%B8&Statuses=Draft&Statuses=Verified&Count=0&Off=false'
    );
  });

  it('keeps the host when the path has no leading slash', async () => {
    const { client, sent } = setup();
    await client.request({ method: 'GET', url: 'v3/users' });
    expect(sent().url).toBe('http://api.test/v3/users');
  });

  it('sends JSON, and no content type without a body', async () => {
    const withBody = setup();
    await request('PUT', '/x', { client: withBody.client, body: { name: 'å' } });
    expect(withBody.sent()).toMatchObject({
      method: 'PUT',
      body: '{"name":"å"}',
      headers: { 'content-type': 'application/json' },
    });
    const without = setup();
    await request('GET', '/x', { client: without.client });
    expect(without.sent().headers).toEqual({ 'x-base': '1' });
  });

  it('merges headers per call, and lets interceptors change them', async () => {
    const { client, sent } = setup();
    client.interceptors.request.use(options => options.headers.set('Authorization', 'Bearer t'));
    await request('GET', '/x', { client, headers: { 'X-Base': null, 'Eventuras-Org-Id': 9 } });
    expect(sent().headers).toEqual({ authorization: 'Bearer t', 'eventuras-org-id': '9' });
  });
});

describe('configuration', () => {
  it('waits for async interceptors, such as one that fetches a token', async () => {
    const { client, sent } = setup();
    client.interceptors.request.use(async options => {
      await new Promise(resolve => setTimeout(resolve, 5));
      options.headers.set('Authorization', 'Bearer t');
    });
    await request('GET', '/x', { client });
    expect(sent().headers).toMatchObject({ authorization: 'Bearer t' });
  });

  it('keeps concurrent requests apart', async () => {
    const { client, fetch } = setup();
    client.interceptors.request.use(async options => {
      await new Promise(resolve => setTimeout(resolve, 5));
      options.headers.set('X-Seen', options.headers.get('X-User')!);
    });
    await Promise.all(
      ['a', 'b'].map(user => request('GET', '/x', { client, headers: { 'X-User': user } }))
    );
    const seen = fetch.mock.calls
      .map(([, init]) => new Headers(init?.headers))
      .map(h => [h.get('X-User'), h.get('X-Seen')]);
    expect(seen).toEqual([
      ['a', 'a'],
      ['b', 'b'],
    ]);
  });

  it('passes fetch options through, and lets a call override the configuration', async () => {
    const { client, fetch } = setup();
    client.setConfig({ cache: 'force-cache' });
    const { signal } = new AbortController();
    const options = {
      client,
      signal,
      cache: 'no-store' as const,
      next: { revalidate: 5 },
      fetch: undefined,
    };
    await request('GET', '/x', options);
    expect(fetch.mock.calls[0]![1]).toMatchObject({
      signal,
      cache: 'no-store',
      next: { revalidate: 5 },
    });
  });

  it('merges setConfig, and uses the shared client by default', async () => {
    const { fetch } = setup();
    shared.setConfig({ baseUrl: 'http://shared.test/', fetch });
    shared.setConfig({ headers: { 'X-Later': '1' } });
    await request('GET', '/x');
    expect(fetch.mock.calls[0]![0]).toBe('http://shared.test/x');
    expect(new Headers(fetch.mock.calls[0]![1]?.headers).get('X-Later')).toBe('1');
  });

  it('keeps an explicit content type, and sends null and false as JSON', async () => {
    const { client, fetch } = setup();
    await request('POST', '/x', {
      client,
      body: null,
      headers: { 'Content-Type': 'application/merge-patch+json' },
    });
    await request('POST', '/x', { client, body: false });
    expect(fetch.mock.calls.map(([, init]) => init?.body)).toEqual(['null', 'false']);
    expect(new Headers(fetch.mock.calls[0]![1]?.headers).get('Content-Type')).toBe(
      'application/merge-patch+json'
    );
  });

  it('leaves a missing path value visible, and writes dates as ISO', async () => {
    const { client, sent } = setup();
    await request('GET', '/x/{id}', { client, path: {}, query: { From: new Date(0) } });
    expect(sent().url).toBe('http://api.test/x/{id}?From=1970-01-01T00%3A00%3A00.000Z');
  });

  it('types the headers an operation declares', () => {
    type Optional = Options<{ headers?: { Org?: number } }>;
    type Required = Options<{ headers: { Org: number } }>;
    const valid: Optional = { headers: { Org: 1, Other: 'x' } };
    // @ts-expect-error wrong type for a declared header
    const wrong: Optional = { headers: { Org: 'x' } };
    // @ts-expect-error required header is missing
    const missing: Required = {};
    expect([valid, wrong, missing]).toHaveLength(3);
  });
});

describe('responses', () => {
  const send = (respond: () => Response) => request('GET', '/x', { client: setup(respond).client });

  it.each([
    ['JSON', () => new Response('{"id":1}', { headers: JSON_TYPE }), { id: 1 }],
    [
      'problem+json, whatever the case',
      () => new Response('{"a":1}', { headers: { 'Content-Type': 'Application/Problem+JSON' } }),
      { a: 1 },
    ],
    ['an empty JSON body', () => new Response('', { headers: JSON_TYPE }), {}],
    ['204', () => new Response(null, { status: 204 }), null],
    ['text', () => new Response('hei', { headers: { 'Content-Type': 'text/plain' } }), 'hei'],
  ])('parses %s', async (_, respond, data) => {
    expect(await send(respond)).toMatchObject({ data, error: undefined });
  });

  it('returns files as a blob', async () => {
    const { data } = await send(
      () => new Response('%PDF', { headers: { 'Content-Type': 'application/pdf' } })
    );
    expect(data).toBeInstanceOf(Blob);
  });

  it('does not guess at a body without a content type', async () => {
    const untyped = await send(() => new Response(new Uint8Array([104, 101, 105])));
    expect(await (untyped.data as Blob).text()).toBe('hei');
    expect((await send(() => new Response(new Uint8Array()))).data).toEqual({});
  });

  it('returns errors instead of throwing', async () => {
    const problem = await send(() => new Response('{"title":"Bad"}', { status: 400 }));
    expect(problem).toMatchObject({
      data: undefined,
      error: { title: 'Bad' },
      response: { status: 400 },
    });
    expect((await send(() => new Response('boom', { status: 500 }))).error).toBe('boom');
    expect((await send(() => new Response('', { status: 404 }))).error).toEqual({});
  });

  it('uses what response and error interceptors return', async () => {
    const replaced = setup();
    replaced.client.interceptors.response.use(
      async () => new Response('{"new":true}', { headers: JSON_TYPE })
    );
    expect((await request('GET', '/x', { client: replaced.client })).data).toEqual({ new: true });
    const failing = setup(() => new Response('{"title":"Bad"}', { status: 400 }));
    failing.client.interceptors.error.use((error, response) => ({
      error,
      status: response?.status,
    }));
    const { error } = await request('GET', '/x', { client: failing.client });
    expect(error).toEqual({ error: { title: 'Bad' }, status: 400 });
  });

  it('reports network failures without a response, through the error interceptor', async () => {
    const failure = new TypeError('fetch failed');
    const { client } = setup(() => {
      throw failure;
    });
    const seen = vi.fn((error: unknown) => error);
    client.interceptors.error.use(seen);
    expect(await request('GET', '/x', { client })).toEqual({
      data: undefined,
      error: failure,
      response: undefined,
    });
    expect(seen).toHaveBeenCalledOnce();
  });
});
