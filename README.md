# GameLister

Keeps track of which games you own, across which accounts, on which platform — and lets
you search all of them at once.

Useful when you have several Steam accounts and an Epic account and cannot remember which
one a game is actually on.

```
Search (empty = back to menu): teraria

┌──────────┬──────────┬───────────┬───────┐
│ Game     │ Platform │ Account   │ Match │
├──────────┼──────────┼───────────┼───────┤
│ Terraria │ Steam    │ main      │ ~88 % │
│ TERA     │ Steam    │ alt       │ ~57 % │
│ Control  │ Epic     │ epic-main │ ~41 % │
└──────────┴──────────┴───────────┴───────┘
```

Typos are fine — search ranks exact matches first, then prefixes, then fuzzy matches by
edit distance.

## What it does

- **One library across platforms.** Steam, Epic and manually entered games live in one
  store, so a single search covers everything.
- **Fetches from Steam** for every account at once, using the Steam Web API.
- **Fetches from Epic**, using the Epic launcher's own login (see the caveat below).
- **Manual entries** for anything with no API — boxed copies, other stores, whatever.
- **Imports from GameLister v2.1**, preserving accounts, games and your saved API key.

## Requirements

- Windows. Credentials are encrypted with Windows DPAPI, so the app is Windows-only by
  design.
- [.NET 10 SDK](https://dotnet.microsoft.com/download) to build it. The published release
  is self-contained and needs no runtime installed.

## Building

```bash
git clone https://github.com/Yuozas/GameLister.git
cd GameLister
dotnet build
dotnet test
```

To produce a single self-contained executable:

```bash
dotnet publish src/GameLister.App -c Release -r win-x64 --self-contained ^
  -p:PublishSingleFile=true -o out
```

## Using it

Run the executable. Everything is arrow-key menus; there is nothing to memorise.

### Steam

1. Get a Steam Web API key from <https://steamcommunity.com/dev/apikey>. Steam issues
   these to any account with no review.
2. **Settings** → paste the key. It is stored encrypted.
3. **Accounts** → *Add a Steam account* → give it a name and its SteamID64 (17 digits).
4. **Fetch / refresh games**.

Profiles set to private return no game list. The app says so explicitly rather than
silently recording zero games.

### Epic

**Caveat, stated plainly:** Epic publishes no API key scheme like Steam's. The only way to
read an owned-games list is the OAuth flow the Epic launcher itself uses — the same
approach the open-source [Legendary](https://github.com/derrod/legendary) client takes.
This is undocumented and unsupported by Epic, and **it will break whenever Epic changes
those endpoints**. Everything Epic-specific lives in one project so that when it breaks,
there is one place to fix.

1. **Accounts** → *Add or re-authenticate an Epic account*.
2. Your browser opens Epic's sign-in page.
3. After signing in, open the redirect URL the app prints.
4. That page shows a line of JSON. Select the whole line and paste it — the code is
   extracted for you. Codes are single-use and expire within minutes.
5. **Fetch / refresh games**.

Logins refresh silently. When a refresh token finally expires, the app asks you to sign in
again rather than failing obscurely.

### Data and secrets

Everything lives beside the executable, so the whole app is one movable folder:

| File | Contents |
|---|---|
| `library.json` | Accounts and games. Plain, readable JSON. |
| `secrets.dat` | Steam API key and Epic tokens, DPAPI-encrypted. |

Secrets are encrypted for the current Windows user on the current machine. Copying the
folder elsewhere keeps your library but requires signing in again — which is the correct
behaviour if a folder ever leaves your machine.

Library writes are atomic: a crash mid-save cannot leave you with a truncated file.

### Upgrading from v2.1

On first run, if v2.1 data files sit beside the executable, the app offers to import them.
You can also do it any time with **Import from previous version**, pointing at the old
folder. Importing merges rather than replaces, so repeating it is safe.

The old files are renamed to `*.migrated` rather than deleted.

## Command-line flags

| Flag | Effect |
|---|---|
| `--verbose`, `-v` | Print full stack traces instead of just error messages. |
| `--diagnose`, `-d` | Log raw requests and responses. Tokens and API keys are redacted. |

## Project layout

```
src/
  GameLister.Core/           domain, storage, search — BCL only, no HTTP, no UI
  GameLister.Sources.Steam/  Steam Web API client
  GameLister.Sources.Epic/   Epic OAuth + library (the fragile one, quarantined)
  GameLister.App/            Spectre.Console TUI
tests/
  GameLister.Tests/          xUnit
docs/superpowers/            design spec and implementation plans
```

`GameLister.Core` references only the base class library, so the domain is testable with
no network and no console.

## History

Versions 1 and 2 (2022) were a typed-command console app. It worked, but it reported every
success as an error — which cleared the screen once per saved game, 236 times per refresh —
searched one platform at a time, printed matches worst-first, and could not be built from a
clone because the solution and project files were in `.gitignore`.

The rewrite keeps the parts that were good — the domain model, the Levenshtein search — and
replaces the layers around them. The full analysis, design and plans are in
[`docs/superpowers/`](docs/superpowers/).

## Licence

[MIT](LICENSE).
