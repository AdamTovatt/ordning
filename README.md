# Ordning

An inventory system for a home or a workshop: what you have and where it is. Everything has a location with a
short id you can write on the shelf, and an item can be taken out, moved and put back with its history kept.
It is made to be used from a phone.

## Projects

| Project | What it is |
|---|---|
| `Ordning.Server` | The ASP.NET Core server (net10.0): the API, the user commands, and in production the web app's files. |
| `ordning.client` | The web app (React, TypeScript, Vite, Tailwind CSS), its API types generated from the server's API document ([README](ordning.client/README.md)). |
| `Ordning.Server.Tests` | The server's xUnit tests, against a real PostgreSQL. |

## Concepts

- A **location** is a place, with an id a person chooses, a name and maybe a parent: a garage, a shelf in it, a box on
  the shelf. Items go in the innermost ones.
- An **item** has a usual location, and optionally a description, properties and a photo. It can be **taken out**, with
  a note saying why, and put back; it keeps its usual location meanwhile.
- An item's **history** is every take-out, note, put-back and move, with when and who. It is never edited.
- A **user** signs in by email, with a password or a passkey. Anyone signed in can look; the `write` role changes
  items and locations, and `admin` manages accounts too. There is no self-registration.

What it should and should not do is in [spec.md](spec.md).

## Running it

You need the .NET 10 SDK, Node.js 20.19 or later (or 22.12 or later) with npm, and Docker or a PostgreSQL of
your own.

1. **The database.** `setup_test_db.sh` starts PostgreSQL in Docker on port 5432, as `postgres-test`. Once it has
   started, add the user and database the launch settings name:

   ```bash
   ./setup_test_db.sh
   docker exec postgres-test psql -U postgres \
     -c "CREATE ROLE ordning_user LOGIN PASSWORD 'ordning_password'" \
     -c "CREATE DATABASE ordning_dev OWNER ordning_user"
   ```

2. **The launch settings.** Git ignores your copy:

   ```bash
   cp Ordning.Server/Properties/launchSettings_git.json Ordning.Server/Properties/launchSettings.json
   ```

   It works as it is, except for item photos, which need a [ByteShelf](https://github.com/AdamTovatt/byte-shelf) shelf and
   its key in the `BYTESHELF_*` values. Every variable is in [CLAUDE.md](CLAUDE.md#environment-variables).

3. **An account.** This also makes the tables, and asks for a password:

   ```bash
   dotnet run --project Ordning.Server -- --create-user you@example.com --name "You" --roles admin,write
   ```

4. **The server**, which starts the Vite dev server too:

   ```bash
   dotnet run --project Ordning.Server
   ```

   Open `http://localhost:44903`. The API is on `http://localhost:5196`, with its explorer at `/swagger`. Another
   app's dev server on port 44903 must stop first.

remote-claude's dev server button runs step 4 from `remote-claude.json`, so it needs steps 1 to 3 done.

## Tests

```bash
dotnet test Ordning.Server.Tests
cd ordning.client && npm test && npm run lint
```

The server's tests use the database `ordning_test`, which `setup_test_db.sh` makes. **They delete every account,
session and item history in the database they run on**, so give them one that holds nothing you want to keep. To
use another, change the connection string in `Ordning.Server.Tests/bin/EnvironmentVariables.txt`, which the first
run writes. Two runs at once need a database each ([Database](Ordning.Server/Database/Database.md#in-the-tests)).

## Releases

A pushed tag that starts with `v` makes a GitHub release with a self-contained Linux ARM64 build, which
[updaemon](https://github.com/AdamTovatt/updaemon) installs on the host:

```bash
git tag v1.0.0
git push origin v1.0.0
```

What the host needs first is in [CLAUDE.md](CLAUDE.md#publishing).

## Documentation

- Server domains: [Items](Ordning.Server/Items/Items.md), [Item photos](Ordning.Server/Items/Photos/Photos.md),
  [Locations](Ordning.Server/Locations/Locations.md), [Users](Ordning.Server/Users/Users.md),
  [Auth](Ordning.Server/Auth/Auth.md), [Database](Ordning.Server/Database/Database.md),
  [Rate limiting](Ordning.Server/RateLimiting/RateLimiting.md).
- [The web app](ordning.client/README.md).
- [CLAUDE.md](CLAUDE.md): commands, conventions, environment variables and publishing.
- [spec.md](spec.md): the requirements.
