import type { components, paths } from '../types/api';

export type AuthResponse = components['schemas']['AuthResponse'];

// The session's own endpoints, as the generated paths name them: a renamed one fails the type check.
export const LOGIN_PATH = '/api/auth/login' satisfies keyof paths;
export const REFRESH_PATH = '/api/auth/refresh' satisfies keyof paths;
export const LOGOUT_PATH = '/api/auth/logout' satisfies keyof paths;
export const PASSKEY_CEREMONY_PATH = '/api/auth/passkey/ceremony' satisfies keyof paths;
export const PASSKEY_SIGN_IN_PATH = '/api/auth/passkey' satisfies keyof paths;

const TOKEN_STORAGE_KEY = 'auth_token';
const EXPIRES_AT_STORAGE_KEY = 'auth_expires_at';
const REFRESH_TOKEN_STORAGE_KEY = 'auth_refresh_token';
const STORAGE_KEYS: readonly string[] = [TOKEN_STORAGE_KEY, EXPIRES_AT_STORAGE_KEY, REFRESH_TOKEN_STORAGE_KEY];

/** What a session listener hears: the access token now in force, or null once signed out. */
export type SessionListener = (token: string | null) => void;

const listeners = new Set<SessionListener>();
let announced: string | null = currentToken();

/**
 * Hears every change of this browser's session, made in this tab or another: a sign-in, a refreshed
 * token and a sign-out, each once. Answers the unsubscribe.
 */
export function subscribeToSession(listener: SessionListener): () => void {
  listeners.add(listener);
  return () => listeners.delete(listener);
}

// Every tab keeps the one session in the storage they share, so another tab's sign-in, refresh or
// sign-out reaches this one as the storage changing.
window.addEventListener('storage', (event) => {
  if (event.storageArea === localStorage && (event.key === null || STORAGE_KEYS.includes(event.key))) {
    announceChange();
  }
});

function announceChange(): void {
  const token = currentToken();
  if (token === announced) {
    return;
  }

  announced = token;
  for (const listener of listeners) {
    listener(token);
  }
}

function currentToken(): string | null {
  return hasSession() ? getToken() : null;
}

/**
 * Starts or continues the session with the tokens the server issued and when the access token runs out,
 * answering the access token. The library's document marks each of the three optional, so an answer
 * missing one is refused and changes nothing.
 */
export function saveSession(response: AuthResponse): string {
  const { token, expiresAt, refreshToken } = response;
  if (!token || !expiresAt || !refreshToken) {
    throw new Error('The server answered without the session\'s tokens and their expiry.');
  }

  localStorage.setItem(TOKEN_STORAGE_KEY, token);
  localStorage.setItem(EXPIRES_AT_STORAGE_KEY, expiresAt);
  localStorage.setItem(REFRESH_TOKEN_STORAGE_KEY, refreshToken);
  announceChange();
  return token;
}

/** Ends the session on this browser, in every tab; the server is not told (`signOut` tells it). */
export function clearSession(): void {
  localStorage.removeItem(REFRESH_TOKEN_STORAGE_KEY);
  localStorage.removeItem(TOKEN_STORAGE_KEY);
  localStorage.removeItem(EXPIRES_AT_STORAGE_KEY);
  announceChange();
}

/**
 * Whether this browser is signed in: whether it holds a refresh token and when its access token runs
 * out. An access token that has run out ends nothing; the next request refreshes it.
 */
export function hasSession(): boolean {
  return localStorage.getItem(REFRESH_TOKEN_STORAGE_KEY) !== null && localStorage.getItem(EXPIRES_AT_STORAGE_KEY) !== null;
}

export function getToken(): string | null {
  return localStorage.getItem(TOKEN_STORAGE_KEY);
}

export function getRefreshToken(): string | null {
  return localStorage.getItem(REFRESH_TOKEN_STORAGE_KEY);
}

/** When the access token in force runs out, as the server said when it issued it; null when signed out. */
export function getExpiresAt(): Date | null {
  const expiresAt = localStorage.getItem(EXPIRES_AT_STORAGE_KEY);
  return expiresAt !== null && hasSession() ? new Date(expiresAt) : null;
}
