# Database

How the server reaches PostgreSQL, how the schema changes, and what a repository may assume.

## Sessions and transactions

EasyReasy.Database gives a connection as a session, `IDbSession`. `DatabaseConfiguration` registers one data source
for the process and `IDbSessionFactory` per request. Each repository derives from `RepositoryBase` and queries
with Dapper.

- **A repository method takes an optional `IDbSession`** and runs in it through `UseSessionAsync`, or in one of its
  own when it is given none.
- **A service that writes more than once opens the transaction** (`CreateSessionWithTransactionAsync`), passes it to
  every call, and commits. Disposing it uncommitted rolls it back.
- **A method that only makes sense in a transaction takes an `IDbTransactionSession`**, not optional: one that holds
  a lock, or whose read and write must stand together, such as `UserRepository.LockAdminIdsAsync` and
  `ItemEventRepository`'s appends. Calling it without a transaction does not compile.
- **Every query passes `transaction: dbSession.Transaction`.**

A clash only the database can see (a unique index, a foreign key) the repository throws as the domain's refusal.
PostgreSQL has then ended the transaction, so the caller lets the exception through and carries on in no more
queries of it.

Values reach SQL as parameters. What is interpolated into a query is only a name the code itself holds: a column
list, or a parameter's name with `nameof`.

## Migrations

`Migrations/*.sql` are embedded in the server, and `DatabaseMigrator` runs the ones the database has not had, in name
order and all in one transaction, so a failure leaves the database as it was. It runs before the web host starts
and before a [user command](../Users/Users.md#the-user-commands). A failed migration stops either one.

- **Name**: the next number, in three digits, and what it does: `NNN_AddItemColor.sql`.
- **One per feature.** While its branch is not merged, change the migration itself instead of adding a second. A
  database that has already run it does not run it again, so make the local one anew.
- **Never change one that is on `master`.** Databases have run it.

## The database's own id (`database_identity`)

One row, made by the migrations, read by `DatabaseIdentityRepository`. Photos are stored under it, so databases that
share a ByteShelf shelf do not touch each other's. What that means for a copied or restored database is in
[Photos](../Items/Photos/Photos.md#where-a-photo-is-stored).

## In the tests

`Ordning.Server.Tests` runs against a real PostgreSQL ([setup](../../README.md#tests)). `TestDatabaseManagerFixture`
migrates the database once per run and never empties it.

- **A repository test** works in `TestDatabaseManager.CreateTransactionSessionAsync()` and never commits, so it
  leaves nothing behind.
- **A test that has to commit** (two transactions at once, the server itself) removes what it wrote. One that writes
  accounts or refresh tokens derives from `UserAccountTestBase` and belongs in `UserAccountsCollection`, which
  runs one class at a time.
- **Two runs on one database spoil each other**, since the account tests delete every account. Give a second
  checkout a database of its own.
