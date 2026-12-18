// @vitest-environment happy-dom
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import { authFetch } from './authFetch';
import { clearSession, getRefreshToken, getToken, saveSession } from './session';
import { assertNoStrayRequests, fakeServer, firstSession, fromNow, installWebLocks, json, refreshedSession, refused, type Answer } from '../test/fakeServer';

describe('authFetch', () => {
  beforeAll(() => {
    installWebLocks();
  });

  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  it('sends the access token as a Bearer header, never in the URL', async () => {
    const seen = fakeServer({ '/api/Item': [json(200, [])] });

    await authFetch('/api/Item');

    expect(seen).toEqual([{ url: '/api/Item', method: 'GET', authorization: 'Bearer first-token', body: '' }]);
  });

  it('refreshes on a 401 with the refresh token, keeps the new one, and sends the request again, body and all', async () => {
    const seen = fakeServer({
      '/api/User/me/password': [refused(), new Response(null, { status: 204 })],
      '/api/auth/refresh': [json(200, refreshedSession)],
    });

    const response = await authFetch('/api/User/me/password', { method: 'PUT', body: '{"newPassword":"x"}' });

    expect(response.status).toBe(204);
    expect(seen).toEqual([
      { url: '/api/User/me/password', method: 'PUT', authorization: 'Bearer first-token', body: '{"newPassword":"x"}' },
      { url: '/api/auth/refresh', method: 'POST', authorization: null, body: '{"refreshToken":"first-refresh"}' },
      { url: '/api/User/me/password', method: 'PUT', authorization: 'Bearer second-token', body: '{"newPassword":"x"}' },
    ]);
    expect(getToken()).toBe('second-token');
    expect(getRefreshToken()).toBe('second-refresh');
  });

  describe('with the access token\'s expiry passed', () => {
    beforeEach(() => {
      saveSession({ ...firstSession, expiresAt: fromNow(-1_000) });
    });

    it('refreshes before sending, and sends the new token', async () => {
      const seen = fakeServer({ '/api/Item': [json(200, [])], '/api/auth/refresh': [json(200, refreshedSession)] });

      const response = await authFetch('/api/Item');

      expect(response.status).toBe(200);
      expect(seen.map((request) => `${request.url} ${request.authorization}`)).toEqual(['/api/auth/refresh null', '/api/Item Bearer second-token']);
    });

    it('sends no token once that refresh ends the session', async () => {
      const seen = fakeServer({ '/api/Item': [refused()], '/api/auth/refresh': [refused(401)] });

      const response = await authFetch('/api/Item');

      expect(response.status).toBe(401);
      expect(seen.map((request) => `${request.url} ${request.authorization}`)).toEqual(['/api/auth/refresh null', '/api/Item null']);
      expect(getToken()).toBeNull();
    });

    it('sends the token it holds when that refresh cannot be had now, for the server to judge', async () => {
      const seen = fakeServer({ '/api/Item': [json(200, [])], '/api/auth/refresh': [refused(502)] });

      const response = await authFetch('/api/Item');

      expect(response.status).toBe(200);
      expect(seen.map((request) => `${request.url} ${request.authorization}`)).toEqual(['/api/auth/refresh null', '/api/Item Bearer first-token']);
    });

    it('signs in without refreshing the session it replaces', async () => {
      const seen = fakeServer({ '/api/auth/login': [json(200, refreshedSession)] });

      await authFetch('/api/auth/login', { method: 'POST', body: '{}' });

      expect(seen.map((request) => `${request.url} ${request.authorization}`)).toEqual(['/api/auth/login null']);
    });
  });

  it('spends the refresh token once when two requests are refused at once, and sends both again with the new token', async () => {
    // The refresh is answered only once both requests have been refused, so the two overlap.
    let bothRefused!: () => void;
    const both = new Promise<void>((resolve) => {
      bothRefused = resolve;
    });
    let refusals = 0;
    const refuse = (): Response => {
      refusals += 1;
      if (refusals === 2) {
        bothRefused();
      }
      return refused();
    };
    const seen = fakeServer({
      '/api/Item': [refuse, refuse, json(200, [])],
      '/api/auth/refresh': [async () => {
        await both;
        return json(200, refreshedSession);
      }],
    });

    const responses = await Promise.all([authFetch('/api/Item'), authFetch('/api/Item')]);

    expect(responses.map((response) => response.status)).toEqual([200, 200]);
    expect(seen.filter((request) => request.url === '/api/auth/refresh')).toHaveLength(1);
    expect(seen.filter((request) => request.url === '/api/Item').map((request) => request.authorization)).toEqual([
      'Bearer first-token',
      'Bearer first-token',
      'Bearer second-token',
      'Bearer second-token',
    ]);
  });

  it('sends the request again with the token another tab put in place, without refreshing', async () => {
    const seen = fakeServer({
      '/api/Item': [() => {
        // As another tab's refresh would, in the storage every tab shares.
        saveSession(refreshedSession);
        return refused();
      }, json(200, [])],
    });

    const response = await authFetch('/api/Item');

    expect(response.status).toBe(200);
    expect(seen.map((request) => request.authorization)).toEqual(['Bearer first-token', 'Bearer second-token']);
  });

  it.each([400, 401, 403])('ends the session when the server refuses the refresh with a %i', async (status) => {
    fakeServer({ '/api/Item': [refused()], '/api/auth/refresh': [refused(status)] });

    const response = await authFetch('/api/Item');

    expect(response.status).toBe(401);
    expect(getToken()).toBeNull();
    expect(getRefreshToken()).toBeNull();
  });

  it.each<[string, () => Answer]>([
    ['the server out of reach', () => 'unreachable'],
    ['the server failing', () => refused(502)],
    ['the server limiting', () => refused(429)],
  ])('keeps the session when the refresh cannot be had now: %s', async (_, answer) => {
    fakeServer({ '/api/Item': [refused()], '/api/auth/refresh': [answer()] });

    const response = await authFetch('/api/Item');

    expect(response.status).toBe(401);
    expect(getToken()).toBe('first-token');
    expect(getRefreshToken()).toBe('first-refresh');
  });

  it('asks the server for no refresh when there is no session', async () => {
    clearSession();
    const seen = fakeServer({ '/api/Item': [refused()] });

    const response = await authFetch('/api/Item');

    expect(response.status).toBe(401);
    expect(seen).toEqual([{ url: '/api/Item', method: 'GET', authorization: null, body: '' }]);
  });

  it('keeps the session as it was when the refresh is answered without its tokens', async () => {
    fakeServer({ '/api/Item': [refused()], '/api/auth/refresh': [json(200, { token: 'second-token' })] });

    await expect(authFetch('/api/Item')).rejects.toThrow('without the session\'s tokens');

    expect(getToken()).toBe('first-token');
    expect(getRefreshToken()).toBe('first-refresh');
  });

  it('ends the session when the request is refused again with the new token', async () => {
    fakeServer({ '/api/Item': [refused()], '/api/auth/refresh': [json(200, refreshedSession)] });

    const response = await authFetch('/api/Item');

    expect(response.status).toBe(401);
    expect(getToken()).toBeNull();
    expect(getRefreshToken()).toBeNull();
  });

  it('leaves a refused sign-in to the sign-in page, without refreshing', async () => {
    const seen = fakeServer({ '/api/auth/login': [refused()] });

    const response = await authFetch('/api/auth/login', { method: 'POST', body: '{}' });

    expect(response.status).toBe(401);
    expect(seen.map((request) => request.url)).toEqual(['/api/auth/login']);
    expect(getToken()).toBe('first-token');
  });

  it('passes a 401 without a bearer challenge, a wrong current password, through without refreshing, still signed in', async () => {
    const seen = fakeServer({ '/api/User/me/password': [json(401, { message: 'The current password is not right.' })] });

    const response = await authFetch('/api/User/me/password', { method: 'PUT', body: '{}' });

    expect(response.status).toBe(401);
    expect(seen.map((request) => request.url)).toEqual(['/api/User/me/password']);
    expect(getToken()).toBe('first-token');
    expect(getRefreshToken()).toBe('first-refresh');
  });

  it('keeps the session when the request sent again is refused without a bearer challenge', async () => {
    fakeServer({
      '/api/User/me/password': [refused(), json(401, { message: 'The current password is not right.' })],
      '/api/auth/refresh': [json(200, refreshedSession)],
    });

    const response = await authFetch('/api/User/me/password', { method: 'PUT', body: '{}' });

    expect(response.status).toBe(401);
    expect(getToken()).toBe('second-token');
  });
});
