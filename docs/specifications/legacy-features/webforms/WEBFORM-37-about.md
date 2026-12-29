# Web feature: About and version

> **Changed by [SPEC-58 Web client layout and navigation](../../SPEC-58-web-client-layout-and-navigation.md) on 2026-12-21:** opened from a page of a signed-in character, the page has the top bar with **Sign out**, the Navigation pane and the network's look. Opened directly or from a screen before sign-in, it stays in the blue player frame and does not ask for the device's session, so it never leads to the previous player's character.

**Legacy route:** `About.aspx`.

## Observed behavior

Displays assembly title, file version, and copyright metadata.

## Decisions

Approved with the user on 2026-12-17:

- **One source.** `Directory.Build.props` holds the version (`0.1.0`), product name, copyright (`© 2026 Luca "Lo Zeno" Zenari`), repository and licence (`GPL-3.0-or-later`). The server reads them from its assembly; the web client build bakes in the same version.
- **Version form.** The version, then `+` and the first 7 characters of the commit, such as `0.1.0+cb68800`. Without Git it is the version alone.
- **Server.** `GET /api/v1/about`, linked from `/api/v1` for every caller, open to anyone. It carries product name, version, copyright and licence, and links to the source code, the user guide (the wiki) and the licence text.
- **Page.** `/about`, in the blue player frame, open to anyone: no registered device or sign-in needed. It shows product, web client version, server version, copyright, licence and the links, saying they open pages on the internet. Links open in a new tab.
- **Different releases.** When the two versions differ, a warning says some screens may not work.
- **Server older than the About page.** A server whose `/api/v1` has no About link answers but predates this row. Approved on 2026-12-18: the page shows the server version as **Unknown** and warns that the server comes from an older release and not all features may work as expected. It offers no **Retry**.
- **Server not reachable.** The page still shows the web client's version, says the server's information could not be loaded, and offers **Retry**.
- **Way in and out.** Every player screen's bar has an **About** link (Italian: **Informazioni**), before and after sign-in, except once a hacker has said who they are at a network ([SPEC-68](../../SPEC-68-network-breach.md)). **Back** returns to the screen that opened the page, or to network selection when it was opened directly. The page has no language selector, since the language is fixed after sign-in.
- **Kept out.** No machine name, user, path, environment name or setting.
- **Management application.** Not part of this row.

## Acceptance criteria

- The page displays the generic product name, release version, and approved copyright/licensing information from build metadata.
- Version information matches the deployed artifact and does not expose machine paths, build secrets, or sensitive environment details.
- The page is accessible and links to the repository's user/configuration documentation where appropriate.

## Verification

- API tests check the link from `/api/v1`, anonymous access, the values against the built assembly, the short commit, the links and their Italian titles, and that no machine, user, path, environment or connection string appears.
- Web client tests cover each value, the links and how they open, an unregistered device, both release cases, a server older than the About page, a server failure and **Retry**, **Back** both ways, the **About** link in both bars, unsafe links left out, and the version script.
- Storybook stories show loading, the same and different releases, an older server, the server failure, focused links, and **Back**.
