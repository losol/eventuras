---
"@eventuras/api": minor
"@eventuras/event-sdk": minor
---

Sort and search the admin order and registration lists. `GET /v3/orders` and `GET /v3/registrations` take `Descending` (default `true`, newest first) and `Search` (order or registration id, names, emails and event title, case-insensitive, max 100 characters). Orders now default to newest first (they used to come oldest first) and also accept `Statuses[]` next to `Status`. Registrations without a registration time now come last.
