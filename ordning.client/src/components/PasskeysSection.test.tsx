// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { PasskeysSection } from './PasskeysSection';
import { AuthProvider } from '../contexts/AuthContext';
import { PASSKEY_NAME_MAXIMUM_LENGTH } from '../lib/userFields';
import { hasSession, saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json } from '../test/fakeServer';
import { installFakeWebAuthn, type FakeWebAuthn } from '../test/fakeWebAuthn';

const LIST_PATH = '/api/User/me/passkeys';

const phone = { id: 'passkey-phone', name: 'Safari on iPhone', createdAt: '2026-11-01T10:00:00Z', lastUsedAt: null };
const laptop = { id: 'passkey-laptop', name: 'Chrome on Mac', createdAt: '2026-11-02T10:00:00Z', lastUsedAt: '2026-12-01T10:00:00Z' };

function listOf(passkeys: (typeof phone | typeof laptop)[], sessionPasskeyId: string | null): Response {
  return json(200, { passkeys, sessionPasskeyId });
}

function noContent(): Response {
  return new Response(null, { status: 204 });
}

describe('PasskeysSection', () => {
  let webAuthn: FakeWebAuthn;

  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
    webAuthn = installFakeWebAuthn();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  function renderSection(): void {
    render(<AuthProvider><PasskeysSection /></AuthProvider>);
  }

  it('lists each passkey, and names the one this session signed in with', async () => {
    fakeServer({ [LIST_PATH]: [listOf([phone, laptop], phone.id)] });

    renderSection();

    expect(await screen.findByText(phone.name)).toBeTruthy();
    expect(screen.getByText(laptop.name)).toBeTruthy();
    expect(screen.getAllByText(/Signed in here/)).toHaveLength(1);
    expect(screen.getByText(/Signed in here/).parentElement?.textContent).toContain(phone.name);
  });

  it('warns before removing the passkey this session signed in with, then signs this browser out', async () => {
    const seen = fakeServer({
      [LIST_PATH]: [listOf([phone, laptop], phone.id)],
      [`${LIST_PATH}/${phone.id}`]: [noContent()],
      '/api/auth/logout': [noContent()],
    });
    renderSection();

    await userEvent.click(await screen.findByRole('button', { name: `Remove the passkey ${phone.name}` }));
    expect(screen.getByText(/You signed in here with it, so this browser is signed out too/)).toBeTruthy();
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }));

    await waitFor(() => expect(hasSession()).toBe(false));
    await waitFor(() => expect(seen.map((request) => `${request.method} ${request.url}`)).toEqual([
      `GET ${LIST_PATH}`,
      `DELETE ${LIST_PATH}/${phone.id}`,
      'POST /api/auth/logout',
    ]));
  });

  it('removes another passkey and stays signed in, reading the list again', async () => {
    const seen = fakeServer({
      [LIST_PATH]: [listOf([phone, laptop], phone.id), listOf([phone], phone.id)],
      [`${LIST_PATH}/${laptop.id}`]: [noContent()],
    });
    renderSection();

    await userEvent.click(await screen.findByRole('button', { name: `Remove the passkey ${laptop.name}` }));
    expect(screen.getByText(/It stops signing you in/)).toBeTruthy();
    await userEvent.click(screen.getByRole('button', { name: 'Remove' }));

    await waitFor(() => expect(screen.queryByText(laptop.name)).toBeNull());
    expect(hasSession()).toBe(true);
    expect(seen.map((request) => `${request.method} ${request.url}`)).toEqual([
      `GET ${LIST_PATH}`,
      `DELETE ${LIST_PATH}/${laptop.id}`,
      `GET ${LIST_PATH}`,
    ]);
  });

  describe('adding a passkey', () => {
    it('says nothing when the person closes the browser\'s prompt, and keeps the form open', async () => {
      fakeServer({
        [LIST_PATH]: [listOf([], null)],
        [`${LIST_PATH}/ceremony`]: [json(200, { ceremonyId: 'ceremony-1', options: { challenge: 'challenge-1' } })],
      });
      webAuthn.create.mockRejectedValueOnce(new DOMException('The person closed the prompt.', 'NotAllowedError'));
      renderSection();

      await userEvent.click(await screen.findByRole('button', { name: 'Add passkey' }));
      await userEvent.type(screen.getByLabelText('Current Password'), 'correct horse');
      await userEvent.click(screen.getByRole('button', { name: 'Continue' }));

      await waitFor(() => expect(webAuthn.create).toHaveBeenCalledTimes(1));
      await waitFor(() => expect((screen.getByRole('button', { name: 'Continue' }) as HTMLButtonElement).disabled).toBe(false));
      expect(screen.queryByText(/Could not add the passkey/)).toBeNull();
      expect(screen.queryByText(/closed the prompt/)).toBeNull();
    });

    it('keeps the name to the length the server takes, before the browser makes the passkey', async () => {
      fakeServer({ [LIST_PATH]: [listOf([], null)] });
      renderSection();

      await userEvent.click(await screen.findByRole('button', { name: 'Add passkey' }));

      expect((screen.getByLabelText('Name') as HTMLInputElement).maxLength).toBe(PASSKEY_NAME_MAXIMUM_LENGTH);
    });
  });
});
