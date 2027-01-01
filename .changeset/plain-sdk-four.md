---
"@eventuras/event-sdk": major
---

Generate the SDK with our own script and a small HTTP client, without runtime dependencies. The functions, their arguments and results, and the schema types are unchanged. Removed: the `/client-next` entry point (import from the package root), the generated `*Response`, `*Responses`, `*Error` and `*Errors` types, client options such as `throwOnError`, `parseAs` and `sse`, and client methods such as `client.get`, `client.buildUrl` and interceptor `eject`.
