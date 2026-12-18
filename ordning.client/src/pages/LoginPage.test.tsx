// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { LoginPage } from './LoginPage';
import { AuthProvider } from '../contexts/AuthContext';
import { hasSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, json, refreshedSession } from '../test/fakeServer';
import { installFakeWebAuthn, type FakeWebAuthn } from '../test/fakeWebAuthn';

const CEREMONY_PATH = '/api/auth/passkey/ceremony';
const SIGN_IN_PATH = '/api/auth/passkey';

function ceremony(id: string): Response {
  return json(200, { ceremonyId: id, options: { challenge: `challenge-${id}`, timeout: 300_000 } });
}

describe('LoginPage passkey sign-in', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  function renderLoginPage(): { unmount: () => void } {
    return render(
      <AuthProvider>
        <MemoryRouter initialEntries={['/login']}>
          <Routes>
            <Route path="/login" element={<LoginPage />} />
            <Route path="/dashboard" element={<p>The dashboard</p>} />
          </Routes>
        </MemoryRouter>
      </AuthProvider>,
    );
  }

  it('signs in with the passkey picked in the browser\'s prompt and goes on to the dashboard', async () => {
    installFakeWebAuthn();
    fakeServer({ [CEREMONY_PATH]: [ceremony('1'), ceremony('2')], [SIGN_IN_PATH]: [json(200, refreshedSession)] });
    renderLoginPage();

    await userEvent.click(await screen.findByRole('button', { name: 'Sign in with passkey' }));

    expect(await screen.findByText('The dashboard')).toBeTruthy();
    expect(hasSession()).toBe(true);
  });

  it('says why when the server refuses the passkey, and stays on the sign-in page', async () => {
    installFakeWebAuthn();
    fakeServer({ [CEREMONY_PATH]: [ceremony('1'), ceremony('2')], [SIGN_IN_PATH]: [json(401, { message: 'Refused' })] });
    renderLoginPage();

    await userEvent.click(await screen.findByRole('button', { name: 'Sign in with passkey' }));

    expect(await screen.findByText('That passkey did not sign you in. Try again, or use your password.')).toBeTruthy();
    expect(screen.queryByText('The dashboard')).toBeNull();
    expect(hasSession()).toBe(false);
  });

  it('offers no passkey button when the server begins no ceremony', async () => {
    installFakeWebAuthn();
    const seen = fakeServer({ [CEREMONY_PATH]: [json(500, { message: 'Down' })] });
    renderLoginPage();

    await waitFor(() => expect(seen).toHaveLength(1));
    await new Promise((resolve) => setTimeout(resolve, 0));

    expect(screen.queryByRole('button', { name: 'Sign in with passkey' })).toBeNull();
    expect(screen.getByRole('button', { name: 'Sign In' })).toBeTruthy();
  });

  it('stops offering the saved passkeys once the page closes', async () => {
    const webAuthn: FakeWebAuthn = installFakeWebAuthn({ autofill: true });
    webAuthn.get.mockImplementation((request: CredentialRequestOptions) => new Promise((_, reject) => {
      request.signal?.addEventListener('abort', () => reject(new DOMException('The page stopped the request.', 'AbortError')));
    }));
    fakeServer({ [CEREMONY_PATH]: [ceremony('1')] });
    const page = renderLoginPage();
    await waitFor(() => expect(webAuthn.get).toHaveBeenCalledTimes(1));

    page.unmount();

    const [suggestions] = webAuthn.get.mock.calls[0] as [CredentialRequestOptions];
    expect(suggestions.mediation).toBe('conditional');
    expect(suggestions.signal?.aborted).toBe(true);
  });
});
