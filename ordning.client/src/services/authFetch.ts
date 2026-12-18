import { refreshSession } from './refresh';
import { clearSession, getExpiresAt, getToken, LOGIN_PATH, LOGOUT_PATH, PASSKEY_CEREMONY_PATH, PASSKEY_SIGN_IN_PATH, REFRESH_PATH } from './session';

// The session's own calls, which carry what they need in their bodies: sent as they are, without the
// access token, and answered on their own terms, never refreshed and sent again. A sign-in's 401 is a
// wrong password or a passkey refused, never this browser's session.
const SESSION_PATHS: readonly string[] = [LOGIN_PATH, REFRESH_PATH, LOGOUT_PATH, PASSKEY_CEREMONY_PATH, PASSKEY_SIGN_IN_PATH];

/**
 * How the page reaches the server, with its session; the typed client is built on it. It sends the access
 * token as a Bearer header, refreshing it first (`refreshSession`) once its expiry has passed. When the server
 * refuses the session (`refusesTheSession`) it sends the request again with the token a refresh gives, and a
 * second refusal ends the session. Any other answer, a wrong current password's 401 included, is the caller's.
 */
export async function authFetch(input: RequestInfo | URL, init?: RequestInit): Promise<Response> {
  const request = new Request(input, init);
  if (isSessionPath(request)) {
    return await fetch(request);
  }

  const retry = request.clone();
  const sent = await tokenInForce();

  const response = await fetch(withToken(request, sent));
  if (!refusesTheSession(response)) {
    return response;
  }

  const refresh = await refreshSession(sent);
  if (refresh.outcome !== 'refreshed') {
    return response;
  }

  const retried = await fetch(withToken(retry, refresh.token));
  if (refusesTheSession(retried)) {
    clearSession();
  }

  return retried;
}

/**
 * Whether the server refused the request's session: a 401 with a bearer challenge, which the server sends for
 * a missing, refused or ended access token. A 401 without one refuses something else the request carried,
 * such as a wrong current password, and the session stands.
 */
function refusesTheSession(response: Response): boolean {
  return response.status === 401 && /^bearer\b/i.test(response.headers.get('WWW-Authenticate') ?? '');
}

/**
 * The access token to send: the one held while its expiry is ahead, else the one a refresh gives. With the
 * session over it is none; with the refresh unavailable, the one held, for the server to judge.
 */
async function tokenInForce(): Promise<string | null> {
  const token = getToken();
  const expiresAt = getExpiresAt();
  if (expiresAt === null || expiresAt.getTime() > Date.now()) {
    return token;
  }

  const refresh = await refreshSession(token);
  switch (refresh.outcome) {
    case 'refreshed':
      return refresh.token;
    case 'ended':
      return null;
    case 'unavailable':
      return token;
  }
}

function withToken(request: Request, token: string | null): Request {
  if (token !== null) {
    request.headers.set('Authorization', `Bearer ${token}`);
  }

  return request;
}

function isSessionPath(request: Request): boolean {
  return SESSION_PATHS.includes(new URL(request.url, window.location.origin).pathname);
}
