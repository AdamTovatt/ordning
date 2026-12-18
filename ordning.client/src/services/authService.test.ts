// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from './apiClient';
import { signIn, signOut } from './authService';
import { getRefreshToken, getToken, hasSession, saveSession } from './session';
import { assertNoStrayRequests, fakeServer, firstSession, json, refused } from '../test/fakeServer';

describe('authService', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  it('signIn begins the session the server answers, sending the email as the username', async () => {
    const seen = fakeServer({ '/api/auth/login': [json(200, firstSession)] });

    await signIn('ada@example.com', 'correct horse');

    expect(seen).toEqual([{
      url: '/api/auth/login',
      method: 'POST',
      authorization: null,
      body: JSON.stringify({ username: 'ada@example.com', password: 'correct horse' }),
    }]);
    expect(getToken()).toBe('first-token');
    expect(getRefreshToken()).toBe('first-refresh');
  });

  it('signIn throws a refusal as an ApiError with its status, still signed out', async () => {
    fakeServer({ '/api/auth/login': [refused()] });

    const failure = signIn('ada@example.com', 'wrong');

    await expect(failure).rejects.toBeInstanceOf(ApiError);
    await expect(failure).rejects.toMatchObject({ status: 401 });
    expect(hasSession()).toBe(false);
  });

  it('signOut ends the session here and hands the server its refresh token to stop honouring', async () => {
    saveSession(firstSession);
    const seen = fakeServer({ '/api/auth/logout': [new Response(null, { status: 204 })] });

    await signOut();

    expect(hasSession()).toBe(false);
    expect(seen).toEqual([{ url: '/api/auth/logout', method: 'POST', authorization: null, body: '{"refreshToken":"first-refresh"}' }]);
  });

  it('signOut ends the session here even when the server is out of reach', async () => {
    saveSession(firstSession);
    fakeServer({ '/api/auth/logout': ['unreachable'] });

    await signOut();

    expect(hasSession()).toBe(false);
    expect(getToken()).toBeNull();
  });
});
