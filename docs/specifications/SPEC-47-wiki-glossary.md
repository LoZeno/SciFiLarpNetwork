# SPEC-47: Wiki glossary

## Purpose and scope

The user wiki (`SciFiLarpNetwork.wiki` repository) explains the applications to organizers and players, but has no single place that explains the words they meet there. This specification adds a glossary page in English and in Italian.

The wiki glossary is for organizers and players. It is not a copy of the developer glossary in the [domain language guide](../architecture/domain-language-and-scope.md): it leaves out developer terms (for example Account or Projection), explains each term in plain words, and points to the wiki page where the term is used. It uses the same words, so the two never contradict each other.

Requested by the user on 2026-12-06, during the backlog grooming after Phase D. No application code changes.

## Product model

Approved with the user on 2026-12-06.

- Two new pages: **Glossary** (`Glossary.md`) and **Glossario** (`Glossario.md`), each linked from `_Sidebar.md` in its language section and from `Home.md`.
- Terms are in alphabetical order in each language. Each entry has the term, a short plain explanation (one or two sentences), and links to the wiki pages where it is used. The Italian page uses the Italian terms of the applications (for example **Attitudine** for Talent).
- The glossary lists only terms of features that are built and documented in the wiki. A term of a feature not yet built is added by the row that builds it.
- [SPEC-22](SPEC-22-implementation-order.md) step 6 requires every later row to add or update glossary entries when it adds or changes terms.

### First entries

The first version covers the terms of the Management application as built in Phases A–D, including at least: Administrator and Reader roles, Card flag, Card template, Character, Condition, Copy, Datapad, Default network, Event, Event day, Folder, Game flag, Gate, Ingredient, Item, Media library, Network, Player, Print list, QR identifier, Skill, Substance, Substance role, Talent.

## Acceptance criteria

- `Glossary.md` and `Glossario.md` exist in the wiki, list the first entries in alphabetical order, and are linked from `_Sidebar.md` and `Home.md` in their language.
- Every entry is plain and short, uses the applications' own words, and links to the pages where the term appears.
- No entry describes a feature that is not built yet, and no entry contradicts the domain language guide.
- SPEC-22 step 6 names the glossary.

## Verification

- The user reviews both pages in a wiki preview before the row is marked done.
- Every link on both pages opens an existing wiki page.
