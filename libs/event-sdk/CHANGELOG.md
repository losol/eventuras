# @eventuras/event-sdk

## 4.0.0

### Major Changes

- 9e6ef27: Generate the SDK with our own script and a small HTTP client, without runtime dependencies. The functions, their arguments and results, and the schema types are unchanged. Removed: the `/client-next` entry point (import from the package root), the generated `*Response`, `*Responses`, `*Error` and `*Errors` types, client options such as `throwOnError`, `parseAs` and `sse`, and client methods such as `client.get`, `client.buildUrl` and interceptor `eject`.

### Patch Changes

- 840f74d: Run the API on .NET 11 and EF Core 11

## 3.13.1

### Patch Changes

- d8cb308: Drop the Asp.Versioning packages and restore missing parameter descriptions in the OpenAPI document
- Updated dependencies [d8cb308]
  - @eventuras/api@3.20.1

## 3.13.0

### Minor Changes

- f80d7cb: Add `GET /v3/search` (`getV3Search`): one search over event titles and collection names for everyone, the caller's own registrations when signed in, and the selected organization's events (including drafts), members, registrations and orders for its admins. Results come grouped by type with relative public and admin links.
- b518e5a: Report PowerOffice invoices with nothing outstanding as `Settled` when the customer ledger can't be read. Payment status now needs only PowerOffice's read access to outgoing invoices. The new organization setting `POWER_OFFICE_READ_CUSTOMER_LEDGER` (off by default) reads the ledger to tell paid, credited and written-off invoices apart; if PowerOffice denies it, the invoice is reported as `Settled`. `Settled` leaves `Invoice.Paid` as it is and records `invoice.payment.settled`. The event refresh (`EventInvoicePaymentStatusDto`) gets a `settled` count.
- ff72e7b: Admins can send an e-mail or SMS to one user with `userId` on `POST /v3/notifications/email` and `/sms`. The API looks up the user's address, checks that the user belongs to the selected organization, and records a business event on the user. `GET /v3/users/{id}/notifications` lists what was sent to the user in the organization, and `GET /v3/notifications/capabilities` tells whether e-mail and SMS are set up.

### Patch Changes

- Updated dependencies [daf8ac8]
- Updated dependencies [f80d7cb]
- Updated dependencies [a7615b1]
- Updated dependencies [a7615b1]
- Updated dependencies [b518e5a]
- Updated dependencies [ff72e7b]
  - @eventuras/api@3.20.0

## 3.12.0

### Minor Changes

- 1651875: Sort and search the admin order and registration lists. `GET /v3/orders` and `GET /v3/registrations` take `Descending` (default `true`, newest first) and `Search` (order or registration id, names, emails and event title, case-insensitive, max 100 characters). Orders now default to newest first (they used to come oldest first) and also accept `Statuses[]` next to `Status`. Registrations without a registration time now come last.
- 88ea826: Org admins can refresh the payment status of all of an event's invoices at once with `POST /v3/events/{id}/invoices/payment-status/refresh`. Each invoice sent to the accounting system is checked in turn; one that fails is reported with its error and does not stop the rest. The response counts the invoices per state, changed and failed, and lists each invoice's result.
- 76f4b99: Admins can refresh an invoice's payment status from the accounting system with `POST /v3/invoices/{id}/payment-status/refresh`, which reports NotSent, Unpaid, Paid, Credited, WrittenOff or Reversed (PowerOffice for now) and updates the invoice's paid flag to match, so a credited invoice no longer shows as paid.
- 0aff828: Admins can check what an event's invoices need in the accounting system before the first invoice, with `GET /v3/events/{id}/invoicing/setup`, and create what's missing with `POST` on the same path. The response gives the event's project and each product the invoice lines would use, each with its state. The POST creates the missing project (when the organization creates projects) and products, and saves the project code on the event. It is safe to repeat. If PowerOffice refuses access to projects, the project shows as unavailable and the products are still set up.
- 7900fd4: Orders now return the price, VAT and names stored on each line, the order's customer snapshot and totals, and the invoice the order is on.
- bf46632: Organizations can let Eventuras send PowerOffice invoices directly by email or EHF (`POWER_OFFICE_SEND_INVOICES`), and the invoice preview tells whether an invoice is sent directly or created as a draft.

### Patch Changes

- Updated dependencies [1651875]
- Updated dependencies [ffa4367]
- Updated dependencies [382ee37]
- Updated dependencies [88ea826]
- Updated dependencies [76f4b99]
- Updated dependencies [01e6380]
- Updated dependencies [0aff828]
- Updated dependencies [7900fd4]
- Updated dependencies [bf46632]
- Updated dependencies [5b85fd3]
- Updated dependencies [06a4950]
  - @eventuras/api@3.19.0

## 3.11.1

### Patch Changes

- Updated dependencies [fc8ff03]
- Updated dependencies [701cf60]
  - @eventuras/api@3.18.0

## 3.11.0

### Minor Changes

- 85ae9e0: New `GET /v3/events/{id}/payment-methods` lists the payment methods a registration for the event may use: the organization's active methods, with admin-only ones only for its admins.
- 8d6f9c4: Creating an invoice now returns `feedback`: a list of items with a code, a severity (`Info` or `Warning`) and a message. When PowerOffice refuses EHF because the organization number is not registered in ELMA, the invoice is sent as PDF by email instead of failing. The admin then sees a warning with code `customer.delivery.fallback`, and the order history records it.
- c378480: Admins can list and update the current organization's payment methods: active, admin-only and default. Only one method is the default, and it must be active.

### Patch Changes

- Updated dependencies [8d6f9c4]
- Updated dependencies [ea01dde]
- Updated dependencies [85ae9e0]
- Updated dependencies [8d6f9c4]
- Updated dependencies [c378480]
- Updated dependencies [8d6f9c4]
- Updated dependencies [7ede474]
  - @eventuras/api@3.17.0

## 3.10.0

### Minor Changes

- 9f405f6: Business events include `subjectName`, `subjectId` and `actorName`, looked up at read time. The admin activity timeline shows who the change was about (linked to its admin page) and who made it.
- 45966c0: The registration flow asks who pays the invoice: the participant, their own company or another organization. Organization payers give an organization number (checked for Norwegian numbers), the organization's name, a contact person and an invoice address; another organization must also give an invoice reference. The API stores the payer type and contact person, and copies changed payer details to orders that are not invoiced yet, so the invoice goes to the chosen payer with the chosen payment method. PowerOffice matches organization customers on the organization number only, and no longer falls back to the participant's email.

### Patch Changes

- Updated dependencies [9f405f6]
- Updated dependencies [45966c0]
  - @eventuras/api@3.16.0

## 3.9.2

### Patch Changes

- Updated dependencies [b0d5781]
  - @eventuras/api@3.15.2

## 3.9.1

### Patch Changes

- Updated dependencies [6cb7a18]
- Updated dependencies [f78c6dc]
- Updated dependencies [5b5b88f]
  - @eventuras/api@3.15.1

## 3.9.0

### Minor Changes

- 6bbfc26: Processing purposes get a `scope`: `Organization` (the default, and what every existing purpose becomes) or `Registration`, for purposes decided separately for each registration. `POST /v3/processing-purposes` accepts it and the DTO returns it. `GET /v3/userprofile/purposes` lists only organization-scoped purposes, and `PUT /v3/userprofile/purposes/{code}` answers 400 for a registration-scoped one.

### Patch Changes

- Updated dependencies [6bbfc26]
  - @eventuras/api@3.15.0

## 3.8.0

### Minor Changes

- eedea68: `POST /v3/processing-purposes` lets a system admin create a processing purpose in the current organization, such as `marketing.newsletter` as a reservation. It creates version 1 of a new code; a code the organization already uses, retired versions included, is a conflict, and a purpose covering special category data must be a consent. Organization admins keep read access through `GET /v3/processing-purposes`.
- b5fc153: Events can be read, updated, patched and deleted by UUID, next to the existing integer routes: `GET`, `PUT`, `PATCH` and `DELETE /v3/events/{uuid}`. They behave like the integer routes, except that an unknown UUID gives 404 on delete as well.
- aa8e7d9: `GET /v3/processing-purposes` lists the current organization's processing purposes: the current version of each, ordered by code, with retired purposes and superseded versions left out. Read-only, for SystemAdmin or an Admin member of the organization. The first controller on top of the processing purpose data model; recording decisions comes later.
- 70783cf: Users can see and set their own decisions on processing purposes, so an existing customer can reserve themselves against marketing (`marketing.newsletter`).
  
  - `GET /v3/userprofile/purposes` lists the current organization's current purposes with the signed-in user's organization-wide decision and what it amounts to: `mayProcess` is the value to enforce, `mustAsk` flags an unanswered or expired consent.
  - `PUT /v3/userprofile/purposes/{code}` records `Allowed` or `Denied` on the current version. Every change is logged as a `purpose.decision.changed` business event on the user; repeating the same answer is not. 404 when the organization has no current purpose with the code.

### Patch Changes

- Updated dependencies [eedea68]
- Updated dependencies [b5fc153]
- Updated dependencies [aa8e7d9]
- Updated dependencies [70783cf]
  - @eventuras/api@3.14.0

## 3.7.1

### Patch Changes

- Updated dependencies [1d9f4db]
- Updated dependencies [f31a2a4]
  - @eventuras/api@3.13.0

## 3.7.0

### Minor Changes

- 671dfdf: Organization settings now carry a sensitivity: `Public`, `Internal` or `Secret`. It says how freely a value may be handed out, and the API reads it when it builds a response — a `Secret` never leaves the server. Callers get `isSet` instead, so the UI can still say whether an integration is configured.
  
  That closes a real hole: `GET /v3/organizations/{id}/settings` returned every value in clear text to any admin of the organization, so the SMTP password, the SendGrid key, the Twilio auth token and both PowerOffice keys could be read straight off the wire. Those five are now `Secret`. `PUT` and `POST` stop echoing a secret back in their response as well. Everything else defaults to `Internal`, which is what the endpoint did before, so no other value changes hands.
  
  Secrets become write-only: you can set one and replace it, never read it back. Internal services are unaffected — they read values through `IOrganizationSettingsAccessorService`, not through this endpoint.
  
  Register a secret with `[OrgSettingSensitivity(OrganizationSettingSensitivity.Secret)]` on the property, or by passing the sensitivity to `RegisterSetting`.
  
  Settings also gained a `uuid`, so one can be referred to from outside — an audit trail, for instance — now that its value may be unreadable. To make that identity stable, clearing a setting no longer deletes its row: the value is set to null and the row, with its uuid, stays. Setting it again keeps the same uuid instead of minting a new one. A setting that has never been set still has no row, and so no uuid; `PUT` with a blank value for one of those stores nothing, as before.
  
  `POST` (batch) now returns the cleared settings alongside the written ones, rather than omitting them, so a caller sees their `isSet` and `uuid`.
  
  Two consequences of keeping the row worth knowing about: `ReadOrganizationSettingsAsync<T>` now skips blank values rather than converting them, which would throw for `int` and `bool` properties; and `PUT`/`POST` with a blank value return the setting rather than an empty value object.

### Patch Changes

- Updated dependencies [a1a30de]
- Updated dependencies [8b57fc7]
- Updated dependencies [671dfdf]
- Updated dependencies [2187162]
  - @eventuras/api@3.12.0

## 3.6.0

### Minor Changes

- ca7342d: The OpenAPI document is now written during the build instead of being fetched from a running API. Regenerating it takes a `dotnet build` — no server, no database, no Aspire stack — and CI fails when the committed document does not match the API, so the two can no longer drift apart.
  
  They had drifted. Every one of the 43 paths in the committed specification differed from what the code produced, because the last true regeneration ran on `Microsoft.AspNetCore.OpenApi` 10.0.9 and later updates only patched the file by hand. Regenerating it properly is most of this diff.
  
  Two real defects came out of that drift:
  
  `BusinessEventsQueryDto.HasSubject` was published as a query parameter on `GET /v3/business-events`. It is computed from the other parameters and has no setter, so nothing could ever be bound to it. It is a method now — a public get-only property on a `[FromQuery]` type is always published as a settable parameter, and `[BindNever]` does not prevent it.
  
  The specification pinned `https://localhost:5001/` as its server, which the generated SDK baked in as a default `baseUrl` — a developer's machine, published to every consumer. The document now carries no `servers` entry, so `createClient()` has no default. That matches what the SDK already documented and enforced: `clientConfig.ts` throws when no base URL is configured. A consumer that relied on the default now fails loudly instead of quietly calling localhost.
  
  The document's `info` block is set explicitly rather than inherited from the entry assembly, which otherwise names whichever tool generated it.
  
  Known gap, accepted for now: 10.0.11 no longer turns XML `<summary>` comments on `[FromQuery]` properties into parameter descriptions, so eight of them are missing from the document even though they are still in the source. 10.0.9 emitted them. `<param>` comments on actions are unaffected. Worth re-checking on the next package bump.
  
  `apps/api/docs/eventuras-v3.json` is now `eventuras_v3.json`, the name the generator writes.

### Patch Changes

- Updated dependencies [ca7342d]
  - @eventuras/api@3.11.0

## 3.5.0

### Minor Changes

- b6d0398: `POST /v3/registrations` accepts the participant's selected products in `products`. They are ordered together with the event's mandatory products, before the confirmation email is sent, so the receipt lists the whole order. Previously the only way to add selected products was a second request, which arrived after the email had already gone out with the mandatory products alone. Waiting-list registrations order nothing, exactly as before.

### Patch Changes

- Updated dependencies [c20c31d]
- Updated dependencies [b6d0398]
- Updated dependencies [fda83a4]
  - @eventuras/api@3.10.0

## 3.4.0

### Minor Changes

- ac930f2: `GET /v3/business-events` accepts `eventInfoUuid` as an alternative to `subjectType` + `subjectUuid`, returning everything recorded on one event — the event itself, its registrations and their orders — newest first. The event is resolved from the domain tables, so nothing new is stored on the audit records and history is covered. Exactly one selector is required.
- b6ee437: `EventDto` now carries the event's `uuid`, so clients can address an event by its stable identifier — needed to query business events for an event.

### Patch Changes

- Updated dependencies [ac930f2]
- Updated dependencies [b6ee437]
- Updated dependencies [f28f42e]
  - @eventuras/api@3.9.0

## 3.3.5

### Patch Changes

- Updated dependencies [548c10f]
  - @eventuras/api@3.8.1

## 3.3.4

### Patch Changes

- 4da06c8: Consume the shared foundation packages (`eslint-config`, `typescript-config`, `vite-config`, `logger`, `core`, `core-nextjs`, `app-config`) from npm — they are maintained in the origo repo now; the workspace copies are removed

## 3.3.3

### Patch Changes

- 44151f4: Regenerate the SDK with `@hey-api/openapi-ts@0.99.0` so generated request parameter handling stays aligned with upstream generator changes.
- Updated dependencies [f269ebe]
- Updated dependencies [bc521c0]
  - @eventuras/api@3.8.0

## 3.3.2

### Patch Changes

- Updated dependencies [21835ca]
  - @eventuras/api@3.7.1

## 3.3.1

### Patch Changes

- Updated dependencies [0acfd1f]
  - @eventuras/api@3.7.0

## 3.3.0

### Minor Changes

- b0f301b: Add `IncludeStatistics` query flag to `GET /v3/events` and an optional `statistics` field on `EventDto` (admin-only).

## 3.2.0

### Minor Changes

- a562894: Surface the product `salesAccount` field: regenerate the SDK types to include it, and add an optional "Sales account" input to the admin product create/edit form.

### Patch Changes

- Updated dependencies [b5f6b47]
- Updated dependencies [1fa6f8f]
- Updated dependencies [4ecf8ab]
- Updated dependencies [6aada3d]
  - @eventuras/api@3.6.0

## 3.1.3

### Patch Changes

- Updated dependencies [2e1763b]
- Updated dependencies [28681ae]
- Updated dependencies [76285a9]
- Updated dependencies [ac5b727]
- Updated dependencies [b22f241]
- Updated dependencies [865533b]
- Updated dependencies [c9bfd7b]
- Updated dependencies [3f129b5]
- Updated dependencies [27db7e3]
  - @eventuras/api@3.5.0

## 3.1.2

### Patch Changes

- Updated dependencies [2490a48]
- Updated dependencies [6dc0bf4]
  - @eventuras/api@3.4.1

## 3.1.1

### Patch Changes

- Updated dependencies [d27ed81]
  - @eventuras/api@3.4.0

## 3.1.0

### Minor Changes

- e5b6622: feat: `GET /v3/business-events` endpoint

  New admin-only endpoint and corresponding SDK client for listing
  business events (audit log) for a given subject within the current
  organization.
  - `getV3BusinessEvents(...)` — fetches paged `BusinessEventDto[]`.
  - Query: `?subjectType=order|registration|user&subjectUuid={guid}&page=1&count=50`.
  - Gated server-side by role **and** membership: org admins can only
    read their own organisation's events, system admins can read any.
    The new `IBusinessEventAccessControlService` is invoked from inside
    `BusinessEventService.ListEventsAsync`, so every future caller of
    the service inherits the same enforcement.
  - Org resolved from `Eventuras-Org-Id` / `?orgId` / hostname; a caller
    cannot silently read another tenant by flipping the header because
    the membership check fails.

- f9b1373: feat(web): show business-events Timeline on admin registration/order pages

  Admins browsing `/admin/registrations/{id}` or `/admin/orders/{id}`
  now see an "Activity" section at the bottom with a vertical timeline
  of the resource's BusinessEvents — status changes, cancellations,
  invoicing, etc. — fetched server-side via
  `GET /v3/business-events?subjectType=&subjectUuid=`. The new
  `<BusinessEventsTimeline>` server component maps each
  `BusinessEventDto` onto a `<Timeline.Item>` from
  `@eventuras/ratio-ui/core/Timeline`, with:
  - formatted `createdAt` timestamp
  - the event's human-readable `message` as the title
  - dot colour derived from the event type suffix (`.created` →
    success, `.cancelled`/`.refunded` → warning, `.invoiced` → info)
  - optional actor (short Uuid for now; name resolution is a follow-up)
  - metadata rendered as a collapsed JSON block when present

  Also exposes `Uuid` on `OrderDto` so the SDK has the subject key
  available without an extra lookup; `RegistrationDto.uuid` already
  existed. Access is enforced server-side by the endpoint's admin
  policy and org-membership check — the component itself does not
  re-validate.

### Patch Changes

- Updated dependencies [e5b6622]
- Updated dependencies [f9b1373]
  - @eventuras/api@3.3.0

## 3.0.4

### Patch Changes

- Updated dependencies [86449d7]
  - @eventuras/api@3.2.0

## 3.0.3

### Patch Changes

- 7c9fe79: chore: update dependencies
- Updated dependencies [cf4ffa4]
  - @eventuras/api@3.1.2

## 3.0.2

### Patch Changes

- Updated dependencies [bbcc5c6]
  - @eventuras/api@3.1.1

## 3.0.1

### Patch Changes

- Updated dependencies [e61d631]
  - @eventuras/api@3.1.0

## 3.0.0

### Major Changes

- d9b5b55: Regenerate SDK from v3 API OpenAPI specification.
  - `SuperAdmin` role removed from API — only `Admin` and `SystemAdmin` remain
  - Deprecated fields removed from response types: `Registration.log`, `Order.log`, `Order.externalInvoiceId`, `Order.paid`
  - `EventFormDto.manageRegistrations` and `EventFormDto.externalRegistrationsUrl` still present but ignored by API
  - `Certificate.certificateGuid` field preserved (renamed from `CertificateGuid` internally)
  - New `uuid` field added to most entity response types

### Patch Changes

- fb617bd: Resolve the OpenAPI spec via the `@eventuras/api/openapi` package export instead of a relative path. This restores the Docker build, which uses `turbo prune --docker` and was excluding `apps/api/docs/eventuras-v3.json` because it lived outside the SDK's dependency graph.
- Updated dependencies [558cab2]
- Updated dependencies [4dfcb2f]
  - @eventuras/api@3.0.0

## 2.31.0

### Minor Changes

- 8db0d59: Add Featured and IncludePastCollections filters to event collections API
  - Featured filter to query only featured collections
  - IncludePastCollections filter (default false) to hide collections where all events have passed
  - Computed dateStart/dateEnd on EventCollectionDto based on contained events

## 2.30.0

### Minor Changes

- 949d8b6: ### 🧱 Features
  - feat(api,web): implement correlation ID handling across API requests and responses (8055dac) [@eventuras/api]

### Patch Changes

- d752b18: ### 🐞 Bug Fixes
  - fix(web): sync turbo.json env vars with app.config.json (28c8deb) [@eventuras/web]

  ♻️ Refactoring
  - refactor(web): replace Auth0 with generic OIDC auth routes (574acae) [@eventuras/web]

- 2bdf1aa: ### 🧹 Maintenance
  - chore(api): update test project references (14f1ede) [@eventuras/api]
  - chore(api): update package references to latest versions (5d4b656) [@eventuras/api]
  - chore(api): remove unused featured disabled exception (0d9d2fd) [@eventuras/api]
  - chore(api): remove Feature Management package references (83940b0) [@eventuras/api]

## 2.29.0

### Minor Changes

- 10235ad: ### 🧱 Features
  - feat(web): implement PDF certificate proxy (7375ef3) [@eventuras/web]

  ### 🐞 Bug Fixes
  - fix(web): improve error handling in createEvent function (89e8953) [@eventuras/web]

- 867c9f3: ### 🧱 Features
  - feat(web): enhance EconomySection with status grouping (821fc39) [@eventuras/web]

### Patch Changes

- 21d0d6f: ### 🐞 Bug Fixes
  - fix(event-sdk): refine type definitions and improve body serialization (d9ce91a) [@eventuras/event-sdk]

## 2.28.0

### Patch Changes

- 1915b0c: ### @eventuras/web
  - Move all environment variables from `NEXT_PUBLIC_*` to server-side only; add `config.server.ts` with `appConfig` helper
  - Add Docker multi-stage build with Next.js standalone output
  - Convert public pages (frontpage, events listing, collections listing, event/collection detail) from ISR to `force-dynamic` — removes build-time `ORGANIZATION_ID` requirement
  - Add `getOrganizationId()` helper in `src/utils/organization.ts` to centralise org ID access
  - Use `appConfig.env` in `login`/`logout` route handlers instead of bare `process.env`
  - Fix Playwright e2e `registerForEvent` to handle already-registered users idempotently

  ### @eventuras/event-sdk
  - Bundle `eventuras-v3.json` OpenAPI spec directly in the package; remove `@eventuras/api` workspace devDependency
  - Add `openapi:update` script to sync the spec from `apps/api/docs/eventuras-v3.json`

## 2.27.5

### Patch Changes

- chore: update deps

## 2.27.1

- Sync release versions across packages api, web, event-sdk

## 0.6.1

### Patch Changes

- 7cbfcd4: - 🧹 chore(convertoapi,docsite,web,markdown,scribo,sdk): upgrade deps (b2de638) [@eventuras/event-sdk]

## 0.6.0

### Minor Changes

### 🧱 Features

- feat(web,event-sdk): await sdk-config (945510c) [@eventuras/event-sdk]

### 🧹 Maintenance

- chore(event-sdk): update with registration patch (0d3904e) [@eventuras/event-sdk]
- chore(event-sdk): rename client to client-next (9267bf7) [@eventuras/event-sdk]
- chore(event-sdk): minor comments formatting (8968091) [@eventuras/event-sdk]

### Patch Changes

### 🧹 Maintenance

- chore(convertoapi,docsite,web,markdown,scribo,sdk): upgrade deps (b2de638) [@eventuras/event-sdk]

## 0.5.0

### Minor Changes

- ## Initial history (pre-Changesets)
  - fix(event-sdk): fixes sdk build againg (3fc5e7a)
  - chore(event-sdk): upgrade event-sdk (880a891)
  - chore(event-sdk): upgrade version (f67025f)
  - chore(event-sdk): upgrade hey api client (d6824b9)
