# Users

Who may use Ordning: accounts, signing in by email with a password or a passkey, sessions and what ends
them, roles, and the server's user commands. There is no self-registration, no password reset by email
and no deleting an account; an account that is in an item's history could not be deleted anyway, since
the history holds it (`item_event.user_id`, `ON DELETE RESTRICT`, [Items](../Items/Items.md)).

## Accounts (`user_account`, `user_login`, `passkey`)

- `user_account`: who the user is. A unique **email** (case-insensitive, the sign-in name), a
  **display name** (what the pages show) and `roles`, a JSON array of role names.
- `user_login`: how they prove it, as `provider` + `provider_user_id` + `credential`. The password hash
  is on the `provider = 'local'` row, so another sign-in provider would be another row. That row knows
  the account by its id: the email lives on `user_account` alone, and a password sign-in finds the account
  by that email. Every account has a password login from the moment it exists: `UserService.CreateUserAsync`
  writes the account and its login in one transaction.
- `passkey`: the account's passkeys, any number of them beside the password ([Passkeys](#passkeys)).

`UserFields` holds the rules for an email, a display name, a passkey's name and a set of roles.
`PasswordPolicy` holds the rule for a password: at least 8 characters, and at most the 1024 UTF-8 bytes
the hasher takes. The services apply both on every path that sets a value, the web app's and the user
commands' alike. The client's `lib/passwordValidation.ts` mirrors the policy.

No account is made at startup. The first comes from `--create-user` on the server's machine
([below](#the-user-commands)), and admins make the rest on the Account page.

## Roles

`Auth/UserRole` is the one vocabulary: `admin` manages accounts (the user list, making a user, setting
roles), and `write` changes items and locations. An admin may change items and locations too
(`UserRole.WriteOrAdmin`). A signed-in account without a role can read everything and change nothing.

`UserService.SetRolesAsync` is the one way roles change. It replaces the whole set, and refuses to take
`admin` from the last admin (409 on the web, refused by the command). It reads the admins under a lock
in the same transaction, so two changes at once cannot each remove one of the last two. The API document
lists the role names (`OpenApi/UserRoleSchemaFilter`), so the client's generated types carry the set.

## Sessions

EasyReasy.Auth issues the tokens. A sign-in starts a session (`UserSessions`): a refresh-token family
with its first refresh token (30 days) and access token (1 hour). Each device signs in to a session of
its own. A refresh (`/api/auth/refresh`) consumes its refresh token and issues the next one in the same
family. Sending a consumed one again invalidates the family, since only a copied token is used twice.
`RefreshTokenStore` keeps the tokens in `refresh_token`, and `RefreshTokenSweep` deletes the expired
ones every hour, the first an hour after the server starts.

A session stands while three things hold (`UserSessionCheck`):

- its account exists;
- its refresh-token family has not been invalidated, and a family with no token left counts as ended
  (`IUserSessionStore.FamilyEndedAsync`). `RefreshTokenStore` answers it, and invalidates only whole
  families and never undoes that, so one invalidated token means the family has ended;
- the passkey it was signed in with, if any, is still the account's.

The check runs on every request with an access token (`CurrentUserTokenValidation`) and on every
refresh (`UserSessionRefreshResolver`). A session that no longer stands is answered 401. One that stands
gets the roles its account has in the database in place of those its token was issued with, so a role
change applies from the next request.

So a session ends at its next request once one of those fails:

| What happens | Which sessions end | How |
|---|---|---|
| Signing out (`/api/auth/logout`) | That one. | Its family is invalidated. |
| Changing your own password | All of the account's but the one that changed it. | Their families are invalidated. |
| `--reset-password` | All of the account's. | Their families are invalidated. |
| A refresh token sent twice | That one. | Its family is invalidated. |
| Removing a passkey | Every one signed in with it. | The passkey check fails. |

`IUserSessionStore.InvalidateOtherFamiliesAsync` commits on its own, after the new password is in
place. EasyReasy.Auth reads a family again once it has stored a refresh's new token, so a refresh that
races the invalidation finds its family ended.

The client keeps the session in `services/session.ts`, the one owner of the tokens, shared by every tab.
`services/refresh.ts` refreshes under a Web Lock, one refresh at a time across tabs, since two tabs
spending the same refresh token would end the session. `services/authFetch.ts` sends a request again
once with a refreshed token when the server refuses the session (a 401 with a bearer challenge). The
browser signs out only when the server refuses the refresh or the request sent again.

## Endpoints

| Method and route | Who | What it does |
|---|---|---|
| `POST /api/auth/login` | anyone | Signs in with `username` (the email) and `password`; answers an access token, its expiry and a refresh token. |
| `POST /api/auth/refresh`, `POST /api/auth/logout` | anyone with a refresh token | Renews a session; ends one. |
| `POST /api/auth/passkey/ceremony`, `POST /api/auth/passkey` | anyone | Begins and finishes signing in with a passkey; answers what the login answers, or 401. |
| `GET /api/User/me` | signed in | The signed-in account. |
| `GET /api/User/is-admin`, `GET /api/User/count` | signed in | Whether the account is an admin; how many accounts there are. |
| `PUT /api/User/me/password` | signed in | Changes the account's password once the current one is checked. 400 for a new one the policy refuses, 401 for a wrong current one. |
| `GET /api/User/me/passkeys` | signed in | The account's passkeys, oldest first, and which one this session signed in with. |
| `POST /api/User/me/passkeys/ceremony` | signed in | Begins adding a passkey with the account's `currentPassword`; 401 for a wrong one. |
| `POST /api/User/me/passkeys` | signed in | Finishes adding a passkey. 400 for a bad name, a ceremony that is over or an answer that does not verify; 409 for a passkey added already. |
| `PUT /api/User/me/passkeys/{id}/name`, `DELETE /api/User/me/passkeys/{id}` | signed in | Renames or removes one of the account's passkeys; 400 for a bad name, 404 for one the account does not have. |
| `GET /api/User`, `GET /api/User/{id}` | admin | Every account; one account. |
| `POST /api/User` | admin | Makes an account with a password and no roles; 400 for a value the rules refuse, 409 for an email in use. |
| `PUT /api/User/{id}/roles` | admin | Replaces an account's roles; 400 for an unknown role, 404 for no such account, 409 for the last admin. |

A wrong current password is a 401 without a bearer challenge: EasyReasy.Auth's sign-in delay counts it
as a guess, and the browser keeps its session. When what was asked is refused (a value the rules refuse,
an account named by id or a passkey that does not exist, a taken email, a passkey added already, the last
admin, a wrong current password), a `UserRefusalException` is thrown, a `RefusalException` (`Refusals/`)
whose `Kind` sets the status (`ExceptionHandlingMiddleware`), and the user commands print its message as
the reason they refused. The services throw them, and `--create-user` throws the taken email before it
asks for a password, but the repositories throw the taken email and the passkey added already when a
unique index refuses the row. A signed-in account that is gone is no refusal: its session has ended, and
the request is answered 401.

## Guessing a password

- EasyReasy.Auth's sign-in delay (`UseEasyReasyAuth`): past a few 401s from one address, each further
  request from it waits longer. Every 401 counts: a failed password sign-in, a refused passkey sign-in, a
  wrong current password and a request whose session has ended alike. The one exception is the 401 for a
  signed-in account that is gone (`AuthenticatedUserException`). A sign-in or a refresh that succeeds clears
  the count.
- The rate limits ([RateLimiting.md](../RateLimiting/RateLimiting.md)): the passkey sign-in, changing a
  password, beginning and finishing adding a passkey, and making an account are in the strict tier, whose
  30 requests a minute are one window per caller across every endpoint in it, the items' and locations'
  too.
  EasyReasy.Auth's own `/api/auth/login`, `/api/auth/refresh` and `/api/auth/logout` carry no policy, so
  only the global limit of 100 requests a minute applies to them.
- The sign-in delay tells callers apart by address. The rate limits count a signed-in caller against their
  account, and anyone else against their address. Behind the reverse proxies, that address is the client's
  own only because the proxies are listed in `TRUSTED_PROXY_ADDRESSES` (`Hosting/TrustedProxies`).
- A sign-in for an email without an account still checks a password, against `DecoyPasswordHash`, so how
  long it takes does not tell which emails have accounts.

## Passkeys

EasyReasy.Auth's WebAuthn, with discoverable credentials and the user verified every time. Ordning keeps
the passkeys and runs the ceremonies; EasyReasy.Auth verifies the browser's answers.

- **Bound to `APP_BASE_URL`.** Its host is the relying party's id and its origin the one an answer may
  come from (`Hosting/AppBaseUrl`). The server refuses to start without an https origin named by a domain
  name, or a plain http one on `localhost`, which the dev server uses. A passkey works only at the host it
  was made for: at any other address the browser refuses it, and the password still signs in.
- **The user handle** each passkey carries is its account's id as 16 bytes, most significant first
  (`PasskeyUserHandle`). A sign-in compares it with the owner's, so it never changes.
- **Adding one** (`PasskeysController`) takes the account's password first, since a passkey outlives a
  password change and a stolen session alone must not add one. The ceremony excludes the account's
  passkeys, so an authenticator that holds one says so instead of making a second. The browser makes
  the passkey, and the server verifies it and keeps it with its name. The name is checked before the
  ceremony is spent, so the same answer can be sent again with a better one.
- **Signing in with one** (`PasskeySignInController`) names no account. The passkey is found by its
  credential id among every account's, its answer is verified against its owner's handle, its sign count
  and last use are written back, and a session starts as a password sign-in starts one, with the passkey's
  id in a claim. Every refusal is one 401. The sign-in page offers the browser's passkeys for the site in
  the email field (conditional mediation) and from a "Sign in with passkey" button
  (`services/passkeySignInFlow.ts`).
- **Removing one** stops it signing in and ends every session it started. The passkey list names the one
  this session signed in with, and the page warns before removing it and signs the browser out after.
- **A password change keeps them.** It ends the account's other sessions, but a passkey added by whoever knew
  the old password would still sign them in. So once the password is changed, the Account page names the
  passkeys that still sign in, and the passkey list is where to remove one. `--reset-password` asks instead
  ([below](#the-user-commands)).
- **Ceremonies** (`PasskeyChallenges`) last 5 minutes, as the options tell the browser. The server holds
  nothing while one is under way: its challenge, its end and the account adding a passkey (no one, for a
  sign-in) are sealed into the ceremony id with EasyReasy.Auth's `JsonSealer`. A ceremony is spent once an
  answer to it verifies, and its challenge is remembered until the ceremony would have run out, so it signs
  once. The sealing key is made as the server starts, so a restart ends the ceremonies under way.

## The user commands

`UserCommand` changes accounts from the server's own machine. `Program.Main` runs one when its arguments
name one, before anything of the web host is made. How to run them, here and on the host, is in
[CLAUDE.md](../../CLAUDE.md#user-commands).

- **`--create-user`** makes an account with a password login and the roles given, none by default.
- **`--reset-password`** sets an account's password, which ends every session of it.
- **`--set-roles`** replaces an account's roles with the comma-separated set given; an empty one clears them.
- **Environment.** They read only `DATABASE_CONNECTION_STRING`, and migrate the database first, so they work
  before the service has started a new version.
- **Rules.** They go through `IUserService` and `IPasskeyService`, as the web app does, built from the same
  registrations (`AddUserAccountServices`), so the password policy, the field rules and the last-admin
  guard are the web's.
- **Passwords** are read from standard input when it is redirected (one line), else typed twice at the
  terminal without echo. Never from an argument, which other users of the machine can read in its process
  list. An email, display name and roles are checked before the password is asked for.
- **The passkeys at a reset.** Once the password is read, `--reset-password` lists the account's passkeys,
  each with its name, when it was added and when it was last used, and asks whether to remove them too (no
  by default): whoever knew the old password could have added one of their own. After a suspected leak they
  go; a routine reset keeps the owner's. Only then does it set the password, ending the sessions, and remove
  the passkeys if asked, so stopping at the question changes nothing.
- **`--set-roles`** to the set the account has already changes nothing and succeeds.
- **Exit status**: 0 when it did what it was asked, or found it done; 1 when it was refused, with the reason
  printed and nothing changed; 2 for wrong arguments, with the usage printed, or for no
  `DATABASE_CONNECTION_STRING`, naming it. A database that cannot be reached fails the run with its
  exception.
