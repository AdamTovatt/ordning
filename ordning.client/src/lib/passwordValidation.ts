// The server's PasswordPolicy (Ordning.Server/Users/Services/PasswordPolicy.cs), checked here first so a
// form says what is wrong before it is sent. The server checks it again and has the last word.

export const PASSWORD_MINIMUM_LENGTH = 8;

// The most the server's password hasher takes, in UTF-8 bytes.
export const PASSWORD_MAXIMUM_BYTES = 1024;

/** What is wrong with `password` as a new password, or null when the server will take it. */
export function passwordProblem(password: string): string | null {
  if (password.trim().length === 0 || password.length < PASSWORD_MINIMUM_LENGTH) {
    return `A password must be at least ${PASSWORD_MINIMUM_LENGTH} characters long.`;
  }

  if (new TextEncoder().encode(password).length > PASSWORD_MAXIMUM_BYTES) {
    return `A password must be at most ${PASSWORD_MAXIMUM_BYTES} bytes long in UTF-8.`;
  }

  return null;
}
