// @vitest-environment happy-dom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { isCancelled, passkeyAutofillSupported, passkeysSupported } from './webauthn';
import { installFakeWebAuthn } from '../test/fakeWebAuthn';

describe('webauthn', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('offers no passkey in a browser without WebAuthn', async () => {
    vi.stubGlobal('PublicKeyCredential', undefined);

    expect(passkeysSupported()).toBe(false);
    expect(await passkeyAutofillSupported()).toBe(false);
  });

  it('offers no passkey in a browser without the JSON helpers the ceremonies go through', () => {
    vi.stubGlobal('PublicKeyCredential', class {});

    expect(passkeysSupported()).toBe(false);
  });

  it('offers passkeys, and the suggestions only where the browser has them', async () => {
    installFakeWebAuthn({ autofill: false });
    expect(passkeysSupported()).toBe(true);
    expect(await passkeyAutofillSupported()).toBe(false);

    installFakeWebAuthn({ autofill: true });
    expect(await passkeyAutofillSupported()).toBe(true);
  });

  it.each(['NotAllowedError', 'AbortError'])('takes a %s as the person or the page stopping, not a failure', (name) => {
    expect(isCancelled(new DOMException('stopped', name))).toBe(true);
  });

  it('takes any other error as a failure', () => {
    expect(isCancelled(new DOMException('bad', 'SecurityError'))).toBe(false);
    expect(isCancelled(new Error('NotAllowedError'))).toBe(false);
  });
});
