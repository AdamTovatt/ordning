// The server's UserFields (Ordning.Server/Users/Services/UserFields.cs), where a form must keep to one before
// it is sent. The server checks every field again and has the last word.

/**
 * The longest name a passkey may have, in UTF-16 code units as the server counts them. The Add passkey form
 * keeps to it before the browser makes the passkey, which a name refused after it would leave unusable.
 */
export const PASSKEY_NAME_MAXIMUM_LENGTH = 100;
