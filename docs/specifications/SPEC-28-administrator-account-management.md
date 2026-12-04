# SPEC-28: Administrator account management

## Purpose and scope

Give administrators a management-client screen for the administrator accounts that [SPEC-25](SPEC-25-administrator-authentication-authorization.md) already provides in the backend: list accounts, create an account, and change an account's role. Today these work only through the API (`api/v1/admin/accounts`); the [management app guide](../architecture/avalonia-management-app.md) lists account creation and role editing as not yet provided.

This scope covers administrator accounts only. It is not player registration, Character identity, or in-game network accounts. Bootstrap and recovery stay operator procedures as defined in SPEC-25 and the [administrator guide](../architecture/administrator-authentication.md).

## Acceptance criteria

- Readers and administrators can open an **Administrator accounts** entry from the advertised navigation and see each account's user name, role, and creation time.
- Only administrators can create accounts and change roles. The screen follows the advertised actions, so readers see no change commands; the server still authorizes every request.
- Creating an account asks for a user name, a password, and a role, and applies the SPEC-25 credential rules. Passwords are never shown again, logged, or kept by the client after the request.
- Changing a role asks for confirmation. The last administrator cannot be demoted, and the screen explains why.
- Errors are shown clearly in English and Italian: invalid input, a name already used, the last administrator, an actor who is no longer an administrator, a lost race, and persistence failures.
- **Lost-race contract change (deferred from MANAGER-11, PR #8).** Account creation and role changes currently return 409 `errors.staleVersion` when another administrator command committed first (`AdministratorOperationResult.ConcurrentChange`). Change this to 409 `errors.concurrentChange`, the code the skill catalog uses for the same situation, so one code always means "another command saved shared data at the same time; nothing was saved; save again". The screen then keeps the user's input and offers to save again, as the skill dialog does. Update `docs/architecture/siren-api-profile.md`, the API tests, and `AdministratorConcurrencyTests` to match.

## Approved build choices

Approved by the user on 2026-12-04.

| # | Area | Decision |
|--:|---|---|
| 1 | Navigation | The existing navigation link to `api/v1/admin/accounts` also carries `urn:scifilarnetwork:rels:administrator-accounts`, so the management app opens the **Administrator accounts** screen. |
| 2 | List API | The directory lists each account as a sub-entity with its own `self` link, in place of the `administrators` properties array. |
| 3 | Screen | One list with user name, role (Reader or Administrator), and creation time in local time, in name order, without search. Buttons: **New account**, and **Make administrator** or **Make reader** for the selected account. |
| 4 | Create dialog | User name, password, confirm password, and role (Reader by default). Matching passwords are checked only in the client. |
| 5 | Password | The password fields are cleared after every request, whether it succeeds or fails. After a lost race the user name and role stay, and the message asks for the password again. |
| 6 | Role change | The button switches to the other role after a confirmation. After a lost race the message says so; one click and the confirmation save again. |
| 7 | Last administrator | The client disables **Make reader** for the only administrator and shows why. The server still refuses with 409 `errors.lastAdministrator`. |
| 8 | Error codes | New `errors.invalidUserName`, `errors.invalidPassword`, `errors.invalidRole` (400) and `errors.lastAdministrator` (409); reused `errors.nameAlreadyUsed` and `errors.concurrentChange` (409); 403 `errors.forbidden` stays for an actor who lost the administrator role. |
| 9 | Lost administrator role | On 403 the screen says the user is no longer an administrator and reloads, so the change commands disappear. |
| 10 | Self-demotion | Allowed while another administrator exists; the screen then reloads into the reader view. |
| 11 | Backend structure | The outcome-to-error mapping moves to a static `AdministratorErrors` class with Host tests; HTTP race tests use the existing test clock barrier. |
| 12 | Documentation | Update `siren-api-profile.md`, `administrator-authentication.md`, and `avalonia-management-app.md`. |

## Verification

- Management-client tests cover listing, the reader view without actions, account creation, role change with confirmation, the last-administrator refusal, and every error message above, including the lost-race message that keeps the user's input.
- API tests verify that a lost race on account creation and on role change returns 409 `errors.concurrentChange`, and that a real loss of the administrator role still returns 403 `errors.forbidden`.
- Maintain localization, offline behavior, and the repository's coverage requirements.
