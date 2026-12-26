# Lorcana_001

A Blazor Server app for tracking a Disney Lorcana card collection. Card data and prices come from the Lorcast API.

## Install with Docker

You need Docker, and an internet connection the first time only.

```
docker compose up -d --build
```

Then open http://localhost:8080.

The first run downloads the .NET images and packages, runs the tests, and copies every card and image from Lorcast into `snapshot/`. That takes a while. `docker compose logs -f snapshot` shows progress; if it stops part way, run the command again and it carries on.

After that, `docker compose up -d` (without `--build`) works with no internet. The app gets its cards from a stand-in API that serves the snapshot.

- **Sign in** with `admin`, or `user1` to `user10`. Each password starts out the same as the username (see `SeedUsers` in `src/appsettings.json`). The app listens on this computer only; change the passwords before changing that.
- **Newer cards:** `docker compose run --rm snapshot download --refresh`
- **Fixed starting set:** hand over the `snapshot/` folder with the project and setup will use it instead of downloading.
- **Start over:** `docker compose down -v` deletes accounts, inventories and tasks. The snapshot stays.

Without Docker, `dotnet run --project src` (.NET 10) uses the live Lorcast API.

## Features

- Search cards and track normal and foil copies
- Browse your inventory
- Sign in, with Admin and Player roles; each user has their own inventory
- A To Do list for admins

## Roadmap

1. Play against a computer opponent (started)
2. Multiplayer matchmaking, with decks built from each player's own inventory

## Accounts

Accounts are kept in `App_Data/user.json` (`src/App_Data/` without Docker), which is not committed. The first run creates the accounts listed under `SeedUsers` in `src/appsettings.json`. To reset a password, blank it in the file or use the Users page: the next person to sign in with that username chooses a new one.

## Layout

- `src/` the web app
- `card-api/` the stand-in card API and snapshot tool
- `tests/` unit tests

## License

The code in this repository is available under any one of these licenses, at your option:

- [MIT](LICENSE-MIT)
- [Apache-2.0](LICENSE-APACHE)
- [BSD-3-Clause](LICENSE-BSD)

SPDX-License-Identifier: `MIT OR Apache-2.0 OR BSD-3-Clause`

These licenses do not cover Disney Lorcana names, card data or card images, which belong to their respective owners.
