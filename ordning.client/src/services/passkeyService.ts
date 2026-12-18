import { ApiError, apiClient, unwrapNoContentResponse, unwrapResponse } from './apiClient';
import { PASSKEY_CEREMONY_PATH, PASSKEY_SIGN_IN_PATH, saveSession } from './session';
import type { components } from '../types/api';

export type Passkey = components['schemas']['Passkey'];
export type PasskeyList = components['schemas']['PasskeyList'];

/** A passkey ceremony begun: the id its answer goes back with, and the options for the browser. */
export interface Ceremony<TOptions> {
  ceremonyId: string;
  options: TOptions;
}

export type SignInCeremony = Ceremony<PublicKeyCredentialRequestOptionsJSON>;

/** A ceremony as the server answers it, either kind. */
type CeremonyAnswer = components['schemas']['PasskeySignInCeremony'] | components['schemas']['PasskeyRegistrationCeremony'];

/**
 * Thrown when the server refused the passkey the browser answered with, whatever the reason: it answers one
 * 401 for a passkey it does not know and for one that failed a check.
 */
export class PasskeySignInError extends Error {
  constructor() {
    super('That passkey did not sign you in. Try again, or use your password.');
    this.name = 'PasskeySignInError';
  }
}

/** Begins a passkey sign-in, which names no account. */
export async function beginPasskeySignIn(): Promise<SignInCeremony> {
  return ceremonyOf<PublicKeyCredentialRequestOptionsJSON>(await unwrapResponse(apiClient.POST(PASSKEY_CEREMONY_PATH)));
}

/**
 * Runs a ceremony begun with `beginPasskeySignIn` to its end: the browser's prompt, or with `conditional` its
 * suggestions in the email field, then the server's check, which starts the session as a sign-in by password
 * does. Throws the browser's error when the prompt was closed or the page stopped it (`signal`),
 * `PasskeySignInError` when the server refused the passkey, and any other answer of the server's as its
 * `ApiError`.
 */
export async function signInWithPasskey(ceremony: SignInCeremony, options: { conditional?: boolean; signal?: AbortSignal } = {}): Promise<void> {
  const credential = await navigator.credentials.get({
    publicKey: PublicKeyCredential.parseRequestOptionsFromJSON(ceremony.options),
    mediation: options.conditional ? 'conditional' : undefined,
    signal: options.signal,
  });
  if (!(credential instanceof PublicKeyCredential)) {
    throw new PasskeySignInError();
  }

  try {
    saveSession(await unwrapResponse(apiClient.POST(PASSKEY_SIGN_IN_PATH, {
      body: { ceremonyId: ceremony.ceremonyId, credential: credential.toJSON() },
    })));
  } catch (error) {
    // A refusal does not tell the browser to forget the passkey (PublicKeyCredential.signalUnknownCredential):
    // the server answers the same 401 for a passkey it does not know and for one that failed a check, and a
    // browser told to forget a passkey that works would lose it for good.
    if (error instanceof ApiError && error.status === 401) {
      throw new PasskeySignInError();
    }

    throw error;
  }
}

/** The signed-in account's passkeys, oldest first, and which of them this session was signed in with. */
export async function fetchPasskeys(): Promise<PasskeyList> {
  return unwrapResponse<PasskeyList>(apiClient.GET('/api/User/me/passkeys'));
}

/**
 * Adds a passkey to the signed-in account, which gives its password for it, called `name`: the server checks
 * the password, the browser's prompt makes the passkey, and the server keeps it. Throws the browser's error
 * when the prompt was closed (`isCancelled`), and the server's refusal as an `ApiError`.
 */
export async function addPasskey(currentPassword: string, name: string): Promise<Passkey> {
  const ceremony = ceremonyOf<PublicKeyCredentialCreationOptionsJSON>(
    await unwrapResponse(apiClient.POST('/api/User/me/passkeys/ceremony', { body: { currentPassword } })),
  );
  const credential = await navigator.credentials.create({
    publicKey: PublicKeyCredential.parseCreationOptionsFromJSON(ceremony.options),
  });
  if (!(credential instanceof PublicKeyCredential)) {
    throw new Error('The browser made no passkey.');
  }

  return unwrapResponse<Passkey>(apiClient.POST('/api/User/me/passkeys', {
    body: { ceremonyId: ceremony.ceremonyId, credential: credential.toJSON(), name },
  }));
}

/** Renames one of the signed-in account's passkeys. */
export async function renamePasskey(passkeyId: string, name: string): Promise<void> {
  return unwrapNoContentResponse(apiClient.PUT('/api/User/me/passkeys/{passkeyId}/name', {
    params: { path: { passkeyId } },
    body: { name },
  }));
}

/** Removes one of the signed-in account's passkeys; every session it started ends at once. */
export async function removePasskey(passkeyId: string): Promise<void> {
  return unwrapNoContentResponse(apiClient.DELETE('/api/User/me/passkeys/{passkeyId}', { params: { path: { passkeyId } } }));
}

function ceremonyOf<TOptions>(answer: CeremonyAnswer): Ceremony<TOptions> {
  if (!answer.ceremonyId || !answer.options) {
    throw new Error('The server answered no ceremony.');
  }

  // EasyReasy.Auth writes WebAuthn's own JSON, which the API document describes as an open object.
  return { ceremonyId: answer.ceremonyId, options: answer.options as unknown as TOptions };
}
