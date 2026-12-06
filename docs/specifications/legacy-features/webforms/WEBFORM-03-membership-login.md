# Web feature: Membership login

> **Replaced by [SPEC-43 Network sign-in](../../SPEC-43-network-sign-in.md) and [SPEC-45 Sign-in credentials](../../SPEC-45-sign-in-credentials.md) on 2026-12-06.** This page is kept as a record of the legacy behaviour; its acceptance criteria no longer apply.

**Legacy route:** `Account\Login.aspx`.

## Observed behavior

Hosts the standard ASP.NET membership login control and links to registration while preserving a return URL.

## Acceptance criteria

- Users can authenticate through the configured supported identity flow and receive a session with least-privilege access.
- A return destination is accepted only when it is a safe local destination; failed authentication gives a generic, accessible error.
- The page links to registration and returns users to their intended page after successful authentication when safe to do so.
- Session renewal, logout, expiration, and credential-reset behaviors are documented and consistent across clients.
