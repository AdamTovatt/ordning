// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import toast, { Toaster } from 'react-hot-toast';
import { ChangePasswordSection } from './ChangePasswordSection';
import { saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json } from '../test/fakeServer';

const PASSWORD_PATH = '/api/User/me/password';
const LIST_PATH = '/api/User/me/passkeys';

describe('ChangePasswordSection', () => {
  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
  });

  afterEach(() => {
    toast.remove();
    cleanup();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  async function changePassword(): Promise<void> {
    render(<><Toaster /><ChangePasswordSection /></>);
    await userEvent.type(screen.getByLabelText('Current Password'), 'correct horse');
    await userEvent.type(screen.getByLabelText('New Password'), 'battery staple');
    await userEvent.type(screen.getByLabelText('Confirm Password'), 'battery staple');
    await userEvent.click(screen.getByRole('button', { name: 'Update Password' }));
  }

  it('names the passkeys that still sign in once the password is changed', async () => {
    const seen = fakeServer({
      [PASSWORD_PATH]: [new Response(null, { status: 204 })],
      [LIST_PATH]: [json(200, {
        passkeys: [{ id: 'passkey-phone', name: 'Safari on iPhone', createdAt: '2026-11-01T10:00:00Z', lastUsedAt: null }],
        sessionPasskeyId: null,
      })],
    });

    await changePassword();

    expect(await screen.findByText(/Your passkey "Safari on iPhone" still signs you in/)).toBeTruthy();
    expect(seen.map((request) => `${request.method} ${request.url}`)).toEqual([`PUT ${PASSWORD_PATH}`, `GET ${LIST_PATH}`]);
  });

  it('still points to the passkeys when they cannot be read after the change', async () => {
    fakeServer({ [PASSWORD_PATH]: [new Response(null, { status: 204 })], [LIST_PATH]: [json(500, { message: 'Down' })] });

    await changePassword();

    expect(await screen.findByText(/Any passkey of yours still signs you in/)).toBeTruthy();
  });
});
