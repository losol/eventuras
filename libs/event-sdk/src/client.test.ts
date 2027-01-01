import { describe, expect, it, vi } from 'vitest';

import { createClient, request } from './client.js';

const JSON_TYPE = { 'Content-Type': 'application/json; charset=utf-8' };

const setup = (respond: () => Response = () => new Response('{}', { headers: JSON_TYPE })) => {
  const fetch = vi.fn(async (_url: unknown, _init?: RequestInit) => respond());
  const client = createClient({ baseUrl: 'http://api.test/', fetch, headers: { 'X-Base': '1' } });
  const sent = () => {
    const [url, init] = fetch.mock.calls[0]!;
    return { url, body: init?.body, method: init?.method, headers: Object.fromEntries(new Headers(init?.headers)) };
  };
  return { client, sent };
};

describe('requests', () => {
  it('builds the URL from path and query', async () => {
    const { client, sent } = setup();
    const query = { Search: 'a b&ø', Statuses: ['Draft', 'Verified'], Count: 0, Off: false, None: null, Unset: undefined };
    await request('GET', '/v3/users/{id}', { client, path: { id: 'a/b' }, query });
    expect(sent().url).toBe(
      'http://api.test/v3/users/a%2Fb?Search=a%20b%26%C3%B8&Statuses=Draft&Statuses=Verified&Count=0&Off=false'
    );
  });

  it('sends JSON, and no content type without a body', async () => {
    const withBody = setup();
    await request('PUT', '/x', { client: withBody.client, body: { name: 'å' } });
    expect(withBody.sent()).toMatchObject({ method: 'PUT', body: '{"name":"å"}', headers: { 'content-type': 'application/json' } });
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

describe('responses', () => {
  const send = (respond: () => Response) => request('GET', '/x', { client: setup(respond).client });

  it.each([
    ['JSON', () => new Response('{"id":1}', { headers: JSON_TYPE }), { id: 1 }],
    ['an empty JSON body', () => new Response('', { headers: JSON_TYPE }), {}],
    ['204', () => new Response(null, { status: 204 }), null],
    ['text', () => new Response('hei', { headers: { 'Content-Type': 'text/plain' } }), 'hei'],
  ])('parses %s', async (_, respond, data) => {
    expect(await send(respond)).toMatchObject({ data, error: undefined });
  });

  it('returns files as a blob', async () => {
    const { data } = await send(() => new Response('%PDF', { headers: { 'Content-Type': 'application/pdf' } }));
    expect(data).toBeInstanceOf(Blob);
  });

  it('does not guess at a body without a content type', async () => {
    const untyped = await send(() => new Response(new Uint8Array([104, 101, 105])));
    expect(await (untyped.data as Blob).text()).toBe('hei');
    expect((await send(() => new Response(new Uint8Array()))).data).toEqual({});
  });

  it('returns errors instead of throwing', async () => {
    const problem = await send(() => new Response('{"title":"Bad"}', { status: 400 }));
    expect(problem).toMatchObject({ data: undefined, error: { title: 'Bad' }, response: { status: 400 } });
    expect((await send(() => new Response('boom', { status: 500 }))).error).toBe('boom');
    expect((await send(() => new Response('', { status: 404 }))).error).toEqual({});
  });

  it('reports network failures without a response, through the error interceptor', async () => {
    const failure = new TypeError('fetch failed');
    const { client } = setup(() => {
      throw failure;
    });
    const seen = vi.fn((error: unknown) => error);
    client.interceptors.error.use(seen);
    expect(await request('GET', '/x', { client })).toEqual({ data: undefined, error: failure, response: undefined });
    expect(seen).toHaveBeenCalledOnce();
  });
});
