-- Accounts move to EasyReasy.Auth's current shape. auth_user goes without being copied: its password
-- hashes are a format EasyReasy.Auth no longer verifies, and no other table references its rows. The
-- accounts are made again with the server's --create-user command (Users/Users.md).
DROP TABLE auth_user;

-- Who the user is. The widths are UserFields' MaxEmailLength and MaxDisplayNameLength, which refuse
-- longer values before they get here. roles is a JSON array of UserRole's names.
CREATE TABLE user_account (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    email VARCHAR(255) NOT NULL,
    display_name VARCHAR(100) NOT NULL,
    roles JSONB NOT NULL DEFAULT '[]'::jsonb,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- Email is the sign-in identifier; uniqueness is case-insensitive.
CREATE UNIQUE INDEX idx_user_account_email_lower ON user_account (LOWER(email));

-- How the user proves who they are: provider + credential. The password hash lives on the
-- provider = 'local' row, so another sign-in provider later is another row, not a new table.
CREATE TABLE user_login (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID NOT NULL REFERENCES user_account(id) ON DELETE CASCADE,
    provider VARCHAR(50) NOT NULL,
    provider_user_id VARCHAR(255) NOT NULL,
    credential VARCHAR(500),
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE UNIQUE INDEX idx_user_login_provider_user ON user_login (provider, provider_user_id);
-- One login row per provider per account: credential lookups and updates address the row by
-- (user_id, provider), so a duplicate pair would make those queries ambiguous.
CREATE UNIQUE INDEX idx_user_login_user_provider ON user_login (user_id, provider);

-- Refresh tokens with token-family rotation (EasyReasy.Auth): reuse of a consumed token invalidates
-- the whole family. One family per device, so a phone and a laptop are signed in at once. A family is
-- its session: invalidating it ends the session at its next request (UserSessionCheck), which is how a
-- sign-out, a password change and a reset end sessions.
CREATE TABLE refresh_token (
    token_hash VARCHAR(64) PRIMARY KEY,
    subject VARCHAR(255) NOT NULL,
    auth_type VARCHAR(50) NOT NULL,
    family_id VARCHAR(255) NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expires_at TIMESTAMPTZ NOT NULL,
    consumed_at TIMESTAMPTZ,
    is_invalidated BOOLEAN NOT NULL DEFAULT FALSE,
    serialized_claims TEXT,
    serialized_roles TEXT
);

CREATE INDEX idx_refresh_token_family_id ON refresh_token (family_id);
CREATE INDEX idx_refresh_token_subject ON refresh_token (subject);
CREATE INDEX idx_refresh_token_expires_at ON refresh_token (expires_at);

-- A passkey is a way an account proves itself, as its password is, but an account has many, each with
-- its own signature counter and transports, so they live in a table of their own. The user handle each
-- one carries is its account's id (PasskeyUserHandle), so no column holds it.
CREATE TABLE passkey (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id UUID NOT NULL REFERENCES user_account(id) ON DELETE CASCADE,
    -- Both exactly as EasyReasy.Auth reported them, canonical base64url: its verifier refuses any other
    -- spelling, so neither is ever trimmed or recased.
    credential_id TEXT NOT NULL,
    public_key TEXT NOT NULL,
    -- The authenticator's counter, an unsigned 32-bit number, which INTEGER cannot hold.
    sign_count BIGINT NOT NULL,
    -- Handed back with the credential, so the browser goes straight to the authenticator that holds it.
    transports TEXT[],
    -- UserFields' MaxPasskeyNameLength, which refuses a longer name before it gets here.
    name VARCHAR(100) NOT NULL,
    created_at TIMESTAMPTZ NOT NULL,
    last_used_at TIMESTAMPTZ
);

-- A passkey signs in with no account named, so it is found by its credential id across every account.
CREATE UNIQUE INDEX idx_passkey_credential_id ON passkey (credential_id);
CREATE INDEX idx_passkey_user_id ON passkey (user_id);
