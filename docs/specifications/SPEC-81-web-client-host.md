# SPEC-81: Web client host

## Requirement

The web client gets a small server program of its own, so it can be installed and run without IIS, Apache, nginx or Node.js. It can run on the same computer as the backend or on another one.

Requested by the user on 2027-01-01. The separate program was approved the same day, because the web client must be installable without the backend.

## Starting point

- Only Vite serves the web client today, in development. `npm run build` makes static files that nothing in the product serves.
- The web client calls the API on its own origin, and the device and session cookies are `Secure` and `SameSite=Strict`. Pages and API must therefore reach the browser from one address.
- The backend trusts no forwarded headers. Behind a proxy on the same computer, every player would share one rate limit, and remote administrators would look local, which skips the HTTPS check.

## Product model

- A .NET 10 ASP.NET Core program, under `Frontend/host`, serves the built web client and forwards API calls to the backend. YARP is the proposed forwarding package; its licence and platforms are checked before it is added.
- It serves the built files, and answers page addresses such as `/about` with the web client's start page. A missing file with an extension answers 404. Files with a content hash in their name are cached; the start page is not.
- It forwards `/api` and everything below it, including WebSocket connections. It forwards nothing else: the backend's `/openapi` and `/health` stay private to the backend.
- The backend's address is a setting, `Backend:BaseUrl`, `http://localhost:5080` by default. A backend on another computer must use `https`, with a certificate the host trusts; certificate checks are never turned off.
- Port 5080 is also the default in the published backend's settings and in the published Management application's first values. Port 5000 is not used, because the AirPlay Receiver of macOS usually holds it. `Development` stays on 5000.
- The backend can listen for HTTPS itself, with certificate files named in its settings and made by the scripts of [SPEC-23](SPEC-23-venue-https-certificates.md). Only a web client on another computer needs this. It then answers over HTTPS only, on the same port, also for programs on its own computer, which must use an address its certificate names.
- When the backend cannot be reached, API calls answer with an error the web client already shows as "server not reachable".
- The Management application may use the web client host's address as its API address, so a venue server needs only one open port.
- The host sets no request size limit of its own on forwarded calls: the backend's limits decide. ASP.NET Core's default of about 28.6 MB would otherwise refuse videos the backend accepts (100 MB).

## Forwarded addresses

- The host sets the client's address, the scheme and the browser's host name in the forwarded headers itself (`X-Forwarded-For`, `X-Forwarded-Proto` and `X-Forwarded-Host`), and drops any the client sent.
- The `Host` header of a forwarded call is the backend's own name. .NET checks the backend's certificate against that header, so keeping the browser's would make HTTPS to a backend on another computer fail.
- The backend accepts forwarded headers only from the proxies listed in `ForwardedHeaders:TrustedProxies`. The default is the local computer only. A web client host on another computer must be added to the list.
- With a trusted proxy, rate limits, warnings in the log and the administrators' HTTPS check use the real client address and scheme. The device cookie's check against other sites (`DeviceCookieCsrfMiddleware`) and the links in API answers use the browser's host name.

## Listening addresses

- Until a certificate is configured ([SPEC-23](SPEC-23-venue-https-certificates.md)), the host listens on `http://localhost:8080` only, and says in the log that other computers cannot connect before certificates are set up.
- The published backend listens on `http://localhost:5080` only by default, so other computers reach it only through the host. It listens for other computers only when the web client is on one of them, and then over HTTPS. Set to listen for them over plain HTTP, it logs a warning that names the setting. This does not count on a firewall, because many computers have none that is active.
- The device and session cookies are always `Secure`, and some Safari versions are reported not to keep such cookies from `http://localhost` (WebKit bug 232088). Registration and sign-in on that address are tried in Safari on the macOS versions the release supports. Where they fail, the start guide and the installer name the limit, and advise another browser or setting up certificates first. The cookies stay `Secure`.
- With a certificate, it listens for HTTPS on all addresses, on port `8443` by default. The plain HTTP port then serves only the certificate page of [SPEC-82](SPEC-82-certificate-page.md); it never forwards `/api`.
- Addresses and ports are settings. The installer lets the user choose others, such as the standard ports 443 and 80 ([SPEC-85](SPEC-85-installer-engine.md)).
- A new certificate file is picked up without rebuilding, and the documentation says whether a restart is needed.

## Acceptance criteria

- On a computer without Node.js or a web server, the published host and backend give a working web client, including live updates.
- Registering a device, signing in and receiving live updates work through the host from another computer over HTTPS.
- With the default settings and no firewall, another computer cannot connect to the backend's port.
- Two clients behind the host have separate rate limits.
- A video close to the backend's 100 MB limit uploads through the host, and one above the limit gets the backend's own error.
- A remote administrator over plain HTTP is refused, also through a host on the backend's computer.
- Forwarded headers sent by a client, or by a proxy that is not listed, have no effect.
- The host works on all five platforms of [SPEC-07](SPEC-07-cross-platform-support.md) and needs no internet access.
- With the default ports, the backend and the host start on a Mac whose AirPlay Receiver is on. This is checked on a real Mac.
- Development with Vite works as before.
- Its version comes from `Directory.Build.props`, like the other programs.

## Verification

- Tests start the host with a stand-in backend and cover files, page addresses, missing files, forwarding, large uploads, WebSockets, a backend that is down and the allowed paths.
- A test forwards calls and a WebSocket connection to an HTTPS backend whose certificate names only its own address.
- Integration tests cover the trusted and untrusted proxy cases in the backend, including the device cookie's check with a forwarded host name.
- `docs/architecture` describes the host, and [administrator authentication](../architecture/administrator-authentication.md) no longer says that forwarded headers are unsupported.
