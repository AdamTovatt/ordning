import type { components } from '../types/api';
import { clearSession, getRefreshToken, getToken, REFRESH_PATH, saveSession, type AuthResponse } from './session';

type RefreshRequest = components['schemas']['RefreshRequest'];

// Held by one tab of this browser at a time while it refreshes: every tab holds the same refresh token,
// and the server takes a second use of one as theft and ends the session.
const REFRESH_LOCK = 'ordning-session-refresh';

/** How a refresh went: a token to send, the session over, or the server not answering the refresh now. */
export type Refresh =
  | { readonly outcome: 'refreshed'; readonly token: string }
  | { readonly outcome: 'ended' }
  | { readonly outcome: 'unavailable' };

/**
 * A token to send in place of `stale`, an access token the server refused or that ran out: the one another
 * request or tab has put in its place already, else a new one the refresh token buys. Only the server
 * refusing the refresh (a 400, 401 or 403), or there being no refresh token, ends the session. The server
 * away, failing or limiting leaves it as it is, for the next request to refresh.
 */
export async function refreshSession(stale: string | null): Promise<Refresh> {
  // Web Locks exist only in a secure context, the only one the page is served in: over HTTPS, or on
  // localhost in development. The lock settles as the callback's promise does.
  return await navigator.locks.request(REFRESH_LOCK, () => refreshUnlessReplaced(stale));
}

async function refreshUnlessReplaced(stale: string | null): Promise<Refresh> {
  const current = getToken();
  if (current !== null && current !== stale) {
    return { outcome: 'refreshed', token: current };
  }

  const refreshToken = getRefreshToken();
  if (refreshToken === null) {
    clearSession();
    return { outcome: 'ended' };
  }

  const request: RefreshRequest = { refreshToken };
  let response: Response;
  try {
    response = await fetch(REFRESH_PATH, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(request),
    });
  } catch {
    return { outcome: 'unavailable' };
  }

  if (response.status === 400 || response.status === 401 || response.status === 403) {
    clearSession();
    return { outcome: 'ended' };
  }

  if (!response.ok) {
    return { outcome: 'unavailable' };
  }

  // The server's document leaves the refresh's answer undescribed: it is the sign-in's.
  return { outcome: 'refreshed', token: saveSession((await response.json()) as AuthResponse) };
}
