---
'@eventuras/web': patch
---

Sending an invoice to the accounting system now shows a spinner on the button and blocks a second click until the answer comes back, so a slow PowerOffice can no longer lead to a double invoice. The invoicing wizard and the order invoice drawer also show a spinner while they load orders and look up the customer.
