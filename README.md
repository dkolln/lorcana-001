# Lorcana_001

A Blazor Server app for tracking a Disney Lorcana card collection. Card data and prices come from the Lorcast API.

## Features

- Search cards and track normal and foil copies
- Browse your inventory
- Sign in, with Admin and Player roles; each user has their own inventory
- A To Do list for admins

## Roadmap

1. Play against a computer opponent (started)
2. Multiplayer matchmaking, with decks built from each player's own inventory

## Accounts

Accounts are kept in `src/App_Data/user.json`, which is not committed. The first run creates an `admin` account without a password: sign in with that username, leave the password empty, and you will be asked to create one. Do this before anyone else can reach the app. To reset a password, blank it in the file or use the Users page.

## Layout

- `src/` the web app
- `tests/` unit tests

## License

The code in this repository is available under any one of these licenses, at your option:

- [MIT](LICENSE-MIT)
- [Apache-2.0](LICENSE-APACHE)
- [BSD-3-Clause](LICENSE-BSD)

SPDX-License-Identifier: `MIT OR Apache-2.0 OR BSD-3-Clause`

These licenses do not cover Disney Lorcana names, card data or card images, which belong to their respective owners.
