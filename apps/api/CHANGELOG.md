# @eventuras/api

## 3.21.0

### Minor Changes

- 840f74d: Run the API on .NET 11 and EF Core 11

### Patch Changes

- 82d69c2: Upgrade the template engine to Fluid 3
- f0afc66: Upgrade the SMTP library to MailKit 5

## 3.20.1

### Patch Changes

- d8cb308: Drop the Asp.Versioning packages and restore missing parameter descriptions in the OpenAPI document

## 3.20.0

### Minor Changes

- f80d7cb: Add `GET /v3/search` (`getV3Search`): one search over event titles and collection names for everyone, the caller's own registrations when signed in, and the selected organization's events (including drafts), members, registrations and orders for its admins. Results come grouped by type with relative public and admin links.
- b518e5a: Report PowerOffice invoices with nothing outstanding as `Settled` when the customer ledger can't be read. Payment status now needs only PowerOffice's read access to outgoing invoices. The new organization setting `POWER_OFFICE_READ_CUSTOMER_LEDGER` (off by default) reads the ledger to tell paid, credited and written-off invoices apart; if PowerOffice denies it, the invoice is reported as `Settled`. `Settled` leaves `Invoice.Paid` as it is and records `invoice.payment.settled`. The event refresh (`EventInvoicePaymentStatusDto`) gets a `settled` count.
- ff72e7b: Admins can send an e-mail or SMS to one user with `userId` on `POST /v3/notifications/email` and `/sms`. The API looks up the user's address, checks that the user belongs to the selected organization, and records a business event on the user. `GET /v3/users/{id}/notifications` lists what was sent to the user in the organization, and `GET /v3/notifications/capabilities` tells whether e-mail and SMS are set up.

### Patch Changes

- daf8ac8: Upgrade .NET packages to 10.0.16 and patch vulnerable dependencies
- a7615b1: Check access to the requested notification in `GET /v3/notifications/{id}`, `GET /v3/notifications/{id}/recipients` and when sending. Before, an admin who could see any notification in the selected organization could read other organizations' notifications by id, and a user who had received one notification could read any other.
- a7615b1: Keep SMS text, e-mail subjects, phone numbers and e-mail addresses out of notification logs. The send endpoints, the Twilio sender and the mock senders now log recipient counts, organization ids and message ids only, and a failed SMS no longer puts the phone number in the error stored on the recipient.

## 3.19.0

### Minor Changes

- 1651875: Sort and search the admin order and registration lists. `GET /v3/orders` and `GET /v3/registrations` take `Descending` (default `true`, newest first) and `Search` (order or registration id, names, emails and event title, case-insensitive, max 100 characters). Orders now default to newest first (they used to come oldest first) and also accept `Statuses[]` next to `Status`. Registrations without a registration time now come last.
- ffa4367: The API image now ships the migration runner (`/app/migrations`), and the Helm chart can run it as an Argo CD PreSync Job (`migrations.enabled`, off by default). `apply` brings the schema up to date before the API rolls; `check` (`--check`) changes nothing and fails the deploy while migrations are pending, for databases migrated by hand.
- 88ea826: Org admins can refresh the payment status of all of an event's invoices at once with `POST /v3/events/{id}/invoices/payment-status/refresh`. Each invoice sent to the accounting system is checked in turn; one that fails is reported with its error and does not stop the rest. The response counts the invoices per state, changed and failed, and lists each invoice's result.
- 76f4b99: Admins can refresh an invoice's payment status from the accounting system with `POST /v3/invoices/{id}/payment-status/refresh`, which reports NotSent, Unpaid, Paid, Credited, WrittenOff or Reversed (PowerOffice for now) and updates the invoice's paid flag to match, so a credited invoice no longer shows as paid.
- 0aff828: Admins can check what an event's invoices need in the accounting system before the first invoice, with `GET /v3/events/{id}/invoicing/setup`, and create what's missing with `POST` on the same path. The response gives the event's project and each product the invoice lines would use, each with its state. The POST creates the missing project (when the organization creates projects) and products, and saves the project code on the event. It is safe to repeat. If PowerOffice refuses access to projects, the project shows as unavailable and the products are still set up.
- 7900fd4: Orders now return the price, VAT and names stored on each line, the order's customer snapshot and totals, and the invoice the order is on.
- bf46632: Organizations can let Eventuras send PowerOffice invoices directly by email or EHF (`POWER_OFFICE_SEND_INVOICES`), and the invoice preview tells whether an invoice is sent directly or created as a draft.

### Patch Changes

- 382ee37: Keep PowerOffice's own error text out of the audit log when an invoice can't be sent. The log entry now gives a known reason and a correlation id for finding the details in the system logs.
- 01e6380: Invoicing an order that can't be invoiced now returns 400 with the reason in `detail`, naming the order ("Order 65 has no order lines.", "... has no registration/event/user.", different payment methods, no orders), instead of a 500. Other `InvalidOperationServiceException` errors also carry their message in `detail` (no longer under `errors[""]`). Unhandled 500s include `correlationId` (as well as `traceId`) in the Problem Details body, and `GET /v3/invoices/{id}` for an unknown invoice returns 404 instead of 500.
- 5b85fd3: Reactivating a cancelled registration while the user has another active one on the same event now returns 409 and names the active registration, instead of failing with a server error.
- 06a4950: A user can no longer end up with two active registrations for the same event when two sign-up requests arrive at once; the second now gets 409 Conflict instead of creating a duplicate. The database enforces this with a unique index on active (non-cancelled) registrations. Before adding it, the migration cancels old duplicate registrations that are Draft or Verified and have no live order, keeping one per user and event. If duplicates remain that need a decision (for example two registrations that both have orders), the migration stops and lists the event and registration ids to fix by hand.

## 3.18.0

### Minor Changes

- 701cf60: With the new `POWER_OFFICE_CREATE_PROJECTS` organization setting on, invoicing an event without a project code finds or creates its PowerOffice project (`EV-{event id}`, prefix set by `POWER_OFFICE_PROJECT_CODE_PREFIX`), tags the sales order with it and saves the code on the event.

### Patch Changes

- fc8ff03: Invoicing no longer fails with "Customer name is required" when the payer's name is blank. A blank name or email on the order or the registration, such as the empty name a new order starts with or a payer field left empty in the form, now falls back to the participant, as a missing one already did.

## 3.17.0

### Minor Changes

- 8d6f9c4: When an invoice is made, the payer's customer in PowerOffice is compared with the payer in Eventuras. Empty fields are filled in; a field that differs is only overwritten when the person invoicing chooses it, for persons and organizations alike. The order's activity log shows what was created, updated or left as it was, by field name.
- ea01dde: When invoicing changes a customer in PowerOffice, a note on the sales order says who changed it from Eventuras and which fields, with the old and new value. PowerOffice has no notes on customers, so the sales order is where the change is recorded.
- 85ae9e0: New `GET /v3/events/{id}/payment-methods` lists the payment methods a registration for the event may use: the organization's active methods, with admin-only ones only for its admins.
- 8d6f9c4: Creating an invoice now returns `feedback`: a list of items with a code, a severity (`Info` or `Warning`) and a message. When PowerOffice refuses EHF because the organization number is not registered in ELMA, the invoice is sent as PDF by email instead of failing. The admin then sees a warning with code `customer.delivery.fallback`, and the order history records it.
- c378480: Admins can list and update the current organization's payment methods: active, admin-only and default. Only one method is the default, and it must be active.
- 8d6f9c4: The PowerOffice integration now uses the PowerOffice Go v2 API instead of the v1 SDK. Each organization that invoices through PowerOffice needs the new secret setting `POWER_OFFICE_SUBSCRIPTION_KEY` (the product subscription key from PowerOffice's developer portal), and its application key must have v2 access. The new, required organization setting `POWER_OFFICE_ENVIRONMENT` (`Production` or `Demo`) names the environment its keys belong to; `PowerOffice__Mode` and `PowerOffice__TokenStoreName` are no longer read. Invoice drafts are now sales orders in PowerOffice, and the invoice id is the sales order's id.
- 7ede474: New registrations get the default payment method of the event's organization, and a payment method chosen on a registration or order must be one the organization has active; admin-only methods can only be chosen by its admins.

## 3.16.0

### Minor Changes

- 9f405f6: Business events include `subjectName`, `subjectId` and `actorName`, looked up at read time. The admin activity timeline shows who the change was about (linked to its admin page) and who made it.
- 45966c0: The registration flow asks who pays the invoice: the participant, their own company or another organization. Organization payers give an organization number (checked for Norwegian numbers), the organization's name, a contact person and an invoice address; another organization must also give an invoice reference. The API stores the payer type and contact person, and copies changed payer details to orders that are not invoiced yet, so the invoice goes to the chosen payer with the chosen payment method. PowerOffice matches organization customers on the organization number only, and no longer falls back to the participant's email.

## 3.15.2

### Patch Changes

- b0d5781: Bump Aspire hosting packages to 13.6.2, which pulls in MessagePack 2.5.307 and fixes GHSA-qhrr-8q5h-9q3h in the local AppHost.

## 3.15.1

### Patch Changes

- 6cb7a18: Cap concurrent unauthenticated requests on public endpoints (default 10 per replica or half the DB pool, queue 20, then `429`). Configurable via `RateLimiting__Anonymous__PermitLimit` / `__QueueLimit`.
- f78c6dc: Bump MailKit and MimeKit to 4.18.2, which pulls in a patched System.Security.Cryptography.Pkcs (10.0.13) and fixes GHSA-846f-f764-76mx and GHSA-2fmv-rv2c-59x7.
- 5b5b88f: Cap the Npgsql connection pool per replica (default 20, configurable via `Database__MaxPoolSize` / Helm `database.maxPoolSize`; the lowest explicit value wins).

## 3.15.0

### Minor Changes

- 6bbfc26: Processing purposes get a `scope`: `Organization` (the default, and what every existing purpose becomes) or `Registration`, for purposes decided separately for each registration. `POST /v3/processing-purposes` accepts it and the DTO returns it. `GET /v3/userprofile/purposes` lists only organization-scoped purposes, and `PUT /v3/userprofile/purposes/{code}` answers 400 for a registration-scoped one.

## 3.14.0

### Minor Changes

- eedea68: `POST /v3/processing-purposes` lets a system admin create a processing purpose in the current organization, such as `marketing.newsletter` as a reservation. It creates version 1 of a new code; a code the organization already uses, retired versions included, is a conflict, and a purpose covering special category data must be a consent. Organization admins keep read access through `GET /v3/processing-purposes`.
- b5fc153: Events can be read, updated, patched and deleted by UUID, next to the existing integer routes: `GET`, `PUT`, `PATCH` and `DELETE /v3/events/{uuid}`. They behave like the integer routes, except that an unknown UUID gives 404 on delete as well.
- aa8e7d9: `GET /v3/processing-purposes` lists the current organization's processing purposes: the current version of each, ordered by code, with retired purposes and superseded versions left out. Read-only, for SystemAdmin or an Admin member of the organization. The first controller on top of the processing purpose data model; recording decisions comes later.
- 70783cf: Users can see and set their own decisions on processing purposes, so an existing customer can reserve themselves against marketing (`marketing.newsletter`).
  
  - `GET /v3/userprofile/purposes` lists the current organization's current purposes with the signed-in user's organization-wide decision and what it amounts to: `mayProcess` is the value to enforce, `mustAsk` flags an unanswered or expired consent.
  - `PUT /v3/userprofile/purposes/{code}` records `Allowed` or `Denied` on the current version. Every change is logged as a `purpose.decision.changed` business event on the user; repeating the same answer is not. 404 when the organization has no current purpose with the code.

## 3.13.0

### Minor Changes

- 1d9f4db: `PurposeEvaluation` in the new `Eventuras.Services.Privacy` namespace turns a processing purpose and a user's decision into a `PurposeOutcome`: a `PurposeStatus` saying what the user answered — `Unanswered`, `Allowed`, `Denied`, `Expired`, `Retired` or `Undefined` — and `MayProcess`, which is what enforcement reads. The two are separate because they answer different questions: an unanswered reservation may be processed, an unanswered consent may not, and the same status therefore means opposite things depending on the purpose kind. `MustAsk` follows from both, and says only that there is no valid answer on record; a refusal is an answer and does not set it.
  
  The rules live in one pure class, without dependencies, rather than being re-derived wherever a decision is read. A registration-scoped decision takes precedence over an organization-wide one — it is a narrower answer to the same question. A consent given before a version marked `RequiresReconsent` expires and is asked for again; a reservation is not affected, since rewriting the purpose text must not revive processing a user has already reserved against.
  
  Evaluation takes every version of a purpose rather than just the current one, because whether a consent survives depends on versions between the one it was given on and today. The current version is the single unretired one. A purpose whose every version is retired is out of use, and one an organization never defined at all is `Undefined` rather than retired — both are denied without being reported as a decision the user made, but they are not the same thing. The versions must run without gaps and put the unretired one last, because a version missing from the middle may be the material change that expires a consent and its absence would read as a consent that still counts. Versions spanning more than one organization or code are rejected, since no answer over a mixed collection means anything, and so are versions that disagree on kind: a purpose moving between consent and reservation is a new purpose rather than a new version, because its earlier decisions were given under the old kind and reading them under the new one would put people who were never asked on the permitted side.
  
  Nothing calls this yet — endpoints and enforcement follow.
- f31a2a4: `ProcessingPurpose.PurposeKind` now reads `Consent` and `Reservation` instead of `OptIn` and `OptOut`. Opt-in and opt-out describe a checkbox; consent and reservation describe what the purpose is, and they were already the words the comments and the check constraints used to explain themselves.
  
  No migration. The members keep their stored values, 1 and 2, so nothing in the database changes and `dotnet ef migrations has-pending-model-changes` reports none. Renaming a public member is source-breaking for anything compiling against `Eventuras.Domain`, but the enum shipped in 3.12.0 five days ago with nothing referring to it, so this is released as a minor rather than held for a major.
  
  The check constraint keeps the name `CK_ProcessingPurposes_SpecialCategoryIsOptIn`. It is a database object, not a symbol, and renaming it would need the migration this change otherwise avoids.

## 3.12.0

### Minor Changes

- 671dfdf: Organization settings now carry a sensitivity: `Public`, `Internal` or `Secret`. It says how freely a value may be handed out, and the API reads it when it builds a response — a `Secret` never leaves the server. Callers get `isSet` instead, so the UI can still say whether an integration is configured.
  
  That closes a real hole: `GET /v3/organizations/{id}/settings` returned every value in clear text to any admin of the organization, so the SMTP password, the SendGrid key, the Twilio auth token and both PowerOffice keys could be read straight off the wire. Those five are now `Secret`. `PUT` and `POST` stop echoing a secret back in their response as well. Everything else defaults to `Internal`, which is what the endpoint did before, so no other value changes hands.
  
  Secrets become write-only: you can set one and replace it, never read it back. Internal services are unaffected — they read values through `IOrganizationSettingsAccessorService`, not through this endpoint.
  
  Register a secret with `[OrgSettingSensitivity(OrganizationSettingSensitivity.Secret)]` on the property, or by passing the sensitivity to `RegisterSetting`.
  
  Settings also gained a `uuid`, so one can be referred to from outside — an audit trail, for instance — now that its value may be unreadable. To make that identity stable, clearing a setting no longer deletes its row: the value is set to null and the row, with its uuid, stays. Setting it again keeps the same uuid instead of minting a new one. A setting that has never been set still has no row, and so no uuid; `PUT` with a blank value for one of those stores nothing, as before.
  
  `POST` (batch) now returns the cleared settings alongside the written ones, rather than omitting them, so a caller sees their `isSet` and `uuid`.
  
  Two consequences of keeping the row worth knowing about: `ReadOrganizationSettingsAsync<T>` now skips blank values rather than converting them, which would throw for `int` and `bool` properties; and `PUT`/`POST` with a blank value return the setting rather than an empty value object.
- 2187162: Data model for processing purposes and user decisions: `ProcessingPurpose` (immutable, versioned purposes with opt-in/opt-out kind, one current version per purpose) and `PurposeDecision` (the user's current Allowed/Denied decision per purpose, tied to the exact purpose version by a composite foreign key), plus well-known codes in `PurposeCodes`. A decision can be scoped to a single registration, for purposes where one answer per organization is too coarse. `HasSpecialCategoryData` marks purposes covering GDPR article 9 data, which a check constraint keeps opt-in. Database migration required.
  
  Scoping a decision to a registration makes `Registrations.Uuid` the target of a foreign key, and so an alternate key. Its existing unique index is dropped in the same migration rather than kept beside the constraint — two unique indexes on one column cost every write twice and enforce nothing extra. This is the same change `Organizations.Uuid` went through when business events started pointing at it.
  
  `Kind` and `Decision` are also constrained to their defined values. Both enums start at 1 so that an unset field — the default, 0 — is detectable, but a plain integer column stored it without complaint, leaving a purpose that is neither opt-in nor opt-out and a decision that is neither allowed nor denied. Check constraints now make the database refuse it, alongside the one that already keeps special-category purposes opt-in.

### Patch Changes

- a1a30de: The development realm gained a second account, `orgadmin@example.com`, holding `Admin` and deliberately not `SystemAdmin`.
  
  Until now the realm seeded one user with both roles, and `E2E_ADMIN_EMAIL` and `E2E_SYSTEMADMIN_EMAIL` both pointed at it — the suite's "admin" and "systemadmin" personas were the same account. That is enough to show a system admin may do something, but never that an organization's own admin may not, so anything gated on that distinction could not be tested, and a test asserting a refusal would have passed for the wrong reason.
  
  The bootstrap step that grants org membership now covers both personas, so the new one is a real organization admin whose refusals say something about org-level rights rather than about not being a member. Three tests pin the persona itself: it is an org admin, it is refused a SystemAdmin-only endpoint, and it is a different account from the systemadmin persona.
  
  `personas.ts` documented the personas as members of `eventuras-admins` and `eventuras-systemadmins` groups. The realm has no groups; the comment is corrected.
  
  Recreate the Keycloak container to pick the new user up — `start-dev --import-realm` imports only when the realm is not already there.
- 8b57fc7: Finishes renaming the OpenAPI document to `eventuras_v3.json`. Three references were missed, because the search that found the others filtered on file extensions and `Dockerfile` has none.
  
  `tests/e2e/Dockerfile` copied the old path, which broke the end-to-end image build for anything touching `tests/e2e`. `apps/api/docs/.gitignore` un-ignored the old name, so the committed document was only tracked because it was already added.
  
  The third was `OpenApiSpec_DiffCheck`, a test that compared the committed document against the generated one. It looked for the old filename, found nothing and returned early — but it could never have failed anyway: on a difference it wrote a warning to the console and asserted nothing. It is removed rather than repaired, since CI now verifies the committed document for real by rebuilding it and failing on a dirty working tree.

## 3.11.0

### Minor Changes

- ca7342d: The OpenAPI document is now written during the build instead of being fetched from a running API. Regenerating it takes a `dotnet build` — no server, no database, no Aspire stack — and CI fails when the committed document does not match the API, so the two can no longer drift apart.
  
  They had drifted. Every one of the 43 paths in the committed specification differed from what the code produced, because the last true regeneration ran on `Microsoft.AspNetCore.OpenApi` 10.0.9 and later updates only patched the file by hand. Regenerating it properly is most of this diff.
  
  Two real defects came out of that drift:
  
  `BusinessEventsQueryDto.HasSubject` was published as a query parameter on `GET /v3/business-events`. It is computed from the other parameters and has no setter, so nothing could ever be bound to it. It is a method now — a public get-only property on a `[FromQuery]` type is always published as a settable parameter, and `[BindNever]` does not prevent it.
  
  The specification pinned `https://localhost:5001/` as its server, which the generated SDK baked in as a default `baseUrl` — a developer's machine, published to every consumer. The document now carries no `servers` entry, so `createClient()` has no default. That matches what the SDK already documented and enforced: `clientConfig.ts` throws when no base URL is configured. A consumer that relied on the default now fails loudly instead of quietly calling localhost.
  
  The document's `info` block is set explicitly rather than inherited from the entry assembly, which otherwise names whichever tool generated it.
  
  Known gap, accepted for now: 10.0.11 no longer turns XML `<summary>` comments on `[FromQuery]` properties into parameter descriptions, so eight of them are missing from the document even though they are still in the source. 10.0.9 emitted them. `<param>` comments on actions are unaffected. Worth re-checking on the next package bump.
  
  `apps/api/docs/eventuras-v3.json` is now `eventuras_v3.json`, the name the generator writes.

## 3.10.0

### Minor Changes

- b6d0398: `POST /v3/registrations` accepts the participant's selected products in `products`. They are ordered together with the event's mandatory products, before the confirmation email is sent, so the receipt lists the whole order. Previously the only way to add selected products was a second request, which arrived after the email had already gone out with the mandatory products alone. Waiting-list registrations order nothing, exactly as before.

### Patch Changes

- c20c31d: `GET /v3/events` without a date filter now keeps events that are still running, and keeps every event for one day after it ends. It previously required the start date to be today or later, so a multi-day course dropped out of the public listing the day after it started. The default now includes any event that starts or ends on or after yesterday; an event without an end date still ends on its start date.
- fda83a4: A registration is no longer lost when its confirmation email cannot be sent. The send failure used to escape and fail the whole request with a 500, so the participant was told the registration failed while it sat saved in the database. The failure is now recorded on the registration's audit trail as `registration.notification.failed`, alongside the error, so the message can be found and sent again.

## 3.9.0

### Minor Changes

- ac930f2: `GET /v3/business-events` accepts `eventInfoUuid` as an alternative to `subjectType` + `subjectUuid`, returning everything recorded on one event — the event itself, its registrations and their orders — newest first. The event is resolved from the domain tables, so nothing new is stored on the audit records and history is covered. Exactly one selector is required.
- b6ee437: `EventDto` now carries the event's `uuid`, so clients can address an event by its stable identifier — needed to query business events for an event.

### Patch Changes

- f28f42e: Upgrade dotnet packages

## 3.8.1

### Patch Changes

- 548c10f: Excel participant lists no longer include cancelled registrations. The registrations endpoint accepts a `Statuses` query parameter (exposing the service layer's existing status filter), and the admin Excel export requests every status except `Cancelled`.

## 3.8.0

### Minor Changes

- bc521c0: Status-driven registration emails. A registration now gets an email based on its status: a receipt (a copy of the registration and its orders) when confirmed, and a "you're on the waiting list" email when placed on the waiting list. This replaces the single per-event "welcome letter". The `sendWelcomeLetter` field on `POST /v3/registrations` is deprecated and ignored (to be removed in the next API version).

### Patch Changes

- f269ebe: Ship pending dependency updates.

## 3.7.1

### Patch Changes

- 21835ca: Fix `GET /v3/userprofile` returning HTTP 500 (`duplicate key value violates unique constraint "AspNetUsers_NormalizedUserName_key"`) for users whose stored email had drifted from their username. The get-or-create now resolves users by normalized email **or** username, realigns a drifted email when safe, and recovers from concurrent first-time request races instead of failing.

## 3.7.0

### Minor Changes

- 0acfd1f: Add `IncludeStatistics` query flag to `GET /v3/events` and an optional `statistics` field on `EventDto` (admin-only).

## 3.6.0

### Minor Changes

- 1fa6f8f: Add a pending-migrations health check. Reports Degraded (never Unhealthy) when EF Core migrations exist that haven't been applied, surfaced via the admin-only `GET /health/diagnostics` endpoint. Tagged "diagnostics" and excluded from the probe `/health`, so it can never flip the Kubernetes liveness/readiness probes.
- 4ecf8ab: Send a product's own sales account to PowerOffice when the product is first created there. The per-product `salesAccount` now flows through the invoice line; when a product has none, the integration keeps falling back to the organization default (`POWER_OFFICE_DEFAULT_SALES_ACCOUNT`). Existing PowerOffice products are still never modified.
- 6aada3d: Add an optional `salesAccount` field to products. When set, it overrides the organization-wide default sales account used when the product is created in the external accounting system; when null, the default still applies.

### Patch Changes

- b5f6b47: Harden auth claim mapping: `GetRoles()` now reads roles per identity using each identity's `RoleClaimType` (so it respects `Auth:RoleClaimType` instead of a hardcoded claim type), add `RequireScopeHandler` tests covering the issuer-coupled scope claim, and document the claim → usage mapping and Keycloak requirements in `docs/auth-claims.md`.

## 3.5.0

### Minor Changes

- ac5b727: Switch course certificate rendering from the Razor `CertificateRenderer` (with `Templates/Certificates/CourseCertificate.cshtml`) to `LiquidCertificateRenderer`. `ICertificateRenderer` gains a required `locale` parameter on both `RenderToHtmlAsStringAsync` and `RenderToPdfAsStreamAsync` (breaking). Existing call sites hardcode `"nb"` with a TODO until real locale plumbing (Accept-Language / user preference / org default) lands in a follow-up.

### Patch Changes

- 2e1763b: Render the certificate-delivery email through DocComposer/`IEmailComposer` instead of the hardcoded Norwegian `Subject = "Kursbevis for {Title}"` and `TextBody = "Her er kursbeviset! Gratulere!"` strings in `CertificateBackgroundWorker`. Adds `certificate-delivery.{nb,en}.liquid` embedded templates, a `CertificateDeliveryEmailModel` record, and a small `CertificateDeliveryEmailRenderer` that wraps `FluidEmailComposer` and pulls subject from `<title>` plus a derived plain-text alternative. The outgoing email now also includes an HTML body (it was text-only before).
- 28681ae: Add embedded Liquid templates for course certificates (`course-certificate.no.liquid`, `course-certificate.en.liquid`) and wire `Eventuras.Libs.DocComposer` into `Eventuras.Services`. Foundation for the upcoming DocComposer-based certificate renderer; no production code uses it yet.
- 76285a9: Add `LiquidCertificateRenderer` (standalone, not yet registered) along with `CourseCertificateModel` and `CourseCertificateModelMapper`. Renderer composes the embedded Liquid templates from PR #1502 with `CertificateViewModel` data and produces HTML + PDF via `IPdfRenderService`. Wiring into `ICertificateRenderer` follows in the next PR.
- b22f241: Add a `Certificates:DefaultLocale` setting (defaults to `nb-NO`) bound to `CertificateOptions` so the certificate renderer's default locale can be configured from `appsettings.json` without code changes. The two certificate controllers and the background worker now read it via `IOptions<CertificateOptions>` instead of a hardcoded value.
- 865533b: Rename the Norwegian course certificate template from `course-certificate.no.liquid` to `course-certificate.nb.liquid` to use the precise Bokmål BCP 47 tag instead of the `no` macrolanguage. `LiquidCertificateRenderer` now normalises `no`/`nb`/`nn` (and their regional variants) to `nb`, leaving room for a dedicated Nynorsk template later without further code changes.
- c9bfd7b: Move the certificate stack from `Eventuras.Services` into a dedicated `Eventuras.Services.Certificates` project (with its own `Eventuras.Services.Certificates.Tests` test project), matching the pattern already used for `Eventuras.Services.Converto`, `Eventuras.Services.PowerOffice`, and other satellite integrations. The 21 cert source files, the `CertificateBackgroundWorker`, the embedded Liquid templates, and the 3 cert tests all moved; `Eventuras.Services` no longer references `Eventuras.Libs.DocComposer` or `Microsoft.Extensions.FileProviders.Embedded`. `AddCertificateServices()` is now called from `Eventuras.WebApi`'s service-collection extension instead of from `AddCoreServices()` so `Services` itself stops depending on cert-specific infrastructure. Pure mechanical refactor — no behavior change.
- 3f129b5: Make the course certificate PDF fill the A4 page with readable text. Three changes:
  - `LiquidCertificateRenderer` now renders at `Scale = 1.0` (was `0.8f`), so content is no longer shrunk to ~80% of the paper with a gray band below it.
  - Both Liquid templates drop the `@media print` block and apply its rules as defaults — Converto's headless-Chrome render does not always trigger print media, which left the screen-only gray background and the small `font-size: 10px` showing through.
  - Base font is `14px` (was `16px`) so body text reads cleanly at the new scale on A4 without crowding the page.

- 27db7e3: Add `Eventuras.Libs.DocComposer` for rendering localized Liquid templates with Fluid. Provides a core `IDocumentComposer` for HTML output (intended for emails, certificates, invoices) and a thin `IEmailComposer` wrapper that derives subject and plain-text body.

## 3.4.1

### Patch Changes

- 2490a48: Block self-service registration when an event has reached `MaxParticipants`, and flip the event to `RegistrationsClosed` (not `WaitingList`) when the filling registration is created. Admins keep the manual-overbook path via `EnforceCapacity = false`.
- 6dc0bf4: Emit `event.status.changed` business events whenever an event's status changes — both for operator-initiated changes via `EventManagementService.UpdateEventAsync` and for the auto-close triggered by `CreateRegistrationAsync` reaching `MaxParticipants`. Each event records the acting user and the from→to transition.

## 3.4.0

### Minor Changes

- d27ed81: feat(api): populate actorUserUuid on business events

  `RegistrationManagementService`, `OrderManagementService`, and
  `InvoicingService` now take `IHttpContextAccessor` and pull
  `User.GetUserId()` off the current request to populate
  `actorUserUuid` on every emitted BusinessEvent
  (`registration.status.changed`, `registration.type.changed`,
  `order.status.changed`). Actor is `null` for unauthenticated or
  background paths — no change in behavior for those.

## 3.3.0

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

## 3.2.0

### Minor Changes

- 86449d7: feat: BusinessEvent → Organization link (audit/tenant tracking)

  The `BusinessEvent` append-only log is now tenant-aware:
  - New `OrganizationUuid` column on `BusinessEvents`, with a FK to
    `Organizations.Uuid` (`OnDelete: Restrict` — archive orgs rather
    than delete through the audit trail). `Organization.Uuid` promoted
    to alternate key to serve as the FK target, with the previous
    `IX_Organizations_Uuid` unique index dropped to avoid a duplicate
    uniqueness structure.
  - `IBusinessEventService.ListEventsAsync(orgUuid, subject, paging)`
    returns paged events for a given `(organization, subject)`, newest
    first, with `Uuid` as a stable tie-breaker for deterministic
    pagination under equal timestamps.
  - `IBusinessEventService.AddEvent(...)` now accepts an optional
    `organizationUuid`. All existing call sites
    (`RegistrationsController.PatchRegistration`/`CancelRegistration`,
    `OrdersController.PatchOrder`,
    `OrderManagementService.CancelOrderAsync`,
    `InvoicingService.CreateInvoiceAsync`) resolve the tenant from the
    resource's registration → event → organization via the new
    `IRegistrationRetrievalService.GetOrganizationUuidAsync`, so audit
    data reflects the resource's actual owner rather than the
    `Eventuras-Org-Id` request header. `PatchRegistration` only
    resolves the tenant when `Status` or `Type` actually changed,
    avoiding an unnecessary 400 for no-op patches without the header.

  The `web` bump tracks that the admin UI can now consume the new
  audit data once the frontend wiring lands.

## 3.1.2

### Patch Changes

- cf4ffa4: fix(poweroffice): null out empty strings before calling Go SDK v3

  PowerOffice Go v3 rejects empty strings in optional fields with a
  validation error. Normalize `""` to `null` for VAT number, email and
  address fields when creating a customer.

## 3.1.1

### Patch Changes

- bbcc5c6: Clean up API logging: remove duplicate log output by clearing default providers, and branch /health out of request-logging so liveness probes don't spam the logs.

## 3.1.0

### Minor Changes

- e61d631: Add .NET Aspire for local development orchestration and observability. Run `dotnet run --project src/Eventuras.AppHost` to start PostgreSQL and the API with an Aspire Dashboard for real-time logs, traces, and metrics. OpenTelemetry exports to Grafana (Prometheus/Loki/Tempo) when `OTEL_EXPORTER_OTLP_ENDPOINT` is set.

## 3.0.0

### Major Changes

- 4dfcb2f: ### v3.0 — New identity, UUID all the things, and domain cleanup

  This is a **breaking database migration**. See `docs/upgrade-to-v3.md` for the full upgrade guide.

  #### Identity removal
  - Remove ASP.NET Identity dependency — `ApplicationUser` is now a plain POCO
  - User IDs converted from `text` to `uuid` in the database and API responses
  - `AspNetUsers` table renamed to `Users`
  - Six unused Identity tables dropped
  - Seven unused columns dropped from Users table
  - Global roles (`Admin`, `SystemAdmin`) sourced exclusively from IdP JWT claims
  - Claims pipeline simplified — `DbUserClaimTransformation` enriches JWT with DB user ID and org roles
  - Caching removed from claims transformation

  #### SuperAdmin role removed
  - `SuperAdmin` role removed entirely — use `SystemAdmin` instead
  - `IsSuperAdmin()` and `IsPowerAdmin()` replaced with `IsSystemAdmin()`
  - Migration converts existing `SuperAdmin` org role assignments to `SystemAdmin`
  - IdP must rename any `SuperAdmin` groups to `SystemAdmin` before deploy

  #### Domain model cleanup
  - Deprecated fields removed: `Registration.ParticipantJobTitle/Employer/City/Verified/Log`, `Order.ExternalInvoiceId/Paid/Log`, `ApplicationUser.Log`, `EventInfo.ManageRegistrations/ExternalRegistrationsUrl`
  - Legacy log data migrated to `BusinessEvents` table (queryable, structured)
  - `ExternalSync` feature removed (ExternalAccount/Event/Registration entities + service layer archived)
  - Dead code removed: `OrderLine.CreateRefundOrderLine()`, `Order.CreateRefundOrder()`, `PaymentMethodService`, `DbInitializerOptions`
  - `Certificate.Auth` column dropped, `CertificateGuid` renamed to `Uuid`
  - Order customer fields (`CustomerName/Email/VatNumber/InvoiceReference`) kept as intentional snapshot denormalization

  #### UUID on all entities
  - `Uuid` column (UUIDv7) added to all entities for future v4 API migration
  - Unique indexes on all `Uuid` columns
  - Existing rows backfilled with `uuidv7()`

  #### Audit logging
  - `BusinessEvent` logging added for order and registration status changes
  - Replaces removed `AddLog()` / `SetStatus()` methods

  #### API backwards compatibility (v3)
  - `RegistrationDto.Log` and `OrderDto.Log` preserved in responses (return default values)
  - `EventFormDto.ManageRegistrations` hardcoded to `true`
  - `EventFormDto.ExternalRegistrationsUrl` hardcoded to `""`
  - `CertificateDto.CertificateGuid` field name preserved

  #### Other
  - `DefaultAuthenticationService` and `IEventurasAuthenticationService` removed (JWT-only API)
  - `NotAccessibleException` used instead of `InvalidOperationException` for missing user ID
  - `Email` made required on `ApplicationUser`

  **Prerequisites:** Verify IdP role assignments and take a database backup before deploying.

  **Database migration required.** Four migrations: `RemoveMessageLog`, `RemoveAspNetIdentity`, `CleanupDeprecatedFields`, `AddUuidToAllEntities`.

### Minor Changes

- 558cab2: Cleanup legacy code by removing the `MessageLog` domain entity and `MessageLogs` DbSet.
  The `MessageLogs` table is renamed to `Archived_MessageLog` in the database to preserve historical data.
  Foreign keys and indexes are dropped so archived data is not affected by cascade deletes.
  Obsolete `RegistrationBy` and `VerificationCode` columns are removed from the `Registrations` table.

  **Database migration required.** Run `dotnet ef database update` or apply the idempotent SQL script at `src/Eventuras.Infrastructure/sqlscript/database-migrations.sql`.

## 2.31.0

### Minor Changes

- 8db0d59: Add Featured and IncludePastCollections filters to event collections API
  - Featured filter to query only featured collections
  - IncludePastCollections filter (default false) to hide collections where all events have passed
  - Computed dateStart/dateEnd on EventCollectionDto based on contained events

## 2.30.3

### Patch Changes

- 0cc8937: ### ⚙️ CI/CD
  - ci(api): add short SHA output and dispatch release to infra (02e2d56) [@eventuras/api]

- e6d002d: ### Fix: Event description 300 character limit validation (#690)
  - Validate markdown length (not plain text) in MarkdownInput, since markdown is what gets stored
  - Block form submission via react-hook-form when description exceeds 300 characters
  - Add `[StringLength(300)]` to API EventFormDto for a clear 400 response instead of 500
  - Migrate scribo eslint config to flat config format

## 2.30.2

### Patch Changes

- 59bfb7c: ### 🐛 Fix
  - fix(api): switch to standard JSON log formatter for Grafana/Loki compatibility

## 2.30.1

### Patch Changes

- 7f89ee6: ♻️ Refactoring
  - refactor(api): update API documentation and endpoints to use Scalar (8c62852) [@eventuras/api]
  - refactor(api): integrate Scalar API reference (6ea6ac2) [@eventuras/api]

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

## 2.27.10

### Patch Changes

- 65bcedb: ### 🧹 Maintenance
  - chore(infra): adopt Kubernetes deployment via ArgoCD with Helm provisioner chart

## 2.27.1

- Sync release versions across packages api, web, event-sdk

## 0.9.1

### Patch Changes

- ### 🧹 Maintenance
  - chore(api): update deps (823704c) [@eventuras/api]

## 0.7.1

### Patch Changes

### 📝 Documentation

- docs(api): spec file-based email template system (badb44c) [@eventuras/api]

## 0.7.0

### Minor Changes

### 🧱 Features

- feat(api): new PDF generation library and refactor related services (e8e4129) [@eventuras/api]

### 📝 Documentation

- 📝 docs(api): add OpenAPI specification for Eventuras API (70b906e) [@eventuras/api]

### 🐞 Bug Fixes

- fix(api): correct pdfOptions capitalization (0d1ccdc) [@eventuras/api]
- fix(api): update PDF extraction and generation logic (60c226d) [@eventuras/api]
- fix(api): update project reference path for email project (6a93a59) [@eventuras/api]
- fix(api): handle null values for recipient and customer names (61bd64d) [@eventuras/api]
- fix(api): registration patch fixed (5c6b45c) [@eventuras/api]
- fix(api): correct route for PUT to userprofile (5f39690) [@eventuras/api]

### ♻️ Refactoring

- refactor(api): migrate PDF generation to QuestPDF (3bd95b5) [@eventuras/api]
- refactor(api): use iText (5e4436e) [@eventuras/api]
- refactor(api): update editorconfig (28403c6) [@eventuras/api]
- refactor(api): code cleanup (1a36add) [@eventuras/api]
- refactor(api): simplify JSON content creation in tests (9aa73f3) [@eventuras/api]
- refactor(api): streamline JSON serialization in ConvertoClient and HttpClientExtensions (53eee83) [@eventuras/api]
- refactor(api): migrate from Newtonsoft.Json to System.Text.Json for serialization (fa969e5) [@eventuras/api]
- refactor(api): consolidate libs and src folders (2025501) [@eventuras/api]
- refactor(api): streamline organization query methods and improve access control logic (a752e5b) [@eventuras/api]

### ✅ Testing

- test(api): add integration tests for RegistrationProductsController (1038580) [@eventuras/api]
- test(api): remove RegistrationProductsIntegrationTests that doesn't follow testing patterns (14e7217) [@eventuras/api]
- test(api): add unit and integration tests for Registration functionality (278111b) [@eventuras/api]

### 🧹 Maintenance

- chore(api): upgrade dependencies across multiple projects to latest versions (cb1409c) [@eventuras/api]
- chore(api): optimize background job queues and improve email sending rate limit (d88643a) [@eventuras/api]
- chore(api): some updates (a0067bb) [@eventuras/api]
- chore(api): remove legacy CodeGeneration (1e1eda8) [@eventuras/api]
- chore(api): add some tests to pdf lib (38d2611) [@eventuras/api]
- chore(api): remove unnecessary dep (f5d94b0) [@eventuras/api]
- chore(api): use net backgroundservice instead of hangfire (854a4ef) [@eventuras/api]
- chore(api): remove old healthchecks implementation and ui (2c78a36) [@eventuras/api]
- chore(api): use slnx format for solution (8288200) [@eventuras/api]
- chore(api): remove deprecated tests (3049b91) [@eventuras/api]
- chore(api): remove dep (3305613) [@eventuras/api]
- chore(api): use microsoft testing platform v2 (f9d15f8) [@eventuras/api]
- chore(api): optimize query filters for EF Core 9 compatibility (009fc60) [@eventuras/api]
- chore(api): upgrade to net10 (92d1669) [@eventuras/api]
- chore(api): upgrade xunit to v3.2 (8322aa5) [@eventuras/api]
- chore(api): update notification DTOs to include subject and message fields (5de604a) [@eventuras/api]
- chore(api): upgrade stripe deps (f8e99ef) [@eventuras/api]
- chore(api): remove old packages (e90be25) [@eventuras/api]
- chore(api): readd Newtonsoft.Json just to get a patched version (236f2ed) [@eventuras/api]
- chore(api): update package references (69a7fbf) [@eventuras/api]
- chore(api): house cleaning for registration model (0c16931) [@eventuras/api]
- chore(api): remove legacy status change method (5f22dd8) [@eventuras/api]
- chore(api): set default ports all over (53db33e) [@eventuras/api]
- chore(api): update deps (c380b75) [@eventuras/api]

### ⚙️ CI/CD

- ci(api): update Dockerfile to use slnx format (a1a84d9) [@eventuras/api]
- ci(api): set dotnet versions (643b7da) [@eventuras/api]
- ci(api): upgrade setup-dotnet action to v5 (66374a2) [@eventuras/api]

## 0.6.0

### Minor Changes

- ## Initial history (pre-Changesets)
  - chore(api): upgrade dependencies across projects (50df419)
  - feat(api): add more data to excel export (42c4aa8)
  - chore(api): dotnet package updates (7d05b1a)
  - feat(api): orders population by registrations (1c9c984)
  - chore(api): upgrade packages (d0fdad1)
  - fix(api): ensure customers have a name (26ce11a)
  - fix(api): correct the format of dates converted from localdates (83e43cb)
  - fix(api): fixes bug in product delivery summary (87bb21e)
  - chore(api): upgrade nuget packages (5859444)
  - chore(api): dotnet package upgrades (27870a1)
  - chore(api): update dependencies for registrations backend (7449ff2)
  - refactor(api): refactor the excel export service (e7c74c1)
  - feat(api): adds export registrations to excel (f8dc480)
  - feat(api): allow admins to remove mandatory products (c084541)
  - chore(api): upgrade dotnet packages 2024-04-21 (5ee0a92)
  - feat(api): add error handling to pdf generator (11d3e13)
  - chore(api): upgrade backend packages (4050111)
  - refactor(api): consolidate comunications projects (55a05fd)
  - feat(api): provide more Order information for frontend (1a6e9a5)
  - feat(api): add filtering events by collection (26b6c24)
  - feat(api): finish event collections api (f504478)
  - fix(api): fix failing tests (77f2482)
  - feat(api): extend user profile with new fields (dfea21d)
  - chore(api): backend updates 2024-02-14 (ab568f2)
  - chore(api): backend packages 2024-02-12 (a91288f)
  - fix(api): add using System (93052e3)
