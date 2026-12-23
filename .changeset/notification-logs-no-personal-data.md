---
"@eventuras/api": patch
---

Keep SMS text, e-mail subjects, phone numbers and e-mail addresses out of notification logs. The send endpoints, the Twilio sender and the mock senders now log recipient counts, organization ids and message ids only, and a failed SMS no longer puts the phone number in the error stored on the recipient.
