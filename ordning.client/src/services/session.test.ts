// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { clearSession, getExpiresAt, getRefreshToken, getToken, hasSession, saveSession, subscribeToSession, type AuthResponse } from './session';
import { firstSession, refreshedSession } from '../test/fakeServer';

describe('session', () => {
  const unsubscribes: (() => void)[] = [];

  function listen(): (string | null)[] {
    const heard: (string | null)[] = [];
    unsubscribes.push(subscribeToSession((token) => heard.push(token)));
    return heard;
  }

  /** Changes the storage as another tab does, which this tab hears of only as a storage event. */
  function changeInAnotherTab(change: () => void, key: string | null): void {
    change();
    window.dispatchEvent(new StorageEvent('storage', { key, storageArea: localStorage }));
  }

  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
  });

  afterEach(() => {
    for (const unsubscribe of unsubscribes.splice(0)) {
      unsubscribe();
    }
  });

  it.each<[string, AuthResponse]>([
    ['its refresh token', { token: 'second-token', expiresAt: refreshedSession.expiresAt }],
    ['its expiry', { token: 'second-token', refreshToken: 'second-refresh' }],
  ])('refuses an answer without %s, keeping the session it had', (_, answer) => {
    expect(() => saveSession(answer)).toThrow('without the session\'s tokens and their expiry');

    expect(getToken()).toBe('first-token');
    expect(getExpiresAt()).toEqual(new Date(firstSession.expiresAt!));
    expect(getRefreshToken()).toBe('first-refresh');
  });

  it('keeps when the access token runs out, until the session ends', () => {
    expect(getExpiresAt()).toEqual(new Date(firstSession.expiresAt!));

    clearSession();

    expect(getExpiresAt()).toBeNull();
    expect(localStorage.length).toBe(0);
  });

  it('counts tokens without their expiry as no session', () => {
    localStorage.removeItem('auth_expires_at');

    expect(hasSession()).toBe(false);
    expect(getExpiresAt()).toBeNull();
  });

  it('tells every listener of each change, once', () => {
    const first = listen();
    const second = listen();

    saveSession(refreshedSession);
    saveSession(refreshedSession);
    clearSession();
    clearSession();

    expect(first).toEqual(['second-token', null]);
    expect(second).toEqual(['second-token', null]);
  });

  it('follows another tab refreshing the session', () => {
    const heard = listen();

    changeInAnotherTab(() => {
      localStorage.setItem('auth_token', 'other-tab-token');
      localStorage.setItem('auth_refresh_token', 'other-tab-refresh');
    }, 'auth_token');

    expect(heard).toEqual(['other-tab-token']);
  });

  it('follows another tab signing out', () => {
    const heard = listen();

    changeInAnotherTab(() => localStorage.clear(), null);

    expect(heard).toEqual([null]);
    expect(hasSession()).toBe(false);
  });
});
