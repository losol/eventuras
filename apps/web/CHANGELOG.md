# @eventuras/web

## 3.18.2

### Patch Changes

- 47e0504: Course descriptions in the event list no longer show the top half of a third line.

## 3.18.1

### Patch Changes

- 4d367fc: Update the Markdown editor to `@eventuras/scribo-markdown` 0.11.2. The bullet and numbered list items in the toolbar now work, the toolbar and link editor can be used from the keyboard, and only complete web, email and phone links are accepted.
- Updated dependencies [840f74d]
- Updated dependencies [9e6ef27]
  - @eventuras/event-sdk@4.0.0

## 3.18.0

### Minor Changes

- b518e5a: Show invoices that PowerOffice reports as `Settled` as "Nothing outstanding" ("Ikke utestående") in the order's payment status and the event's invoice sync, and count them in the sync summary. Eventuras can't tell whether such an invoice was paid, credited or written off without access to the customer ledger.
- c052645: Add a global search. A search button in the top navigation, or Ctrl/⌘+K, opens a quick-search dialog with results grouped by type: events and collections for everyone, your own registrations when signed in, and for admins the organization's events, users, registrations and orders. Admins can open an event hit on its public page or in admin. "Show all results" leads to a new /search page.
- 05b7a46: Admins can send an e-mail or SMS to a user from the user drawer, and see the latest messages sent to them with status and sender. The buttons say why they are unavailable when the user has no e-mail or phone number, or the organization can't send that channel.

### Patch Changes

- Updated dependencies [f80d7cb]
- Updated dependencies [b518e5a]
- Updated dependencies [ff72e7b]
  - @eventuras/event-sdk@3.13.0

## 3.17.0

### Minor Changes

- 9224315: Filter and search the admin order and registration lists. Both lists show the newest first and get status tabs, a search field (name, email, event or number) and an event filter. The filters live in the URL, so they survive a reload and can be shared as a link. The registration list also shows the event, registration time and status, and the order list shows each order's status.
- d08796a: The economy tab on the event admin page is now a working invoice view: a one-line summary
  replaces the tiles, filter tabs narrow the table to drafts, orders ready to invoice, unpaid or
  paid invoices and cancellations, and each order is a row with payer, payment method, amount and
  invoice status that opens the order drawer. Rows flag a missing payer, EHF without an org number
  and open orders on cancelled registrations. Drafts can be verified per row or all at once. The
  event page now loads every registration, not only the first 100.
- 52c7e63: Admins can sync payment status for every invoice on an event with the new "Synkroniser fakturaer" button in the event's economy tab. A toast sums up what was found, and a panel lists invoices that could not be checked, with their errors, and those whose status changed.
- 5597777: Admin order view shows snapshot prices with VAT and totals, payer, invoice status and editable comments, can cancel orders, and opens in a drawer from order lists, the user drawer and registrations.
- b13579d: Invoices that go straight to the customer are now reviewed one by one. Each invoice gets its
  own card with the customer, delivery, order lines, VAT and total, and is sent only when the
  admin clicks "Approve and send" on it. Invoices left unapproved are not sent and their orders
  stay verified. When the organization only creates drafts in PowerOffice, the wizard works as
  before.
- a82bba2: The invoice wizard checks the event's setup in the accounting system (project and products) before invoicing. When something is missing, a first step "Oppsett i PowerOffice" lists it and creates it before the invoices can be sent.
- d289813: Admins can check an invoice's payment status in the accounting system from the order view.
- b899cee: Show admins when invoicing sends the invoice straight to the customer, confirm bulk sends with count and total, and report the send outcome.

### Patch Changes

- b924cf4: Sending an invoice to the accounting system now shows a spinner on the button and blocks a second click until the answer comes back, so a slow PowerOffice can no longer lead to a double invoice. The invoicing wizard and the order invoice drawer also show a spinner while they load orders and look up the customer.
- c7ace05: Drafts on the event economy tab that can't be verified safely (cancelled registration, missing payer, EHF without org number) now get their own "Review" tab and a warning in the summary. Admins can fix the payer or verify them anyway after confirming, and the bulk verify reports how many were left for review.
- fedcc52: The invoicing wizard offers to verify draft orders first, and an order marked invoiced without a linked invoice no longer reads as not invoiced.
- 4ce4d79: Invoicing now says why an order can't be invoiced. A rejected order shows the API's reason (for example "Order 65 has no order lines."), and a server error shows a short "Something went wrong" with a reference to quote to support, instead of the generic ASP.NET text. In the invoicing wizard, an order whose check fails gets the reason on its own card while the admin carries on with the rest, and results are shown inline rather than as toasts that covered the drawer's buttons. After an invoice is sent, the next one waiting is scrolled into view. Orders without order lines are flagged "No order lines" in the economy tab's review list, skipped by "Verify all", and can't be picked in the wizard.
- 311ba1f: The organization settings list is compact: short labels with the description behind an info button, and switches for on/off settings.
- Updated dependencies [1651875]
- Updated dependencies [88ea826]
- Updated dependencies [76f4b99]
- Updated dependencies [0aff828]
- Updated dependencies [7900fd4]
- Updated dependencies [bf46632]
  - @eventuras/event-sdk@3.12.0

## 3.16.1

### Patch Changes

- 2e5bf29: The payment methods admin page loads again instead of failing with an environment error in the browser.
- f4b3839: The invoicing wizard loads events with more than 250 verified orders again, and the order drawer shows the customer check with an icon and proper padding.
- @eventuras/event-sdk@3.11.1

## 3.16.0

### Minor Changes

- 58abbd8: Organization settings can now be changed on the system page. A secret shows only whether it is set and can be replaced, never read back; a setting with fixed choices, such as the PowerOffice environment, is picked from a list.
- 8d6f9c4: Creating an invoice now returns `feedback`: a list of items with a code, a severity (`Info` or `Warning`) and a message. When PowerOffice refuses EHF because the organization number is not registered in ELMA, the invoice is sent as PDF by email instead of failing. The admin then sees a warning with code `customer.delivery.fallback`, and the order history records it.
- ea01dde: Invoicing sends orders whose accounting customer matches right away and stops only on a discrepancy, with «Behold» chosen by default. The order drawer shows the payer, the invoice lines, the total and the customer status before you send; fields that differ are preselected for update, so sending confirms the change.
- 8d6f9c4: Admins can invoice from the event's economy section with a wizard: choose all or some verified orders, then for each invoice see where the customer in the accounting system differs from the payer, and choose per field whether to keep or update it, or overwrite everything with the new details.
- 7a488df: Admins can now turn the organization's payment methods on and off, limit them to admins and pick the default on the new payment methods page.

### Patch Changes

- 85ae9e0: Registering picks a payment method the event's organization offers: the payer's usual invoice type when available, else the organization's default.
- Updated dependencies [85ae9e0]
- Updated dependencies [8d6f9c4]
- Updated dependencies [c378480]
  - @eventuras/event-sdk@3.11.0

## 3.15.1

### Patch Changes

- 2123db4: Update dependencies, among them ratio-ui 2.42.0, Sentry 11.19.0 and next-intl 4.15.3.

## 3.15.0

### Minor Changes

- 924531f: Move to `@eventuras/fides-auth` 1.0 (beta). Everyone logs in again once after the deploy, since 1.0 doesn't read 0.x sessions; roll out all replicas at once. The proxy now refreshes the session before a page, action or route renders, so pages no longer refresh tokens themselves. The browser asks the new `/api/auth/session` endpoint, which replaces `/api/auth/status`. The e2e helpers read the access token with fides-auth itself instead of decrypting the cookie.

## 3.14.0

### Minor Changes

- ebf53ba: New admin front page: searchable event overview with Upcoming/Drafts/Past/All tabs and counts, status badges, relative dates and a capacity bar per event.
- 45966c0: The registration flow asks who pays the invoice: the participant, their own company or another organization. Organization payers give an organization number (checked for Norwegian numbers), the organization's name, a contact person and an invoice address; another organization must also give an invoice reference. The API stores the payer type and contact person, and copies changed payer details to orders that are not invoiced yet, so the invoice goes to the chosen payer with the chosen payment method. PowerOffice matches organization customers on the organization number only, and no longer falls back to the participant's email.

### Patch Changes

- 9f405f6: Business events include `subjectName`, `subjectId` and `actorName`, looked up at read time. The admin activity timeline shows who the change was about (linked to its admin page) and who made it.
- d216dc3: Upgrade `@eventuras/fides-auth-next` to 0.8.0. The session helpers and the login, callback, logout and heartbeat routes now come from one `createFidesAuth` instance bound to `SESSION_SECRET` and the OIDC config, instead of reading the secret from the environment inside the library. Existing sessions stay valid; `SESSION_SECRET` is still 64 hex characters.
- Updated dependencies [9f405f6]
- Updated dependencies [45966c0]
  - @eventuras/event-sdk@3.10.0

## 3.13.1

### Patch Changes

- 6cb7a18: Public pages only show "not found" on a 404. A busy API (`429`) shows a "lots of visitors right now, try again" message; other failures go to the error page. The frontpage shows its notice instead of an empty list.
- @eventuras/event-sdk@3.9.1

## 3.13.0

### Minor Changes

- d5f2b3b: The admin system page lists the organization's consents and reservations (processing purposes) for every admin, and lets a system admin create one: code, name, the text users decide on, consent or reservation, whether it applies to the whole organization or to each registration, and whether it covers special category data, which forces a consent.

### Patch Changes

- Updated dependencies [6bbfc26]
  - @eventuras/event-sdk@3.9.0

## 3.12.0

### Minor Changes

- 8955adb: The user page has a "Privacy and consent" section: each of the organization's current processing purposes as a switch, so an existing customer can reserve themselves against marketing. On means the organization may process for the purpose, so an unanswered reservation starts on and an unanswered consent starts off. A change is saved straight away, with a toast, and the switch moves back if saving fails. The section is left out when the organization has no purposes.

### Patch Changes

- 35f2db7: Upgrade `@sentry/nextjs` to 11. `withSentryConfig` now comes from `@sentry/nextjs/config`, `enableLogs` is gone (logs are always on), and `sendDefaultPii` is replaced by `dataCollection`. `SENTRY_SEND_DEFAULT_PII` still switches user info, cookies, headers and query params, and request bodies and local variables are never sent, so events carry what they did with Sentry 10.
- Updated dependencies [eedea68]
- Updated dependencies [b5fc153]
- Updated dependencies [aa8e7d9]
- Updated dependencies [70783cf]
  - @eventuras/event-sdk@3.8.0

## 3.11.1

### Patch Changes

- Updated dependencies [141f698]
- Updated dependencies [c575450]
  - @eventuras/scribo@0.10.7
  - @eventuras/smartform@0.3.27
  - @eventuras/markdown-plugin-happening@4.0.9
  - @eventuras/event-sdk@3.7.1

## 3.11.0

### Minor Changes

- da9759d: The admin system page is split by role. Every admin sees the state of the installation — the health checks, and a new version section naming the running build of the web app and the API (version, commit, build time, image tag). The rest is SystemAdmin-only and labelled as such: the organization settings, and the diagnostics buttons that deliberately raise errors.
  
  The page no longer prints `POWER_OFFICE_APP_KEY` in clear text. It lists every registered setting grouped by section and reads the API's own `sensitivity`, so a secret is shown as a secret and its value never reaches the browser. Whether one is configured comes from `isSet` rather than being inferred from a blank value — once the value is withheld, an empty one means nothing.
  
  Both have a fallback for a deployment where the web app is ahead of the API: a credential-looking name still counts as a secret, and an absent `isSet` falls back to the value. Without them a version skew would print a credential in clear text, or report every configured secret as missing.
  
  `triggerErrorTest` had no role check of its own and `triggerWebServerError` accepted any org Admin; both now require SystemAdmin, matching who can see the buttons.
- b2f1eb1: A person's name in admin now opens a user drawer: their personal details, their registrations and their orders in the organization, newest first, each linking on to the event or order. It is one drawer in the admin shell, so the same name opens it from the user list, the participant list, the event dashboard, the product delivery summary, the order and registration lists, and the registration details. Following a link out of it closes it.
  
  The participant list's user icon and the user list's "View" button are gone; the name does the job, and editing the user is in the drawer's footer.
  
  The detail pages for users, orders, certificates and collections lost their white header band in dark mode. It came from `dark:bg-black`, a variant that doesn't exist in ratio-ui's stylesheet, so only `bg-white` ever applied.
- f533339: The admin tables run on `@eventuras/datatable` 0.8, which moved to TanStack Table v9 and ships it as its own dependency, so the web app no longer depends on TanStack at all. Columns are typed with the datatable's `DataTableColumnDef`, so columns built for another row type than the table's data are a type error.
  
  The tables look different: they render through Ratio UI's `Table`, so rows are separated by the theme's hairlines rather than zebra striping, and header and cell tones follow the theme in light and dark.
  
  `enableSorting: true` is gone from two columns. It never did anything — the datatable has never registered sorting, in 0.6 or now — but TanStack v8 accepted the option silently, where v9's types reject it. No table sorted before this change, and none does after.

### Patch Changes

- Updated dependencies [671dfdf]
  - @eventuras/event-sdk@3.7.0

## 3.10.0

### Minor Changes

- 51ba30a: The product summary page — the delivery list for one product on an event — now filters by participation status the way the participant list does: Active, Waiting list and Cancelled as toggles above the table, defaulting to Active. The counts come from the rows themselves rather than the event statistics, so the number on a toggle always describes what the table can show.
  
  It also renders in dark mode again. The page pinned its header section with `bg-white dark:bg-black`, but ratio-ui themes through `[data-theme="dark"]` rather than Tailwind's `dark:` variant, so only the `bg-white` half existed. The section stayed white in every theme while the text used the dark theme's tokens, leaving the product name almost invisible against it.
  
  Two more things that were wrong on the page:
  
  `Edit products` linked to `/admin/events/{id}/products/edit`, a route that does not exist — the editor lives on the event's products tab. The link now goes there.
  
  The column headers and the breadcrumb were hardcoded English on a page that is otherwise translated. They reuse the existing `admin.participantColumns.*` keys, with two new ones for quantity and registration.
  
  Smaller: registration status is a status-coloured badge instead of raw text, matching the filter groups; the last breadcrumb segment uses a theme token instead of a fixed grey, which did not adapt to the theme either; and the totals line is gone, since the counts now sit on the toggles.

### Patch Changes

- Updated dependencies [ca7342d]
  - @eventuras/event-sdk@3.6.0

## 3.9.0

### Minor Changes

- 8b9fcca: The public events page can show past courses: `/events?archive=true` lists events that have ended, newest first, fifty per page with previous/next links, and the upcoming list links to it. The archive starts where the API's upcoming list stops, so a course is never in both lists at once. A page number past the end lands on the last page.

### Patch Changes

- c1fc667: Registering for an event sends the selected products in the create request instead of a follow-up request. The confirmation email now lists everything the participant chose, and a registration can no longer end up confirmed without its products because the second request failed.
- ab3f7b2: Removes `utils/api/functions/events.ts`, an unused second copy of the event registration flow. Nothing imported it, and it still created registrations before adding products, the ordering that left confirmation emails listing only the mandatory ones. Its folder README went with it: it documented a forwarder route, an `apiFetch` helper and `ApiURLs`, none of which exist any more.
- Updated dependencies [b6d0398]
  - @eventuras/event-sdk@3.5.0

## 3.8.0

### Minor Changes

- 52e1288: Sending an event notification now goes through a confirmation step that names who receives it. The step resolves recipients from the `eventId` that will actually be sent — the event title and dates are fetched by that id rather than taken from the page — so a form aimed at the wrong event says so instead of echoing the page back. Recipients mirror the API's own rules (requested statuses and types, active users only, reachable on the channel), and sending is blocked when the filter resolves to nobody.
  
  The admin sidebar's event-section links now follow the URL instead of the pinned event in `sessionStorage`. A stale pin could previously point those links at a different event than the one on screen, with no visible difference but a small muted title. The pinned title, participant count and activity log are shown only when the pin matches the event in the URL, and the product summary page pins too, so the pin no longer drifts there.
  
  The sidebar's participant count comes from the event statistics instead of `registrations.length`, which was one page of at most 100 and counted cancellations and the waiting list.

## 3.7.0

### Minor Changes

- da22979: Redesign the public event detail page: editorial hero with eyebrow, serif title and lead, a key-facts strip, and a sticky registration card in a right-hand column from lg. Empty content sections no longer render headings, and the registrations-open status label now reads as a status ("Påmelding åpen") instead of a call to action.
- 162d84f: Sticky two-row navigation on the event detail page: the public site navbar now sticks to the top with a surface background and hairline, and a section nav sits directly under it with mono overline links (Informasjon · Program · Praktisk · Påmelding) that highlight the section in view. Anchors land clear of both bars, and the sticky registration card sits below them on wide screens.
- 32ac321: Site settings can carry an `occasions` block — days the site marks (mourning, Pride, Christmas, New Year, Constitution Day) as a dated override and a yearly schedule. The block is validated entry by entry (invalid entries are logged and dropped), resolved per request in the site's time zone, and the active occasion is exposed as `data-occasion` on `<html>`, with ratio-ui's `data-motion="none"` switch set during mourning. Theming follows ratio-ui's two axes: an occasion or the site can set a named palette (`theme` → `data-theme`, e.g. `bureau`, `ink`) and/or force a colour scheme (`colorScheme` → `data-color-scheme`), rendered server-side with the theme toggle hidden while forced. The light/dark toggle itself now writes `data-color-scheme` instead of the legacy `data-theme="dark"` — the consumer step of ratio-ui's theme migration; stored preferences carry over. No visual changes yet: occasion styling and announcements follow in ratio-ui.

### Patch Changes

- 1084844: Adopt the ratio-ui 2.19 detail-page primitives on the public event page: Heading `size` for the editorial serif scale, `DescriptionList` `facts`/`meta` variants for the key-facts strip and registration-card rows, `AsideLayout` for the sticky registration rail (which also fixes the aside being capped at `max-w-sm` on tablets), and `Text` for the lead. Shared `getEventFacts` helper replaces the duplicated date/location/deadline building.
- 407c45b: The registration CTA in the event hero now has its own test id (`event-registration-button-hero`) so `event-registration-button` uniquely identifies the one in the registration card, and `/api/healthz` reports `gitSha` and `imageTag` so a deploy gate can verify which build is serving without authenticating.
- 43e2b82: Fix the standalone server crashing on startup with `Cannot find module '@swc/helpers/esm/_interop_require_default.js'`. Since next 16.3.1 (which pins `@swc/helpers` 0.5.23), Node >= 22.10 resolves the helper through the new `module-sync` export condition to the esm files, while Next's output file tracing follows the `require` condition and ships only the cjs files. Force the whole package into the trace via `outputFileTracingIncludes` until vercel/next.js#90567 is fixed upstream.
- b73d6fe: Adopt ratio-ui 2.22: the event detail page uses ratio-ui's `SectionNav` (with its `useActiveSection` scroll-spy) instead of a local copy, sticky offsets are CSS lengths on `AsideLayout.Aside` and `--scroll-margin-top` instead of px approximations and inline scroll margins, and the site navbar names its landmark (`aria-label`) so a page with a section nav has two named `<nav>`s. Also picks up `@eventuras/ratio-ui-next` 1.0.1 (same API — the major marks the package stable and adds its licence and provenance) and `@eventuras/markdown` 0.15.1.
- 3752457: Update to ratio-ui 2.23, which fixes the account menu dragging the sticky header out of the viewport: its popover was modal, and React Aria locks scrolling for modal overlays by setting `overflow: hidden` on the root element, which leaves `position: sticky` without a scrollport. Opening the menu on a scrolled page dropped the navbar and the section nav to the top of the document and took the open menu with them.
- Updated dependencies [b73d6fe]
- Updated dependencies [3752457]
  - @eventuras/smartform@0.3.26

## 3.6.0

### Minor Changes

- 44f3f72: The event admin gets an activity drawer: every business event recorded on the pinned event — the event itself, its registrations and their orders — in a drawer that overlays whichever section you are on, opened from the sidebar's "Aktivitet" button or from the overview. Filter by all/event/registration/order, refresh on demand (no live push yet). The overview's "latest notifications" card becomes "latest activity", showing the four newest records with a link into the drawer.
- 82a17a9: The Excel export of an event's registrations is now a dialog opened from the participant list ("Eksporter til Excel") instead of its own admin tab: pick the registration statuses to include (with counts per status), see how many registrations that is, download, and get the filename back. The file is named after the event slug. The download logic lives in a `useExcelExport` hook; the old plain Excel buttons (participant list toolbar, the Advanced editor tab) are gone, so the dialog is the one way to export.

### Patch Changes

- 090825e: The event overview's cards use the elevated card background instead of a transparent fill, so key facts and the latest-registrations/activity lists stand out from the page surface in both themes.
- 69d6263: Upgrade @eventuras/ratio-ui to 2.18.0 (NavTree expanding rail, surface-dark as a theme context, new SaveStatus and EmptyState components).
- a6df556: The markdown editor's stylesheet no longer styles bare `ul` and `pre` elements globally — the rules are scoped to the editor. Unscoped, they overrode the design system's list reset on any page that loaded the editor, which is why the admin sidebar grew bullet points and indentation on event pages.
- Updated dependencies [ac930f2]
- Updated dependencies [b6ee437]
- Updated dependencies [69d6263]
- Updated dependencies [a6df556]
  - @eventuras/event-sdk@3.4.0
  - @eventuras/smartform@0.3.25
  - @eventuras/markdown-plugin-happening@4.0.8
  - @eventuras/scribo@0.10.6

## 3.5.0

### Minor Changes

- a50b85b: The event admin gets an overview section (now the default when opening an event): key facts — registered/max with waiting list, dates with duration, venue, revenue with draft-order count — plus the five latest registrations with status and order total, and the four latest notifications, each linking on to its full section. Order revenue maths is shared with the economy section via `computeOrderStatistics`, which now also counts refunded orders (shown as its own tile in the economy section) and leaves cancelled and refunded orders out of the revenue total.
- fbb7a34: Admin gets a sidebar shell (ratio-ui `Sidebar` + `NavTree`) with the top-level areas — events, users, orders, registrations, collections, organizations, system — and a drawer with the same navigation on small screens. Opening an event pins it in the sidebar with its sections (participants, communication, products, economy, edit, export); the pin stays while moving between areas and is cleared with the close button. The event admin page now renders one section at a time from `?tab=`; only the five editor tabs keep a tab strip, inside the edit section. First step towards the admin IA prototype; the overview dashboard, export dialog and activity drawer come later.

### Patch Changes

- 548c10f: Excel participant lists no longer include cancelled registrations. The registrations endpoint accepts a `Statuses` query parameter (exposing the service layer's existing status filter), and the admin Excel export requests every status except `Cancelled`.
- 1935e4b: Tame the "hyperactive mouse" in number inputs: scrolling past a focused number field no longer steps its value, and `NumberInput` gets a `noSpinner` mode that renders a numeric text field without arrows — used for the product sales account, whose spinner sat right above the save button and got misclicked into changing the account number.
- 5c908be: Upgrade the fides-auth packages.
- Updated dependencies [1935e4b]
  - @eventuras/smartform@0.3.24
  - @eventuras/event-sdk@3.3.5

## 3.4.6

### Patch Changes

- c91a02e: Upgrade the fides-auth packages.

## 3.4.5

### Patch Changes

- ea2a3e1: Stop logging users out while their session is still refreshable: upgrade `@eventuras/fides-auth-next` to 0.7.0 (expired access token + live refresh token now means "refresh", not "log in again"), make the proxy validation-only so it cannot burn a rotated refresh token, report expired-but-refreshable as authenticated from the status route, and adopt POST-only logout with `id_token_hint`. Auth paths now log the library's `session.*` event vocabulary with `sid` for correlation.

## 3.4.4

### Patch Changes

- a1b951b: Consume `@eventuras/markdown` from npm (now maintained in ratio-ui); remove the superseded `libs/markdown` copy
- 4da06c8: Consume the shared foundation packages (`eslint-config`, `typescript-config`, `vite-config`, `logger`, `core`, `core-nextjs`, `app-config`) from npm — they are maintained in the origo repo now; the workspace copies are removed
- 8fc4341: Adapt the payment step to ratio-ui 2.17's typed Input props: nullable `defaultValue` narrowed with `?? undefined`, and react-hook-form's `FieldErrors` mapped to the stricter `errors` shape
- 91c8aeb: Fix frontpage 500: split SiteNavbar into server/client halves — ratio-ui 2.14 made Navbar a `use client` module, so its compound statics (`Navbar.Brand`/`Navbar.Content`) are `undefined` when dotted from a server component
- Updated dependencies [4da06c8]
- Updated dependencies [01402a0]
  - @eventuras/event-sdk@3.3.4
  - @eventuras/markdown-plugin-happening@4.0.7
  - @eventuras/scribo@0.10.5
  - @eventuras/smartform@0.3.23

## 3.4.3

### Patch Changes

- 787b4c7: Admin certificate PDF and registration Excel downloads now send the active organization via the `Eventuras-Org-Id` header.
- Updated dependencies [44151f4]
  - @eventuras/event-sdk@3.3.3

## 3.4.2

### Patch Changes

- 1d8ff91: Ship pending dependency updates.

## 3.4.1

### Patch Changes

- Updated dependencies [b0f301b]
- Updated dependencies [5519c0b]
  - @eventuras/event-sdk@3.3.0
  - @eventuras/markdown-plugin-happening@4.0.6
  - @eventuras/smartform@0.3.22
  - @eventuras/datatable@0.5.29
  - @eventuras/markdown@9.0.6

## 3.4.0

### Minor Changes

- a178d1f: Add a "Create new organization" drawer to the admin organizations page. Submits to the existing `POST /v3/organizations` endpoint (SystemAdmin only) and redirects to the new organization so an admin can immediately add members.
- a562894: Surface the product `salesAccount` field: regenerate the SDK types to include it, and add an optional "Sales account" input to the admin product create/edit form.

### Patch Changes

- 00ac341: Show the user's own ID in a discreet "User details" accordion at the bottom of the account page (useful for support).
- a5c1d60: Surface backend health diagnostics in admin: the `/admin/system` page reads the API's admin-only `/health/diagnostics` and renders each check as a ratio Panel (red on problems), and the `/admin` dashboard shows a warning banner — linking on to the details — whenever a check is not Healthy. Starts with pending database migrations.
- Updated dependencies [d2b4f73]
- Updated dependencies [7e4039e]
- Updated dependencies [0b2432a]
- Updated dependencies [a562894]
- Updated dependencies [7250e63]
  - @eventuras/fides-auth-next@0.3.0
  - @eventuras/ratio-ui@2.7.0
  - @eventuras/event-sdk@3.2.0
  - @eventuras/datatable@0.5.28
  - @eventuras/ratio-ui-next@0.1.29
  - @eventuras/smartform@0.3.21

## 3.3.10

### Patch Changes

- 12d3b95: Skip Sentry client-side initialisation when `navigator.userAgent` matches a known crawler (detected via the new `isBot` helper from `@eventuras/core/useragents`). Crawlers produce ChunkLoadError and hydration noise that's not actionable; suppressing the SDK at init time keeps those events out of the error tracker without affecting real users.
- Updated dependencies [8e09062]
- Updated dependencies [a6ac019]
- Updated dependencies [7ccc38e]
  - @eventuras/core@0.4.0
  - @eventuras/ratio-ui@2.6.0
  - @eventuras/event-sdk@3.1.3
  - @eventuras/datatable@0.5.27
  - @eventuras/ratio-ui-next@0.1.28
  - @eventuras/smartform@0.3.20

## 3.3.9

### Patch Changes

- Updated dependencies [e275a40]
- Updated dependencies [4939c3e]
- Updated dependencies [3b307db]
- Updated dependencies [c970894]
- Updated dependencies [23402a4]
- Updated dependencies [c3aa762]
  - @eventuras/fides-auth-next@0.2.0
  - @eventuras/ratio-ui@2.5.0
  - @eventuras/datatable@0.5.26
  - @eventuras/ratio-ui-next@0.1.27
  - @eventuras/smartform@0.3.19

## 3.3.8

### Patch Changes

- 4d6880c: Isolate each tab in the admin event editor behind an `ErrorBoundary` so a deep crash inside one tab no longer takes down the whole admin page. Logs to Sentry with `section: admin` and `tab: <id>` tags.
- b3bdb6f: Extract `RouteErrorView` and route `app/error.tsx` + `admin/error.tsx` through it. Refactor with a visual tweak: error-page actions now use `ratio-ui` `Button` + `Link` instead of hand-rolled tailwind buttons, so they match the rest of the app.
- Updated dependencies [0457941]
- Updated dependencies [cf7a1a5]
  - @eventuras/ratio-ui@2.4.0
  - @eventuras/scribo@0.10.4
  - @eventuras/event-sdk@3.1.2
  - @eventuras/datatable@0.5.25
  - @eventuras/ratio-ui-next@0.1.26
  - @eventuras/smartform@0.3.18

## 3.3.7

### Patch Changes

- 2fc396e: Fix Sentry init timing in `InitSentry`. In the App Router, `<Script strategy="beforeInteractive">` is queued into Next's `__next_s` runtime instead of emitted as an inline `<script>`, so it executes _after_ the client bundle. `instrumentation-client.ts` reads `window.__SENTRY_CONFIG__` at module top-level and saw `undefined`, so `Sentry.init` never ran. Render the config as a plain `<script dangerouslySetInnerHTML>` so it executes synchronously at parse time, before any module.

## 3.3.6

### Patch Changes

- 99f39cb: Add Next.js application manifest (`manifest.ts`) for PWA support and browser theme integration
- Updated dependencies [3b1c4fb]
  - @eventuras/ratio-ui@2.3.0
  - @eventuras/datatable@0.5.24
  - @eventuras/ratio-ui-next@0.1.25
  - @eventuras/smartform@0.3.17
  - @eventuras/fides-auth-next@0.1.12

## 3.3.5

### Patch Changes

- Updated dependencies [991b508]
- Updated dependencies [745a994]
- Updated dependencies [b399eb5]
  - @eventuras/ratio-ui@2.2.0
  - @eventuras/datatable@0.5.23
  - @eventuras/ratio-ui-next@0.1.24
  - @eventuras/smartform@0.3.16

## 3.3.4

### Patch Changes

- 2842f02: Pick up the recent frontpage and event-list polish — collection-name badges on rows in the all-courses list, on-demand filter that accepts both `OnlineCourse` and the legacy `Course + onDemand` shape, headline + markdown description in the event-list row body, and the `formatCompactDateRange` fix that stops doubling the period for nb-NO multi-day labels.
- Updated dependencies [2842f02]
- Updated dependencies [ac349ed]
  - @eventuras/ratio-ui@2.1.0
  - @eventuras/core@0.3.1
  - @eventuras/datatable@0.5.22
  - @eventuras/ratio-ui-next@0.1.23
  - @eventuras/smartform@0.3.15

## 3.3.3

### Patch Changes

- da8ba03: Self-host the brand fonts (Source Serif 4 + Source Sans 3) and drop the Google Fonts CDN dependency.

  The fonts ship as variable WOFF2 in the published package, both axes (weight 200–900 + italic) covered. They're exposed as a separate opt-in stylesheet so the bundler keeps them as files rather than inlining them into the main CSS.

  ```ts
  // In your root layout — once
  import '@eventuras/ratio-ui/ratio-ui.css';
  import '@eventuras/ratio-ui/fonts.css'; // new — adds Source Serif 4 + Source Sans 3
  ```

  Without the `fonts.css` import, the type tokens fall back to the system serif/sans stack defined in `tokens/typography.css` (`ui-serif, Georgia, serif` etc.). Existing apps using the Google Fonts CDN behavior will silently fall back to system fonts after upgrading without the new import.

  All apps in this repo (`apps/web`, `apps/historia`, `apps/idem-admin`, `apps/idem-idp`, `apps/dev-docs`) have been migrated to add the `fonts.css` import.

  ### License

  Source Serif 4 and Source Sans 3 are licensed under the SIL Open Font License 1.1. The full license text and copyright notices are bundled with the fonts at `src/fonts/OFL.txt` and ship with the published package.

  ### WOFF2

  The fonts are shipped as WOFF2 (variable). WOFF2 is supported in 97%+ of browsers and is roughly 60–75% smaller than the original variable TTFs (~1 MB total vs ~3 MB). The four files are roughly 137 KB / 168 KB (Sans italic / roman) and 343 KB / 424 KB (Serif italic / roman).

  ### Why a separate import

  Vite's library mode + Tailwind v4's CSS pipeline inline all `@font-face url()` references as base64 data URLs by default, which would have ballooned the bundled `ratio-ui.css`. Shipping `fonts.css` as a hand-written file outside the Vite bundle keeps the URLs intact, lets the consumer's bundler resolve them as separate cacheable assets, and keeps the main CSS small.

- d86894a: Replace `NumberCard` with a new `ValueTile` primitive at `@eventuras/ratio-ui/core/ValueTile`, and add a `tile` variant to `Card`.

  ```tsx
  // Convenience API — replaces NumberCard
  <ValueTile number={42} label="Total events" />

  // Compound API — for editorial stat phrases with rich markup
  <ValueTile>
    <ValueTile.Value>
      <em className="text-(--accent)">240+</em> articles
    </ValueTile.Value>
    <ValueTile.Caption>Across reading, writing, research, and craft</ValueTile.Caption>
  </ValueTile>

  // Card.tile — quieter editorial card surface
  <Card variant="tile">
    <Heading as="h4" marginBottom="xs">Tokens</Heading>
    <p className="text-sm text-(--text-muted)">Color scales, typography…</p>
  </Card>
  ```

  ### `ValueTile`
  - Two APIs in one component: a `number` + `label` shorthand (matching the prior `NumberCard` shape) and a compound `ValueTile.Value` + `ValueTile.Caption` for rich editorial markup.
  - `orientation?: 'vertical' | 'horizontal'` — defaults to `vertical` (used by Hero side panels and dashboard tiles); `horizontal` lays them out baseline-aligned for inline data displays.
  - No surface of its own — wrap in `Card` (e.g. `variant="outline"` or `variant="tile"`) when you want a border or background.
  - Adopts the editorial brand typography: serif Linseed-800 display value, small muted caption — replaces the prior cold sans-bold look in `NumberCard`.

  ### `Card.tile`

  New variant: `p-6 rounded-lg border border-(--border-1) bg-(--card)` — a quieter editorial card with the modern surface tokens, separate from the heavier `default` variant.

  ### Breaking
  - **`@eventuras/ratio-ui/visuals/NumberCard` is removed.** Migration: replace
    ```tsx
    <NumberCard number={n} label={l} variant="outline" />
    ```
    with
    ```tsx
    <Card variant="outline" className="text-center">
      <ValueTile number={n} label={l} className="items-center" />
    </Card>
    ```
    `apps/web`'s `EconomySection.tsx` is migrated as part of this change.

- Updated dependencies [c42ceff]
- Updated dependencies [90b83f5]
- Updated dependencies [9056263]
- Updated dependencies [f193007]
- Updated dependencies [0c33e7e]
- Updated dependencies [b2073e2]
- Updated dependencies [439d1bc]
- Updated dependencies [8d120ff]
- Updated dependencies [23bffe4]
- Updated dependencies [0026040]
- Updated dependencies [811526d]
- Updated dependencies [8c058ec]
- Updated dependencies [71d4644]
- Updated dependencies [212c407]
- Updated dependencies [6b4dc48]
- Updated dependencies [4df1e9b]
- Updated dependencies [67da869]
- Updated dependencies [d2e3286]
- Updated dependencies [9e1c5e9]
- Updated dependencies [18c0976]
- Updated dependencies [2205b54]
- Updated dependencies [38f2ec7]
- Updated dependencies [47dc304]
- Updated dependencies [c403912]
- Updated dependencies [3522c1e]
- Updated dependencies [2382fb5]
- Updated dependencies [5775e95]
- Updated dependencies [2c509b0]
- Updated dependencies [71d4644]
- Updated dependencies [da8ba03]
- Updated dependencies [e941cf7]
- Updated dependencies [59474a4]
- Updated dependencies [294e31f]
- Updated dependencies [5220555]
- Updated dependencies [59fd88b]
- Updated dependencies [d86894a]
- Updated dependencies [a29b507]
  - @eventuras/ratio-ui@2.0.0
  - @eventuras/core@0.3.0
  - @eventuras/fides-auth-next@0.1.11
  - @eventuras/ratio-ui-next@0.1.22
  - @eventuras/smartform@0.3.14
  - @eventuras/datatable@0.5.21
  - @eventuras/markdown@9.0.5
  - @eventuras/markdown-plugin-happening@4.0.5
  - @eventuras/scribo@0.10.3
  - @eventuras/logger@0.8.1
  - @eventuras/app-config@0.1.4

## 3.3.2

### Patch Changes

- @eventuras/fides-auth-next@0.1.10

## 3.3.1

### Patch Changes

- 135e60e: feat(ratio-ui): Dialog size prop; refactor(web): widen + clean ProductModal

  **ratio-ui**: `<Dialog>` takes a new `size` prop (`sm | md | lg | xl`)
  mapped to 28 / 32 / 42 / 56 rem max-widths on the panel. Default is
  `md` (~32rem). Callers that need the previous narrower width can opt
  in with `size="sm"`. Arbitrary max-width values are used in place of
  Tailwind's `max-w-md/lg/xl` utilities because ratio-ui's spacing
  tokens override the same `--spacing-*` scale those utilities read
  from; untangling the spacing/width scales is tracked as a follow-up.

  **web**: `ProductModal` now uses `size="lg"` for a more usable editing
  width, lays the three numeric fields (price / vat / min quantity) in a
  3-column grid on ≥sm viewports, and drops dead code: an unused
  `useForm`/`reset` pair that never drove the smartform-backed form, and
  the `<ConfirmDiscardModal>` wiring whose `setConfirmDiscardChanges`
  was never invoked. Also deletes the now-orphaned
  `ConfirmDiscardModal.tsx`.

- Updated dependencies [135e60e]
- Updated dependencies [521eb30]
  - @eventuras/ratio-ui@1.3.0
  - @eventuras/datatable@0.5.20
  - @eventuras/ratio-ui-next@0.1.21
  - @eventuras/smartform@0.3.13

## 3.3.0

### Minor Changes

- d27ed81: feat(web): add Project Code field to event advanced settings

  `EventInfo.ProjectCode` has been round-tripped through the API and
  forwarded to PowerOffice on invoicing, but the field was missing from
  the Next.js admin since the Razor/MVC port (the old
  `EventInfoViewModel` was removed back in Oct 2023 and the input was
  never re-added). Any event created or edited after that had
  `projectCode = null`, and generated PowerOffice invoices had no
  project/accounting code. Adds a `projectCode` TextField to the event
  editor's Advanced tab; existing form wiring (defaultValues +
  updateEvent) carries it through with no other changes.

- d27ed81: feat(web): registration drawer for quick view from admin lists

  Admins can now inspect (and edit) a registration without leaving the
  current list. A new `RegistrationDrawer` fetches the full
  `RegistrationDto` via a `getRegistrationDetail` server action and
  renders the existing `<Registration adminMode />` inside a slide-out
  panel. Wired into both `/admin/registrations` and the
  `/admin/events/[id]` participant list; the drawer footer has a link
  to the full detail page where the BusinessEvents timeline still
  lives. Deletes unused `AdminRegistrationsList.tsx` dead code.

- 75ac0b5: refactor(web): align admin/users with registrations patterns
  - Server-side pagination on `/admin/users` via `?page=` URL param
    (replaces the client-side 10-row window that didn't scale).
  - Server-side search via `?q=` forwarded to the SDK's `Query`
    parameter; debounced input resets `?page=` on a new search.
  - `createUser`, `updateUser`, and `updateUserProfile` run API errors
    through `formatApiError` + `readCorrelationIdFromResponse`, matching
    the registrations actions for operational debugging parity.
  - Pagination input hardened against `NaN` / out-of-range URL values.
  - Adds `common.labels.search` in both locales.

### Patch Changes

- d27ed81: fix(web): silence React 19 script-tag warning in InitTheme

  `InitTheme` renders an inline `<script>` in `<head>` to set
  `data-theme` before hydration (anti-FOUC pattern). React 19's dev
  runtime flags bare `<script>` tags inside components because
  client-rendered scripts don't execute — the warning fires even
  though this one only reaches the client via SSR output and works
  fine. Switches to `next/script` with `strategy="beforeInteractive"`:
  same timing, no warning.
  - @eventuras/event-sdk@3.1.1

## 3.2.0

### Minor Changes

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
  - @eventuras/event-sdk@3.1.0

## 3.1.0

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

### Patch Changes

- a2e6ba0: feat(core): add `formatApiError` under `@eventuras/core/errors`

  Extracts a shared `formatApiError(raw, fallback)` helper that turns SDK
  error payloads into a human-readable string. Handles:
  - Plain string bodies (the SDK falls back to the text body when the
    response isn't JSON).
  - ASP.NET Problem Details (RFC 7807) with `errors: { Field: [msgs] }`
    — surfaces per-field validation feedback.
  - Problem Details `detail` and `title` fields (previously `detail` was
    ignored so callers saw the generic fallback even when the backend
    provided a clear explanation).
  - Legacy shapes with `body.message`, `message`, and `statusText`.

  Replaces the inline copy that landed in `apps/web` for event updates
  and extends the same handling to `updateRegistration` and
  `patchRegistration` server actions so admins see the actual API error
  instead of `"Failed to update registration"`.

- a00eabd: refactor: extract `SiteNavbar` and migrate layouts to compound Navbar API

  Consolidates four duplicated navbar blocks across `(public)`, `(user)`,
  `(admin)`, and `(frontpage)` into a single async server component with
  a `variant` prop (`primary` | `transparent` | `dark`), optional `title`
  override, and internal `UserMenu` wiring. Uses ratio-ui's compound
  `<Navbar.Brand>` + `<Navbar.Content>` slots.

  The frontpage's dark variant now uses ratio-ui's new `overlay` + `glass`
  props to float above the hero image.

  UserMenu translation keys on the frontpage are standardised to the
  `common.labels.*` set already used by the other three layouts. Net
  visible change: the landing-page user menu now reads "Mine kurs"
  instead of "Dine kurs" for consistency.

- Updated dependencies [a2e6ba0]
- Updated dependencies [b5de2d6]
- Updated dependencies [6dbc23a]
  - @eventuras/core@0.2.0
  - @eventuras/ratio-ui@1.2.0
  - @eventuras/event-sdk@3.0.4
  - @eventuras/fides-auth-next@0.1.9
  - @eventuras/datatable@0.5.19
  - @eventuras/ratio-ui-next@0.1.20
  - @eventuras/smartform@0.3.12

## 3.0.8

### Patch Changes

- Updated dependencies [839913f]
- Updated dependencies [0ec59ba]
  - @eventuras/ratio-ui@1.1.1
  - @eventuras/datatable@0.5.18
  - @eventuras/ratio-ui-next@0.1.19
  - @eventuras/smartform@0.3.11

## 3.0.7

### Patch Changes

- Updated dependencies [161ee7b]
  - @eventuras/ratio-ui@1.1.0
  - @eventuras/datatable@0.5.17
  - @eventuras/ratio-ui-next@0.1.18
  - @eventuras/smartform@0.3.10

## 3.0.6

### Patch Changes

- 33ceb8c: `LoginSuccessHandler` cleanup:
  - Wrap the immediate `checkAuth()` call so a rejection logs at error
    level instead of becoming an unhandled promise rejection.
  - Drop the per-page-load debug log when the `?login=success` parameter
    isn't present — the silent path is the common case and the noise
    showed up everywhere when debug filters were on.
  - Use a single `URL` object for both reading and cleaning the query
    parameter.
  - Document why the `hasChecked` ref exists (StrictMode dev double-fire)
    and replace the dated `useSearchParams` comment with the actual
    reason (avoiding a Suspense boundary in the layout).

- Updated dependencies [3543c98]
- Updated dependencies [7d2b896]
- Updated dependencies [fc1f5dc]
  - @eventuras/ratio-ui@1.0.4
  - @eventuras/logger@0.8.0
  - @eventuras/datatable@0.5.16
  - @eventuras/markdown@9.0.4
  - @eventuras/markdown-plugin-happening@4.0.4
  - @eventuras/ratio-ui-next@0.1.17
  - @eventuras/smartform@0.3.9
  - @eventuras/fides-auth-next@0.1.8

## 3.0.5

### Patch Changes

- 7c9fe79: chore: update dependencies
- Updated dependencies [7c9fe79]
  - @eventuras/app-config@0.1.3
  - @eventuras/core-nextjs@0.1.3
  - @eventuras/core@0.1.1
  - @eventuras/datatable@0.5.15
  - @eventuras/event-sdk@3.0.3
  - @eventuras/fides-auth-next@0.1.7
  - @eventuras/logger@0.7.1
  - @eventuras/markdown-plugin-happening@4.0.3
  - @eventuras/markdown@9.0.3
  - @eventuras/ratio-ui-next@0.1.16
  - @eventuras/ratio-ui@1.0.3
  - @eventuras/scribo@0.10.2
  - @eventuras/smartform@0.3.8

## 3.0.4

### Patch Changes

- 7f445e3: Security update: next 16.2.3
  - @eventuras/event-sdk@3.0.2

## 3.0.3

### Patch Changes

- e0b00a9: Minor layout refreshments: subtle border and shadow on default Card, improved category group spacing
- Updated dependencies [e0b00a9]
  - @eventuras/ratio-ui@1.0.2
  - @eventuras/datatable@0.5.14
  - @eventuras/markdown@9.0.2
  - @eventuras/markdown-plugin-happening@4.0.2
  - @eventuras/ratio-ui-next@0.1.15
  - @eventuras/smartform@0.3.7

## 3.0.2

### Patch Changes

- e073558: Rename component exports that shadow built-in globals (Error → ErrorBlock/FieldError, Number → NumberField), remove identical sub-expressions in Link, and fix duplicate CSS properties with missing font fallback
- Updated dependencies [e073558]
- Updated dependencies [4b30339]
  - @eventuras/ratio-ui@1.0.1
  - @eventuras/scribo@0.10.1
  - @eventuras/fides-auth-next@0.1.6
  - @eventuras/datatable@0.5.13
  - @eventuras/markdown@9.0.1
  - @eventuras/markdown-plugin-happening@4.0.1
  - @eventuras/ratio-ui-next@0.1.14
  - @eventuras/smartform@0.3.6

## 3.0.1

### Patch Changes

- Updated dependencies [6e7d2d4]
- Updated dependencies [abaa171]
- Updated dependencies [202f819]
- Updated dependencies [7b0c54c]
  - @eventuras/logger@0.7.0
  - @eventuras/ratio-ui@1.0.0
  - @eventuras/event-sdk@3.0.1
  - @eventuras/fides-auth-next@0.1.5
  - @eventuras/smartform@0.3.5
  - @eventuras/datatable@0.5.12
  - @eventuras/markdown@9.0.0
  - @eventuras/markdown-plugin-happening@4.0.0
  - @eventuras/ratio-ui-next@0.1.13

## 3.0.0

### Major Changes

- 24e71c6: ### v3.0 — Port to API project v3 and event-sdk v3

  #### Identity and user IDs
  - User IDs are now UUIDs (`string`) instead of `number`. Every signature,
    comparison, mapper, and React prop that previously treated `userId` as
    numeric has been updated. Affects registration flows, admin participant
    lists, event editor, and API mappers.
  - `getV3UsersMe` replaced with `getV3Userprofile` (renamed in API v3).

  #### SDK type and export changes
  - `*DtoPageResponseDto` types renamed to `PageResponseDtoOf*` to match the
    regenerated SDK.
  - `RegistrationType` and `RegistrationStatus` are now type-only exports;
    runtime enum-style usage replaced with string literals.
  - Nullable fields now arrive as `string | null` instead of `string | undefined`;
    call sites updated accordingly.
  - `isolatedModules`-safe re-exports (`export type`) where the SDK types flow
    through `lib/eventuras-types.ts`.

  #### Removed fields
  - `order.log` removed — the field is no longer part of the `Order` DTO. The
    admin order actions menu no longer renders log history (superseded by the
    new `BusinessEvents` stream).
  - `externalRegistrationsUrl` form field removed from the event editor. The
    API now hardcodes this to an empty string and ignores any input, so the
    corresponding `TextField` has been dropped.

### Patch Changes

- b1d298f: Add "Other" heading for uncategorized events in category-grouped collections
- Updated dependencies [d5634da]
- Updated dependencies [fb617bd]
- Updated dependencies [d9b5b55]
  - @eventuras/ratio-ui@0.14.1
  - @eventuras/event-sdk@3.0.0
  - @eventuras/datatable@0.5.11
  - @eventuras/markdown@8.1.1
  - @eventuras/markdown-plugin-happening@3.0.1
  - @eventuras/ratio-ui-next@0.1.12
  - @eventuras/smartform@0.3.4
  - @eventuras/toast@0.2.11

## 2.34.0

### Minor Changes

- 8db0d59: Featured event collections with category grouping
  - Frontpage shows featured collections at the top with events grouped by category
  - Collection detail page groups events by category with section headings
  - Fix: EventLookup popover crash (missing triggerRef)
  - Fix: InitTheme script warning (next/script → inline script)
  - Fix: CollectionEditor server-only import error (moved to server action)

### Patch Changes

- Updated dependencies [8db0d59]
  - @eventuras/event-sdk@2.31.0

## 2.33.0

### Minor Changes

- 0d4bc2d: ### Event editor
  - Enable callout plugin on program, practical information, and more information fields
  - Enable callout rendering on public event details page via remarkCallout

## 2.32.1

### Patch Changes

- Updated dependencies [ed973fc]
- Updated dependencies [ed973fc]
- Updated dependencies [ed973fc]
  - @eventuras/scribo@0.10.0
  - @eventuras/markdown@8.1.0

## 2.32.0

### Minor Changes

- e981f9d: ### Event editor
  - Enable schedule plugin in the program field for structured schedule editing

### Patch Changes

- Updated dependencies [e981f9d]
  - @eventuras/scribo@0.9.0

## 2.31.0

### Minor Changes

- bbb9111: ### ratio-ui
  - Add `ActionBar` layout component for grouping page-level actions

  ### Web
  - Add "Preview certificate" button that opens certificate HTML preview in a new tab
  - Refactor event editor tabs to use `ActionBar` for save and certificate actions

- 0e1796e: ### Menu
  - Rounded corners, softer dividers, and stable border on dropdown menu
  - Add `Menu.ThemeToggle` compound component with Sun/Moon icons from lucide-react
  - Export `Sun` and `Moon` icons from ratio-ui

  ### Web
  - Add dark/light theme toggle to user menu
  - Use translated strings for logout label (was hardcoded)
  - Add `lightTheme` / `darkTheme` translation keys (nb-NO, en-US)

### Patch Changes

- e6d002d: ### Fix: Event description 300 character limit validation (#690)
  - Validate markdown length (not plain text) in MarkdownInput, since markdown is what gets stored
  - Block form submission via react-hook-form when description exceeds 300 characters
  - Add `[StringLength(300)]` to API EventFormDto for a clear 400 response instead of 500
  - Migrate scribo eslint config to flat config format

- Updated dependencies [bbb9111]
- Updated dependencies [e6d002d]
- Updated dependencies [0e1796e]
  - @eventuras/ratio-ui@0.14.0
  - @eventuras/scribo@0.8.4
  - @eventuras/datatable@0.5.10
  - @eventuras/markdown@8.0.0
  - @eventuras/markdown-plugin-happening@3.0.0
  - @eventuras/ratio-ui-next@0.1.11
  - @eventuras/smartform@0.3.3
  - @eventuras/toast@0.2.10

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

- Updated dependencies [d752b18]
- Updated dependencies [949d8b6]
- Updated dependencies [0b4b869]
- Updated dependencies [2bdf1aa]
  - @eventuras/event-sdk@2.30.0
  - @eventuras/ratio-ui@0.13.0
  - @eventuras/fides-auth-next@0.1.4
  - @eventuras/datatable@0.5.9
  - @eventuras/markdown@7.0.0
  - @eventuras/markdown-plugin-happening@2.0.0
  - @eventuras/ratio-ui-next@0.1.10
  - @eventuras/smartform@0.3.2
  - @eventuras/toast@0.2.9

## 2.29.0

### Minor Changes

- 10235ad: ### 🧱 Features
  - feat(web): implement PDF certificate proxy (7375ef3) [@eventuras/web]

  ### 🐞 Bug Fixes
  - fix(web): improve error handling in createEvent function (89e8953) [@eventuras/web]

- 867c9f3: ### 🧱 Features
  - feat(web): enhance EconomySection with status grouping (821fc39) [@eventuras/web]

- 21d0d6f: ### 🧱 Features
  - feat(web): add system version endpoint with build info (e6bb28e7) [@eventuras/web]

### Patch Changes

- Updated dependencies [10235ad]
- Updated dependencies [867c9f3]
- Updated dependencies [fce9a48]
- Updated dependencies [cc205db]
- Updated dependencies [cc205db]
- Updated dependencies [21d0d6f]
- Updated dependencies [21d0d6f]
  - @eventuras/event-sdk@2.29.0
  - @eventuras/ratio-ui@0.12.0
  - @eventuras/markdown@6.0.0
  - @eventuras/datatable@0.5.8
  - @eventuras/markdown-plugin-happening@1.0.0
  - @eventuras/ratio-ui-next@0.1.9
  - @eventuras/smartform@0.3.1
  - @eventuras/toast@0.2.8

## 2.28.0

### Minor Changes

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

### Patch Changes

- Updated dependencies [1915b0c]
  - @eventuras/event-sdk@2.28.0

## 2.27.9

### Patch Changes

- Updated dependencies [c32e23c]
- Updated dependencies [c32e23c]
- Updated dependencies [39bd56b]
- Updated dependencies [c32e23c]
- Updated dependencies [c32e23c]
  - @eventuras/datatable@0.5.7
  - @eventuras/ratio-ui@0.11.0
  - @eventuras/smartform@0.3.0
  - @eventuras/markdown@5.0.0
  - @eventuras/ratio-ui-next@0.1.8
  - @eventuras/toast@0.2.7

## 2.27.8

### Patch Changes

- f2b3605: Layout enhancements
- 4a6097f: Enhanced dark mode support across UI components.
- b44822c: Upgrade dependencies across monorepo

  This update brings the latest stability improvements and bug fixes from upstream dependencies.

- Updated dependencies [4a6097f]
  - @eventuras/ratio-ui@0.10.1
  - @eventuras/scribo@0.8.3
  - @eventuras/datatable@0.5.6
  - @eventuras/markdown@4.0.1
  - @eventuras/ratio-ui-next@0.1.7
  - @eventuras/smartform@0.2.6
  - @eventuras/toast@0.2.6

## 2.27.7

### Patch Changes

- ### 🧱 Features

  **ratio-ui:**
  - Add new `AutoComplete` component with async loading and client-side filtering capabilities
  - Add new `SearchField` component for search inputs
  - Add new `ListBox` component for accessible list selection
  - Add new `TextField` component as complete form field with label, description, and error handling

  **smartform:**
  - Export new `TextField` component for react-hook-form integration
  - Refactor `Input` component to be a lightweight primitive
  - Update `NumberInput` to use `Label` component instead of `InputLabel`

  **web:**
  - Update multiple admin forms to use new AutoComplete component
  - Migrate forms from Input to TextField where appropriate

  ### 🐞 Bug Fixes

  **ratio-ui:**
  - Enhance AutoComplete with improved selected label handling and filtering logic

  ### ♻️ Refactoring

  **ratio-ui:**
  - Replace Input component with TextField for better separation of concerns
  - Rename `InputLabel` to `Label` for consistency

- Updated dependencies
  - @eventuras/ratio-ui@0.10.0
  - @eventuras/smartform@0.2.5
  - @eventuras/datatable@0.5.5
  - @eventuras/markdown@4.0.0
  - @eventuras/ratio-ui-next@0.1.6
  - @eventuras/toast@0.2.5

## 2.27.6

### Patch Changes

- ### 🧱 Features

  **ratio-ui:**
  - Add new `AutoComplete` component with async loading and client-side filtering capabilities
  - Add new `SearchField` component for search inputs
  - Add new `ListBox` component for accessible list selection
  - Add new `TextField` component as complete form field with label, description, and error handling

  **smartform:**
  - Export new `TextField` component for react-hook-form integration
  - Refactor `Input` component to be a lightweight primitive
  - Update `NumberInput` to use `Label` component instead of `InputLabel`

  **web:**
  - Update multiple admin forms to use new AutoComplete component
  - Migrate forms from Input to TextField where appropriate

  ### 🐞 Bug Fixes

  **ratio-ui:**
  - Enhance AutoComplete with improved selected label handling and filtering logic

  ### ♻️ Refactoring

  **ratio-ui:**
  - Replace Input component with TextField for better separation of concerns
  - Rename `InputLabel` to `Label` for consistency

- Updated dependencies
- Updated dependencies
- Updated dependencies
  - @eventuras/ratio-ui@0.9.0
  - @eventuras/smartform@0.2.4
  - @eventuras/logger@0.6.0
  - @eventuras/datatable@0.5.4
  - @eventuras/markdown@3.0.0
  - @eventuras/ratio-ui-next@0.1.5
  - @eventuras/toast@0.2.4
  - @eventuras/fides-auth-next@0.1.3

## 2.27.5

### Patch Changes

- chore: update deps
- Updated dependencies
  - @eventuras/ratio-ui-next@0.1.4
  - @eventuras/core-nextjs@0.1.2
  - @eventuras/app-config@0.1.2
  - @eventuras/event-sdk@2.27.5
  - @eventuras/markdown@2.0.2
  - @eventuras/ratio-ui@0.8.2
  - @eventuras/scribo@0.8.2
  - @eventuras/datatable@0.5.3
  - @eventuras/smartform@0.2.3
  - @eventuras/toast@0.2.3

## 2.27.4

### Patch Changes

- chore: update dependencies across frontend packages
- Updated dependencies
  - @eventuras/fides-auth-next@0.1.2
  - @eventuras/ratio-ui-next@0.1.3
  - @eventuras/core-nextjs@0.1.1
  - @eventuras/app-config@0.1.1
  - @eventuras/datatable@0.5.2
  - @eventuras/markdown@2.0.1
  - @eventuras/ratio-ui@0.8.1
  - @eventuras/scribo@0.8.1
  - @eventuras/smartform@0.2.2
  - @eventuras/toast@0.2.2

## 2.27.3

### Patch Changes

- ### 🧹 Maintenance
  - chore(web): add reverse sorting to pastEvents (16569e5) [@eventuras/web]

## 2.27.1

- Sync release versions across packages api, web, event-sdk

## 0.9.0

### Minor Changes

- ### 🧱 Features
  - feat(web): enhance event product management UI and localization (c145d7e) [@eventuras/web]
  - chore(web): upgrade packages

  ### 🐞 Bug Fixes
  - fix(web): ensure correct type casting for form submission in CollectionCreator (8d2238b) [@eventuras/web]

## 0.8.0

### Minor Changes

- ### 🧱 Features
  - feat(web): add download and send functionality for certificates (7d4c84b) [@eventuras/web]

### Patch Changes

- Updated dependencies
  - @eventuras/ratio-ui@0.8.0
  - @eventuras/datatable@0.5.1
  - @eventuras/markdown@2.0.0
  - @eventuras/ratio-ui-next@0.1.2
  - @eventuras/smartform@0.2.1
  - @eventuras/toast@0.2.1

## 0.7.0

### Minor Changes

### 🧱 Features

- feat(web): enable external links in description (5c29023) [@eventuras/web]
- feat(web): add notifications feature with history and details view (70ff927) [@eventuras/web]
- feat(web): add FinishRegistrationButton component for updating registration status (de6fe79) [@eventuras/web]
- feat(web): enhance registration and event components with new features and improved UI (ef22b64) [@eventuras/web]
- feat(web): add FreeRegistration property to Registration model and update related DTOs (e245a26) [@eventuras/web]
- feat(web): add Economy tab and reusable Table component (6e4c450) [@eventuras/web]
- feat(web): enhance AdminPage layout with ButtonGroup and improved spacing (c4a964e) [@eventuras/web]
- feat(web): enhance Markdown support in event editor and public pages (19322bc) [@eventuras/web]
- feat(web-e2e): integrate gmail client (914e18c) [@eventuras/web]
- feat(web): new event admin gui (1bbb1c1) [@eventuras/web]
- feat(web): add expandable rows and user details in participant list (0a4f8d4) [@eventuras/web]
- feat(web): enhance event management interface (9379b4b) [@eventuras/web]
- feat(web): integrate event editor into main page (e8bb5ac) [@eventuras/web]
- feat(web): auto save events on admin (c7aa0a4) [@eventuras/web]
- feat(web): return to last page after re login (0066988) [@eventuras/web]
- feat(web): require event-sdk client wrapper (06a03db) [@eventuras/web]
- feat(web): patch registrations (24edf15) [@eventuras/web]
- feat(web): use reworked auth library (8d55c61) [@eventuras/web]
- feat(web): add and integrate public client (8653ed3) [@eventuras/web]
- feat(web): reworked eventflow with stepper (a2e5fd5) [@eventuras/web]
- feat(web,ratio-ui): implement error handling components and overlays for better user feedback (b18c222) [@eventuras/web]
- feat(web): better error handling on event detail page (caaf499) [@eventuras/web]
- feat(web,event-sdk): await sdk-config (945510c) [@eventuras/web]

### 🐞 Bug Fixes

- fix(web): fix participant status filters and preserve user data (256e107) [@eventuras/web]
- fix(web): fix Excel export functionality for event registrations (cee9c94) [@eventuras/web]
- fix(web): add searchParams handling and pagination to AdminPage (9818d2b) [@eventuras/web]
- fix(web): correct destructuring of searchParams in AdminPage component (ae5fd28) [@eventuras/web]
- fix(web): improve organization ID validation and provide default value (663a4bc) [@eventuras/web]
- fix(web): validate organization ID at runtime and improve error handling (ab10b27) [@eventuras/web]
- fix(web): event management components (4dc66b9) [@eventuras/web]
- fix(web): fix order actions (ae64c64) [@eventuras/web]
- fix(web): save markdown fields again (2ec9242) [@eventuras/web]
- fix(web): use process.env during build (097721d) [@eventuras/web]
- fix(web): import scribo css (ac63dfc) [@eventuras/web]
- fix(web): change import to type for OAuthConfig in oauthConfig.ts (3f83242) [@eventuras/web]
- fix(web): configure client (61772ae) [@eventuras/web]
- fix(web): ensure organization ID is always defined in createSDK (2fa02cd) [@eventuras/web]
- fix(web): update app configuration (18534a9) [@eventuras/web]
- fix(web): add build step for dependencies in CI workflow (ea4246e) [@eventuras/web]
- fix(web): ensure deps are built before web (abf127b) [@eventuras/web]
- fix(web): ensure deps are built correctly (bb610e2) [@eventuras/web]

### ♻️ Refactoring

- refactor(web): prepare removal of messagelog (7a6a4d2) [@eventuras/web]
- refactor(web): add admin role check to layout page (61c1cc8) [@eventuras/web]
- refactor(web): improve lazy configuration of api client (d3fbd5d) [@eventuras/web]
- refactor(web): update UserLookup component (089e08c) [@eventuras/web]
- refactor(web): refactor notificatior logic (d568eb9) [@eventuras/web]
- refactor(web): refactor eventparticipantlist (7ba1d6f) [@eventuras/web]
- refactor(web): use nextjs page groups (a467a9c) [@eventuras/web]
- refactor(web): use more event-sdk (bc9954c) [@eventuras/web]
- refactor(web): use debug for api forwarder (74a06dc) [@eventuras/web]
- refactor(web-e2e): change from logger to debug (f11eae9) [@eventuras/web]
- refactor(web): use new logger (0f41301) [@eventuras/web]
- refactor(web-e2e): change logger imports (711774e) [@eventuras/web]
- refactor(web,ratio-ui): streamline imports and enhance type definitions across components (9a64a93) [@eventuras/web]

### 🧹 Maintenance

- chore(web,historia): upgrade next js to v16 (0d5a7a8) [@eventuras/web]
- chore(web-e2e): some minor fixes (265e53e) [@eventuras/web]
- chore(web): upgrade all packages (4fdc2ad) [@eventuras/web]
- chore(web): remove NEXT_PUBLIC_API_VERSION (491e6e5) [@eventuras/web]
- chore(web): update sdk (b3f9b70) [@eventuras/web]
- chore(web): enhance user search functionality with logging and error handling (ffb876d) [@eventuras/web]
- chore(web): enhance event handling and user experience with improved error messages and UI updates (61e59f6) [@eventuras/web]
- chore(web): selfconfiguring api client (ef73645) [@eventuras/web]
- chore(web): remove old sdk (92f7499) [@eventuras/web]
- chore(web): enforce dynamic rendering for admin and user routes (8f46c3c) [@eventuras/web]
- chore(web): used named imports from ratio-uo (a9d2d4d) [@eventuras/web]
- chore(web): remove Wrapper component and replace with direct layout usage (473e5ca) [@eventuras/web]
- chore(web): update to use new sdk (7655631) [@eventuras/web]
- chore(web): just cleaning (b3ca142) [@eventuras/web]
- chore(web): using new event-sdk (f224f0b) [@eventuras/web]
- chore(web): use new sdk (97a8c9e) [@eventuras/web]
- chore(web): use orgid typed (e7f81d1) [@eventuras/web]
- chore(web): use app-config (2dd6f2e) [@eventuras/web]
- chore(web): remove pino-pretty support (40ff813) [@eventuras/web]
- chore(web): enhance logging (068b40d) [@eventuras/web]
- chore(web): clean up deps linking (95da0d8) [@eventuras/web]
- chore(convertoapi,docsite,web,markdown,scribo,sdk): upgrade deps (b2de638) [@eventuras/web]

### Patch Changes

- Updated dependencies
- Updated dependencies
- Updated dependencies
- Updated dependencies
- Updated dependencies
- Updated dependencies
- Updated dependencies
- Updated dependencies
- Updated dependencies
  - @eventuras/event-sdk@0.6.0
  - @eventuras/logger@0.5.0
  - @eventuras/smartform@0.2.0
  - @eventuras/scribo@0.8.0
  - @eventuras/datatable@0.5.0
  - @eventuras/toast@0.2.0
  - @eventuras/markdown@1.0.0
  - @eventuras/ratio-ui@0.7.0
  - @eventuras/fides-auth-next@0.1.1
  - @eventuras/app-config@0.1.0
  - @eventuras/core@0.1.0
  - @eventuras/core-nextjs@0.1.0
  - @eventuras/ratio-ui-next@0.1.1

## 0.6.1

### Patch Changes

- - chore(convertoapi,docsite,web,markdown,scribo,sdk): upgrade deps (51e931b) [@eventuras/web]
- Updated dependencies
- Updated dependencies
- Updated dependencies
  - @eventuras/markdown@5.0.1
  - @eventuras/scribo@0.7.1
  - @eventuras/sdk@0.13.1

## 0.6.0

### Minor Changes

- ## Initial history (pre-Changesets)
  - chore(web): remove Storybook and unused assets (4f8dec0)
  - fix(web): reads locale from env again (9089f8b)
  - chore(web): npm packages (5fd97b0)
  - fix(web): fixes error in productmodal (20dcd3f)
  - feat(web): xstate machine for notifications (3ecfaf1)
  - chore(web): upgrade to react 19 and next 15 (9b6aa22)
  - feat(web): add button to email certificate (20b2b2b)
  - fix(web): add rollup dependencies (c0a9264)
  - chore(web): chore upgrades (abfa40b)
  - test(web): update tab id (23700e1)
  - feat(web): add ui for download participant list in excel (a3d3115)
  - feat(web): add collection-editor (d890b34)
  - feat(web): view event collections (43d92e3)
  - chore(web): upgrade npm packages (7b1bec7)
