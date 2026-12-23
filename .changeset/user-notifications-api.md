---
"@eventuras/api": minor
"@eventuras/event-sdk": minor
---

Admins can send an e-mail or SMS to one user with `userId` on `POST /v3/notifications/email` and `/sms`. The API looks up the user's address, checks that the user belongs to the selected organization, and records a business event on the user. `GET /v3/users/{id}/notifications` lists what was sent to the user in the organization, and `GET /v3/notifications/capabilities` tells whether e-mail and SMS are set up.
