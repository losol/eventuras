# @eventuras/event-sdk

TypeScript client for the Eventuras API. It has one typed function per endpoint and no runtime dependencies.

## Usage

```typescript
import { createClient, getV3Events, getV3EventsById } from '@eventuras/event-sdk';

const client = createClient({ baseUrl: 'https://api.example.com' });

client.interceptors.request.use(options => {
  options.headers.set('Authorization', `Bearer ${token}`);
});

const { data, error, response } = await getV3Events({ client, query: { Count: 10 } });
const event = await getV3EventsById({ client, path: { id: 7 } });
```

- Each call takes `path`, `query`, `body` and `headers`, plus any `fetch` option such as `cache` or `signal`.
- Errors are returned as `error`, not thrown. `response` is undefined when the API could not be reached.
- Without a `client`, calls use the shared `client` export. Configure it once with `client.setConfig({ baseUrl })`.
- There are interceptors for `request`, `response` and `error`.

## Development

The functions and types in `src/generated/` come from `apps/api/docs/eventuras_v3.json`. After an API change, run
this from the repository root and commit the result:

```bash
pnpm openapi:update
```

- `scripts/generate.mjs` turns the OpenAPI document into `src/generated/sdk.ts`. It supports the parts of OpenAPI that
  our API uses and stops with an error on anything else. Add support there when the API needs it.
- `src/client.ts` is the handwritten HTTP client.
- `pnpm test` also checks that the committed SDK matches the OpenAPI document.
