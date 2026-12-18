import { apiClient, unwrapResponse } from './apiClient';
import { clearSession, getRefreshToken, LOGIN_PATH, LOGOUT_PATH, saveSession } from './session';

/** Signs in with the account's email and password; refused, it throws the server's answer as an `ApiError`. */
export async function signIn(email: string, password: string): Promise<void> {
  // The library's login request field is named `username`; the credential it carries is the email.
  saveSession(await unwrapResponse(apiClient.POST(LOGIN_PATH, { body: { username: email, password } })));
}

/**
 * Signs this browser out, and tells the server, which stops honouring its refresh token, so a copy left
 * anywhere is of no use. The browser is signed out whether or not the server could be reached.
 */
export async function signOut(): Promise<void> {
  const refreshToken = getRefreshToken();
  clearSession();
  if (refreshToken === null) {
    return;
  }

  try {
    await apiClient.POST(LOGOUT_PATH, { body: { refreshToken } });
  } catch {
    // Signed out here already; the refresh token runs out on its own.
  }
}
