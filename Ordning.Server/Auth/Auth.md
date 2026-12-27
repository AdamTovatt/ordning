# Auth

What a request says about who sent it, and how an endpoint asks. The accounts, sessions, passkeys and passwords
behind it are [Users](../Users/Users.md); this folder only reads what a checked token carries, so every domain
can use it without depending on Users.

## From a token to a caller

1. EasyReasy.Auth reads the bearer token and checks its signature and expiry (`UseEasyReasyAuth`).
2. `Users/Services/CurrentUserTokenValidation` asks `UserSessionCheck` whether the session still stands, and
   puts the roles the account has in the database in place of the token's. The roles an endpoint sees are
   therefore never older than the request.
3. `[Authorize]` decides, on those roles.

The order of the middleware is in `Hosting/WebHostSetup`, with the reason for each place that matters.

## Asking who may call

| On the endpoint | Who gets in |
|---|---|
| `[Authorize]` | Anyone signed in. |
| `[Authorize(Roles = UserRole.WriteOrAdmin)]` | An account that may change items and locations. |
| `[Authorize(Roles = UserRole.Admin)]` | An account that manages accounts. |
| `[AllowAnonymous]` | Anyone: signing in with a passkey, and a photo's URL, which its signature authorizes ([Photos](../Items/Photos/Photos.md#reading)). |

**No policy covers an endpoint that carries none of these**: it is open to everyone, so each new one says which it
is. Role names are always `UserRole`'s constants. A property that holds roles is marked `[UserRoles]`, which
lists them in the API document (`OpenApi/UserRoleSchemaFilter`).

## Reading the caller

In a controller, from `HttpContext` (`UserHttpContextExtensions`):

- `GetUserGuid()`: the account's id.
- `GetSessionFamilyId()`: the session, by its refresh-token family.
- `GetSessionPasskeyId()`: the passkey the session was started with; null for a password.

The first two throw `AuthenticatedUserException` when the token does not say. It is answered 401 with a bearer
challenge, so the browser takes its session as over. The same exception answers for an account that is gone.

`SessionFamilyClaim` and `SessionPasskeyClaim` are the only places those claims are named. A passkey claim that
cannot be read is `SessionCredentialKind.Unreadable`, never taken for a password session, which has no passkey
to check.
