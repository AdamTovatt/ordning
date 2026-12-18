// @vitest-environment happy-dom
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from './apiClient';
import { addPasskey, beginPasskeySignIn, PasskeySignInError, removePasskey, renamePasskey, signInWithPasskey } from './passkeyService';
import { getRefreshToken, getToken, hasSession, saveSession } from './session';
import { assertNoStrayRequests, fakeServer, firstSession, installWebLocks, json, refreshedSession } from '../test/fakeServer';
import { installFakeWebAuthn, promptAnswer, type FakeWebAuthn } from '../test/fakeWebAuthn';

const signInCeremony = { ceremonyId: 'sign-in-ceremony', options: { challenge: 'abc', timeout: 300_000 } };
const addingCeremony = { ceremonyId: 'adding-ceremony', options: { challenge: 'def', user: { name: 'ada@example.com' } } };
const passkey = { id: 'passkey-1', name: 'Firefox on Linux', createdAt: '2026-12-18T12:00:00Z', lastUsedAt: null };

describe('passkeyService', () => {
  let webAuthn: FakeWebAuthn;

  beforeAll(() => {
    installWebLocks();
  });

  beforeEach(() => {
    localStorage.clear();
    webAuthn = installFakeWebAuthn();
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  describe('signing in', () => {
    it('begins a ceremony that names no account, sent without a session', async () => {
      saveSession(firstSession);
      const seen = fakeServer({ '/api/auth/passkey/ceremony': [json(200, signInCeremony)] });

      const ceremony = await beginPasskeySignIn();

      expect(ceremony).toEqual(signInCeremony);
      expect(seen).toEqual([{ url: '/api/auth/passkey/ceremony', method: 'POST', authorization: null, body: '' }]);
    });

    it('starts the session the server answers, sending the browser\'s answer under the ceremony\'s id', async () => {
      const seen = fakeServer({ '/api/auth/passkey': [json(200, refreshedSession)] });

      await signInWithPasskey(signInCeremony);

      expect(webAuthn.get).toHaveBeenCalledWith({ publicKey: { parsed: signInCeremony.options }, mediation: undefined, signal: undefined });
      expect(seen).toEqual([{
        url: '/api/auth/passkey',
        method: 'POST',
        authorization: null,
        body: JSON.stringify({ ceremonyId: 'sign-in-ceremony', credential: promptAnswer }),
      }]);
      expect(getToken()).toBe('second-token');
      expect(getRefreshToken()).toBe('second-refresh');
    });

    it('offers the saved passkeys as suggestions when asked to, until the page stops it', async () => {
      fakeServer({ '/api/auth/passkey': [json(200, refreshedSession)] });
      const stop = new AbortController();

      await signInWithPasskey(signInCeremony, { conditional: true, signal: stop.signal });

      expect(webAuthn.get).toHaveBeenCalledWith({ publicKey: { parsed: signInCeremony.options }, mediation: 'conditional', signal: stop.signal });
    });

    it('throws PasskeySignInError when the server refuses, without refreshing a session or starting one', async () => {
      saveSession(firstSession);
      const seen = fakeServer({ '/api/auth/passkey': [json(401, { message: 'That passkey did not sign you in.' })] });

      await expect(signInWithPasskey(signInCeremony)).rejects.toBeInstanceOf(PasskeySignInError);

      expect(seen.map((request) => request.url)).toEqual(['/api/auth/passkey']);
      expect(getToken()).toBe('first-token');
    });

    it('throws any other answer of the server\'s as its ApiError, never as the passkey refused', async () => {
      fakeServer({ '/api/auth/passkey': [json(429, { message: 'Too many requests. Wait a minute.' })] });

      const failure = signInWithPasskey(signInCeremony);

      await expect(failure).rejects.not.toBeInstanceOf(PasskeySignInError);
      await expect(failure).rejects.toMatchObject({ name: 'ApiError', status: 429, message: 'Too many requests. Wait a minute.' });
    });

    it('throws the browser\'s error when the prompt is closed, asking the server nothing', async () => {
      const closed = new DOMException('The person closed the prompt.', 'NotAllowedError');
      webAuthn.get.mockRejectedValueOnce(closed);
      fakeServer({});

      await expect(signInWithPasskey(signInCeremony)).rejects.toBe(closed);

      expect(hasSession()).toBe(false);
    });
  });

  describe('the signed-in account\'s passkeys', () => {
    beforeEach(() => {
      saveSession(firstSession);
    });

    it('adds one with the password, sending the passkey the browser made under the ceremony\'s id and the name given', async () => {
      const seen = fakeServer({
        '/api/User/me/passkeys/ceremony': [json(200, addingCeremony)],
        '/api/User/me/passkeys': [json(200, passkey)],
      });

      const added = await addPasskey('correct horse', 'Firefox on Linux');

      expect(added).toEqual(passkey);
      expect(webAuthn.create).toHaveBeenCalledWith({ publicKey: { parsed: addingCeremony.options } });
      expect(seen).toEqual([
        { url: '/api/User/me/passkeys/ceremony', method: 'POST', authorization: 'Bearer first-token', body: JSON.stringify({ currentPassword: 'correct horse' }) },
        {
          url: '/api/User/me/passkeys',
          method: 'POST',
          authorization: 'Bearer first-token',
          body: JSON.stringify({ ceremonyId: 'adding-ceremony', credential: promptAnswer, name: 'Firefox on Linux' }),
        },
      ]);
    });

    it('throws a wrong password as the server\'s answer, still signed in, asking the browser for nothing', async () => {
      fakeServer({ '/api/User/me/passkeys/ceremony': [json(401, { message: 'The current password is not right.' })] });

      const failure = addPasskey('wrong', 'Firefox on Linux');

      await expect(failure).rejects.toBeInstanceOf(ApiError);
      await expect(failure).rejects.toMatchObject({ status: 401, message: 'The current password is not right.' });
      expect(webAuthn.create).not.toHaveBeenCalled();
      expect(getToken()).toBe('first-token');
    });

    it('renames one by its id', async () => {
      const seen = fakeServer({ '/api/User/me/passkeys/passkey-1/name': [new Response(null, { status: 204 })] });

      await renamePasskey('passkey-1', 'Work laptop');

      expect(seen).toEqual([{ url: '/api/User/me/passkeys/passkey-1/name', method: 'PUT', authorization: 'Bearer first-token', body: '{"name":"Work laptop"}' }]);
    });

    it('removes one by its id', async () => {
      const seen = fakeServer({ '/api/User/me/passkeys/passkey-1': [new Response(null, { status: 204 })] });

      await removePasskey('passkey-1');

      expect(seen).toEqual([{ url: '/api/User/me/passkeys/passkey-1', method: 'DELETE', authorization: 'Bearer first-token', body: '' }]);
    });
  });
});
