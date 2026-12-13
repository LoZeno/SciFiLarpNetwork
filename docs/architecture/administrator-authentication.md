# Local administrator authentication

Administrator accounts are local application identities, separate from Player, Character, and in-game network identities. No account is created by default, and there is no public bootstrap or recovery endpoint. Protect access to the backend host, its interactive console, and its PostgreSQL credentials: a trusted operator with that access can bootstrap or recover an account. Normal authentication and authorization require no external identity provider or internet access.

## First administrator

Start PostgreSQL and configure the backend connection for the intended environment. From an interactive terminal on the backend host, run the bootstrap command once. For the local Compose development database, from the repository root in PowerShell:

```powershell
$env:DOTNET_ENVIRONMENT = "Development"
dotnet run --project Backend/src/Host/SciFiLarpNetwork.Backend.csproj -- --bootstrap-admin
```

On Linux or macOS:

```sh
DOTNET_ENVIRONMENT=Development dotnet run --project Backend/src/Host/SciFiLarpNetwork.Backend.csproj -- --bootstrap-admin
```

Enter the account name and password when prompted; password input is hidden and must be confirmed. Account names are 3–64 characters, start with a letter or digit, and may contain letters, digits, spaces, `.`, `_`, `@`, `+`, and `-`. Passwords must contain 12–128 characters and cannot be all whitespace. The command creates the first `administrator` only if no administrator accounts exist; concurrent attempts cannot create multiple first accounts. It generates and consumes a one-use grant in the process: only its hash is stored, it expires after 15 minutes, and the secret is not printed or logged. Do not pass passwords or grants as command-line arguments.

For a deployed framework-dependent host, run `dotnet SciFiLarpNetwork.Backend.dll --bootstrap-admin` from the directory containing the host's settings files, with the production connection configured. Use an actual interactive terminal; redirected input is rejected. Configure production credentials separately and do not reuse the development database credentials.

## Recovery and account roles

If an account's credentials are lost, a trusted local operator can run the same command with `--recover-admin` instead of `--bootstrap-admin`. Enter the existing account name and a new confirmed password. Recovery uses a new one-use, 15-minute grant, preserves the account's role, and revokes all of that account's existing sessions. It does not create an account or elevate a reader to administrator.

The `reader` role may query administrator data; `administrator` may also create administrator accounts and change their roles through the protected API. A reader cannot grant itself access, and the final administrator cannot be demoted. Account creation, role changes, and recovery are recorded durably with their authenticated administrator or local-operator actor; HTTP-originated domain-event appends are attributed to the authenticated account rather than an actor supplied by the client. The management app's **Administrator accounts** screen lists accounts and, for administrators, creates accounts and changes roles; see the [management app guide](avalonia-management-app.md).

Password verifiers use ASP.NET Core Identity's salted password hasher. Passwords and reusable session or operator secrets are not stored in event payloads, settings, URLs, or logs. Administrator accounts are not automatically linked to a Player or Character with a matching name.

## Sessions and transport

The management app signs in with the local backend and keeps the bearer token only in memory, bound to the API origin and path that issued it. After signing in, select **Connect** to refresh the authenticated Siren navigation and open the administrator directory. The web client never signs in: a device registers with a one-use code issued in the management app (see [device registration](device-registration.md)). Logout clears local session state and asks the backend to revoke the token. If the backend cannot be reached during logout, the client still clears its copy, but the server-side token remains valid until expiry or credential recovery.

Sessions expire eight hours after issuance. The API supports renewal, which rotates the token and gives the new token another eight hours; the old token immediately stops working. The current desktop UI does not automatically renew, so sign in again after expiry. Credential recovery revokes all sessions for the recovered account. Unknown, expired, revoked, or insufficiently authorized sessions receive stable Siren errors. Sessions are not cookie-based. The only cookie is the device cookie of [device registration](device-registration.md), which has its own CSRF check.

The sign-in endpoint is `POST /api/v1/admin/session`; a successful Siren body contains account and expiry information, while the bearer token is returned in the `Authorization` response header, not in the representation or URL. `POST /api/v1/admin/session/renew` rotates it and `DELETE /api/v1/admin/session` revokes it. Administrator queries and writes require the bearer header and the appropriate server-side role. Do not record request/response authorization headers or credentials in proxy, diagnostic, or terminal logs.

The messages screen also keeps a live-updates connection to the backend while it is open. It is opened with the same bearer token in the `Authorization` header, closes when the session expires, and closes when the screen is left or the user signs out. After a network failure it reconnects with the current token, and it stops reconnecting when the backend answers 401 or 403. A connection does not notice that its session was revoked from elsewhere (credential recovery, or signing out on another device) until the session's expiry; it only ever receives message and recipient identifiers, and every reload it triggers is authorized again. A reverse proxy in front of the backend must allow WebSocket upgrades on `/api/v1/messages/live`, or the client falls back to slower transports.

Sign-in attempts are limited per client address: `POST /api/v1/admin/session` allows 10 attempts a minute from one address, then answers 429 `errors.tooManySignInAttempts` with a `Retry-After` header until the minute is over. Failed and successful attempts both count. `AdministratorSignIn:RateLimit:PermitLimit` and `AdministratorSignIn:RateLimit:WindowSeconds` change the limit. Every rate limit's values must be positive whole numbers, or the server does not start and names the setting and its value. The limit is needed because player devices share the venue network with the API, so API access cannot be restricted to organizer devices. Password verification is deliberately costly, and the limit also stops one device from using it to load the backend. A reverse proxy that hides client addresses puts every client in one bucket: the backend does not trust forwarded headers, so throttle at that proxy instead. When an address goes over the limit, the backend logs one warning per address and window, `Too many administrator sign-in attempts from {address} on {path}; refusing them for up to {seconds} seconds.`, without the user name or password. Watch the backend log for this warning: it points at the machine guessing passwords and the passwords to change. [Device registration](device-registration.md) has its own limit, and its warning, `Too many device registration attempts from …`, points at a device guessing registration codes. [Network sign-in](network-sign-in.md) has its own limit too, and its warning, `Too many network sign-in attempts from …`, points at a device guessing access codes. There is no account lockout, since it could be abused to deny organizers access.

Every authenticated request, including `GET /api/v1/admin/session`, carries the bearer token in its `Authorization` header. The host permits remote administrator traffic only when it recognizes the request as HTTPS; loopback HTTP is allowed for development. The current host does not configure trusted forwarded headers. A same-machine reverse proxy can make remote requests appear to originate from loopback, so require HTTPS on the proxy's client-facing listener, restrict the backend to the proxy or loopback, and do not expose a bypass around the proxy. Do not trust forwarded headers unless the proxy addresses are explicitly configured as trusted. The desktop client also refuses to send sign-in credentials over remote HTTP. Restrict network exposure and PostgreSQL access to trusted operators.