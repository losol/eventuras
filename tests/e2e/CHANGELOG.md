# web-e2e

## 0.2.42

### Patch Changes

- Updated dependencies [840f74d]
- Updated dependencies [9e6ef27]
  - @eventuras/event-sdk@4.0.0

## 0.2.41

### Patch Changes

- Updated dependencies [d8cb308]
  - @eventuras/event-sdk@3.13.1

## 0.2.40

### Patch Changes

- Updated dependencies [f80d7cb]
- Updated dependencies [b518e5a]
- Updated dependencies [ff72e7b]
  - @eventuras/event-sdk@3.13.0

## 0.2.39

### Patch Changes

- Updated dependencies [1651875]
- Updated dependencies [88ea826]
- Updated dependencies [76f4b99]
- Updated dependencies [0aff828]
- Updated dependencies [7900fd4]
- Updated dependencies [bf46632]
  - @eventuras/event-sdk@3.12.0

## 0.2.38

### Patch Changes

- @eventuras/event-sdk@3.11.1

## 0.2.37

### Patch Changes

- Updated dependencies [85ae9e0]
- Updated dependencies [8d6f9c4]
- Updated dependencies [c378480]
  - @eventuras/event-sdk@3.11.0

## 0.2.36

### Patch Changes

- 924531f: Move to `@eventuras/fides-auth` 1.0 (beta). Everyone logs in again once after the deploy, since 1.0 doesn't read 0.x sessions; roll out all replicas at once. The proxy now refreshes the session before a page, action or route renders, so pages no longer refresh tokens themselves. The browser asks the new `/api/auth/session` endpoint, which replaces `/api/auth/status`. The e2e helpers read the access token with fides-auth itself instead of decrypting the cookie.

## 0.2.35

### Patch Changes

- Updated dependencies [9f405f6]
- Updated dependencies [45966c0]
  - @eventuras/event-sdk@3.10.0

## 0.2.34

### Patch Changes

- @eventuras/event-sdk@3.9.2

## 0.2.33

### Patch Changes

- @eventuras/event-sdk@3.9.1

## 0.2.32

### Patch Changes

- Updated dependencies [6bbfc26]
  - @eventuras/event-sdk@3.9.0

## 0.2.31

### Patch Changes

- Updated dependencies [eedea68]
- Updated dependencies [b5fc153]
- Updated dependencies [aa8e7d9]
- Updated dependencies [70783cf]
  - @eventuras/event-sdk@3.8.0

## 0.2.30

### Patch Changes

- Updated dependencies [c575450]
  - @eventuras/google-api@0.2.4
  - @eventuras/event-sdk@3.7.1

## 0.2.29

### Patch Changes

- 5e57d01: The org-admin persona is optional again. It was required when the Playwright config loaded, so every environment running the suite without `E2E_ORGADMIN_EMAIL` failed before a single test ran — including the image smoke test, which turned main's end-to-end build red, and the staging run, whose realm does not seed that account at all.
  
  Only the development realm seeds `orgadmin@example.com`, so the persona is now used where it exists and skipped where it does not: its login setup, its org grant and the three specs that pin it all skip with a stated reason when the variable is unset. With the variable, as the AppHost writes it, they run as before.
- Updated dependencies [671dfdf]
  - @eventuras/event-sdk@3.7.0

## 0.2.28

### Patch Changes

- Updated dependencies [ca7342d]
  - @eventuras/event-sdk@3.6.0

## 0.2.27

### Patch Changes

- Updated dependencies [b6d0398]
  - @eventuras/event-sdk@3.5.0

## 0.2.26

### Patch Changes

- Updated dependencies [ac930f2]
- Updated dependencies [b6ee437]
  - @eventuras/event-sdk@3.4.0

## 0.2.25

### Patch Changes

- @eventuras/event-sdk@3.3.5

## 0.2.24

### Patch Changes

- 0d1b4d4: Read the access token from the split `session_at` cookie in the API test helpers — fides-auth 0.7.0 no longer stores it in the main `session` cookie, which broke every authenticated API spec with "No access token found". The legacy single-cookie format still works as a fallback.

## 0.2.23

### Patch Changes

- 6ba47b5: Declare `@eventuras/typescript-config` and `@eventuras/eslint-config` as devDependencies — the configs extended them while the workspace copies existed, and the implicit resolution broke when the packages moved to npm (origo)
- Updated dependencies [4da06c8]
  - @eventuras/event-sdk@3.3.4
  - @eventuras/google-api@0.2.3

## 0.2.22

### Patch Changes

- Updated dependencies [44151f4]
  - @eventuras/event-sdk@3.3.3

## 0.2.21

### Patch Changes

- @eventuras/event-sdk@3.3.2

## 0.2.20

### Patch Changes

- @eventuras/event-sdk@3.3.1

## 0.2.19

### Patch Changes

- Updated dependencies [b0f301b]
  - @eventuras/event-sdk@3.3.0

## 0.2.18

### Patch Changes

- Updated dependencies [7bcf252]
- Updated dependencies [a562894]
  - @eventuras/fides-auth@0.9.0
  - @eventuras/event-sdk@3.2.0

## 0.2.17

### Patch Changes

- @eventuras/event-sdk@3.1.3

## 0.2.16

### Patch Changes

- Updated dependencies [2fed638]
  - @eventuras/fides-auth@0.8.0

## 0.2.15

### Patch Changes

- @eventuras/event-sdk@3.1.2

## 0.2.14

### Patch Changes

- Updated dependencies [3796814]
  - @eventuras/fides-auth@0.7.1

## 0.2.13

### Patch Changes

- Updated dependencies [22c3761]
- Updated dependencies [a29b507]
  - @eventuras/fides-auth@0.7.0
  - @eventuras/logger@0.8.1
  - @eventuras/google-api@0.2.2

## 0.2.12

### Patch Changes

- Updated dependencies [7caaea2]
  - @eventuras/fides-auth@0.6.0

## 0.2.11

### Patch Changes

- @eventuras/event-sdk@3.1.1

## 0.2.10

### Patch Changes

- Updated dependencies [e5b6622]
- Updated dependencies [f9b1373]
  - @eventuras/event-sdk@3.1.0

## 0.2.9

### Patch Changes

- Updated dependencies [0783155]
  - @eventuras/fides-auth@0.5.0
  - @eventuras/event-sdk@3.0.4

## 0.2.8

### Patch Changes

- Updated dependencies [ea5bb15]
- Updated dependencies [7d2b896]
- Updated dependencies [fc1f5dc]
  - @eventuras/fides-auth@0.4.0
  - @eventuras/logger@0.8.0

## 0.2.7

### Patch Changes

- 7c9fe79: chore: update dependencies
- Updated dependencies [7c9fe79]
  - @eventuras/event-sdk@3.0.3
  - @eventuras/fides-auth@0.3.1
  - @eventuras/google-api@0.2.2
  - @eventuras/logger@0.7.1

## 0.2.6

### Patch Changes

- @eventuras/event-sdk@3.0.2

## 0.2.5

### Patch Changes

- Updated dependencies [6e7d2d4]
  - @eventuras/logger@0.7.0
  - @eventuras/event-sdk@3.0.1

## 0.2.4

### Patch Changes

- Updated dependencies [fb617bd]
- Updated dependencies [d9b5b55]
  - @eventuras/event-sdk@3.0.0

## 0.2.3

### Patch Changes

- Updated dependencies [8db0d59]
  - @eventuras/event-sdk@2.31.0

## 0.2.2

### Patch Changes

- Updated dependencies [d752b18]
- Updated dependencies [d752b18]
- Updated dependencies [949d8b6]
- Updated dependencies [2bdf1aa]
  - @eventuras/fides-auth@0.3.0
  - @eventuras/event-sdk@2.30.0

## 0.2.1

### Patch Changes

- Updated dependencies [10235ad]
- Updated dependencies [867c9f3]
- Updated dependencies [21d0d6f]
  - @eventuras/event-sdk@2.29.0

## 0.1.6

### Patch Changes

- Updated dependencies [1915b0c]
  - @eventuras/event-sdk@2.28.0

## 0.1.5

### Patch Changes

- Updated dependencies
  - @eventuras/logger@0.6.0
  - @eventuras/fides-auth@0.2.1

## 0.1.4

### Patch Changes

- Updated dependencies
  - @eventuras/event-sdk@2.27.5
  - @eventuras/google-api@0.2.1

## 0.1.3

### Patch Changes

- Updated dependencies
  - @eventuras/google-api@0.2.1

## 0.1.2

### Patch Changes

- Updated dependencies [7cbfcd4]
  - @eventuras/event-sdk@0.6.1

## 0.1.1

### Patch Changes

- Updated dependencies
- Updated dependencies
- Updated dependencies
- Updated dependencies
- Updated dependencies
  - @eventuras/event-sdk@0.6.0
  - @eventuras/logger@0.5.0
  - @eventuras/fides-auth@0.2.0
  - @eventuras/google-api@0.2.0
