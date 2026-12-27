# Web feature: End session

**Legacy route:** `Login\EndSession.aspx`.

## Observed behavior

Clears the logged character and hacking theme, then redirects to the home page.

## Dependencies

- The character session, its cookie, and `DELETE /api/v1/device/character-session` of [SPEC-43](../../SPEC-43-network-sign-in.md).

## Decisions

Approved with the user on 2026-12-17:

- **Button.** **Sign out** (Italian: **Esci**), on the right of the network's bar, on the character home and every later page of a signed-in character. It asks for no confirmation.
- **After signing out**, the same network's sign-in screen opens in place of the page and says "You have signed out." ("Hai effettuato la disconnessione.")
- **Shared devices.** The character's content is hidden as soon as the button is clicked. If signing out fails, it stays hidden, and the page says "Sign-out failed. You are still signed in." ("Disconnessione non riuscita. L'accesso è ancora attivo.") with **Retry**. Until a retry succeeds, the session lasts as SPEC-43 says, because the page cannot delete its cookie.
- **Coming back.** A page the browser restores from memory, and a tab that becomes visible again, ask the server for the session again. Without one they go to sign-in. A restored page shows nothing until the answer; a visible tab keeps its content meanwhile, and when the server cannot be reached.
- **Signed in to another network.** When the device's character is signed in to another network, for example in another tab, the home of the first network opens the home of that network, at once or on coming back, and the session stays (approved in review on 2026-12-17).
- **Another character on the same network.** A failed sign-out and typed text belong to the session they happened in. When the page finds a new session on the same network, it shows that character's content from the start (review, 2026-12-17).
- **API.** The session resource offers the existing `end-character-session` action, and the session's id, which is not its token. Signing out ends the sessions of this device only, and is recorded as `SignedOut`, like opening a sign-in screen.
- **Breach context.** None exists before Phase G. A breach from the sign-in screen belongs to a **hacking session**, which is no character session and has **Leave** instead of **Sign out** ([SPEC-68](../../SPEC-68-network-breach.md)). A remote breach belongs to the character session and ends with it ([SPEC-50](../../SPEC-50-remote-hacking-bridges.md)) (settled on 2026-12-26).

## Acceptance criteria

- Logout invalidates the server-side authenticated session, character context, breach context, and any sensitive client session tokens.
- The browser is redirected to a safe configured landing/sign-in page and protected back-navigation cannot restore authenticated content.
- Logout is idempotent and succeeds even if the session has already expired.
- The application distinguishes application logout from other characters' sessions and does not clear unrelated game data.

## Verification

- API tests verify that the session resource offers the action, and that signing out ends the session, clears its cookie, succeeds without a session or with an expired one, and leaves another device's session alone.
- Web client tests cover the button, the message after signing out, hiding the content, a failure and its retry, coming back to a restored page or a visible tab, a session on another network, a new session on the same network, and English and Italian texts.
