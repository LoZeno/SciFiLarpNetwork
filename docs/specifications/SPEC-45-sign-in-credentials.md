# SPEC-45: Sign-in credentials

## Purpose and scope

Webcams fail, and mood lighting at a venue makes QR scanning unreliable. Some players also prefer not to rely on a scanner. This specification lets a character create a username and password with its access code ([SPEC-44](SPEC-44-network-access-cards.md)), and then sign in with them on the network sign-in screen ([SPEC-43](SPEC-43-network-sign-in.md)).

It replaces [WEBFORM-03](legacy-features/webforms/WEBFORM-03-membership-login.md) and [WEBFORM-04](legacy-features/webforms/WEBFORM-04-registration.md), and retires [WEBFORM-01](legacy-features/webforms/WEBFORM-01-change-password.md) and [WEBFORM-02](legacy-features/webforms/WEBFORM-02-password-changed.md): creating credentials again replaces the password, so a separate change-password page is not needed.

Requested by the user on 2026-12-06, during the backlog grooming after Phase D.

## Dependencies

- The network sign-in screen and rules of [SPEC-43](SPEC-43-network-sign-in.md), and the device check of [SPEC-41](SPEC-41-device-registration.md).
- Access codes of [SPEC-44](SPEC-44-network-access-cards.md), and QR capture of [CROSSCUT-01](CROSSCUT-01-qr-capture.md).
- Characters and the Characters screen of [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md).
- The password hashing of [SPEC-25](SPEC-25-administrator-authentication-authorization.md).

## Product model

Approved with the user on 2026-12-06.

### Credentials

- Credentials belong to a character, not to a player. A character has at most one username and password.
- Usernames are required, are 3–32 characters after trimming, and are unique among all characters' credentials (case- and Unicode-normalization–insensitive).
- Passwords are 8–128 characters and are typed twice. They are stored only as a salted verifier through the same maintained .NET implementation as administrator passwords, and never appear in event payloads, logs, URLs, or API representations.
- The same credentials work on every network the character may use under [SPEC-43](SPEC-43-network-sign-in.md), now and after its networks change. They give no access beyond those rules: a character not registered for the current game day cannot sign in with them either.

### Creating credentials

- Every network sign-in screen has a **Create sign-in credentials** link (Italian: **Crea credenziali di accesso**).
- The screen asks for the access code, by scanning the access card's QR code or typing the printed code, then a username and the password twice. The character's public QR identifier is never accepted as proof of identity.
- The access code must be valid for the current game day under the SPEC-44 rules.
- Creating credentials for a character that already has them replaces both its username and its password. This is how a forgotten password is recovered.
- On success, the character is signed in to the network of the screen it came from, when the SPEC-43 rules allow it; otherwise the screen confirms that the credentials were saved and shows the SPEC-43 refusal.
- Creating credentials is recorded as an event-sourced change of the character, without the password or its verifier.

### Signing in

- The SPEC-43 sign-in screen accepts a username and password as well as the access card. The SPEC-43 rules and refusals apply unchanged; a wrong username or password gives the "credentials are not recognised" reason.

### Management application

- The Characters screen shows the character's username, when it has one.
- Administrators can **Remove credentials** after a confirmation, for example when a login was stolen. The character can then create new credentials with a valid access code. Readers see the username only.

## Acceptance criteria

- A character with a valid access code can create credentials on any registered device, by scanning or typing the code, and is signed in when SPEC-43 allows it.
- Creating credentials again replaces the username and password; the old ones stop working at once.
- Username and password rules are enforced, and usernames are unique.
- Username and password sign-in follows every SPEC-43 rule and refusal.
- Administrators can see a character's username and remove its credentials; readers can only see the username.
- No password, verifier, or access code appears in events, logs, URLs, or API responses.
- Every change is an authorized, validated, auditable event-sourced command with optimistic concurrency; a lost race returns 409 `errors.concurrentChange`.
- Invalid or expired access codes, a username already used, mismatched passwords, and persistence failures have clear English and Italian messages.

## Verification

- xUnit tests cover the username and password rules, uniqueness, replacement of earlier credentials, the access-code check, password hashing, the SPEC-43 rules applied to password sign-in, and that no secret reaches an event payload.
- API tests verify creating credentials, replacing them, signing in with them, each refusal, removing credentials by administrators only, and that no secret appears in responses.
- Web client tests cover the link from the sign-in screen, scanning and typing the access code, the form and its errors, the signed-in result, and English and Italian texts.
- Management-client tests cover the username on the Characters screen, **Remove credentials** with its confirmation, and the reader view.
