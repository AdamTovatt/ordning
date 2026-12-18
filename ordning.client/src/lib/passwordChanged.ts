// What the Account page says once the password is changed. The server signs out every other session, but a
// passkey outlives the change: one added by whoever knew the old password still signs them in, so each is
// named, and the passkeys section is where to remove one.

/**
 * The message for a changed password, naming `passkeyNames`, the passkeys that still sign in; null when they
 * could not be read, which still points to them.
 */
export function passwordChangedMessage(passkeyNames: readonly string[] | null): string {
  const changed = 'Password updated, and you are signed out everywhere else.';
  if (passkeyNames === null) {
    return `${changed} Any passkey of yours still signs you in: check them under Passkeys.`;
  }

  if (passkeyNames.length === 0) {
    return changed;
  }

  const quoted = passkeyNames.map((name) => `"${name}"`);
  if (quoted.length === 1) {
    return `${changed} Your passkey ${quoted[0]} still signs you in: remove it under Passkeys if it is not yours.`;
  }

  const listed = `${quoted.slice(0, -1).join(', ')} and ${quoted[quoted.length - 1]}`;
  return `${changed} Your passkeys ${listed} still sign you in: remove any that is not yours under Passkeys.`;
}
