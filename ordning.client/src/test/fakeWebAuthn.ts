import { vi, type Mock } from 'vitest';

/** What a fake browser's passkey prompt answers with: its credential's JSON, as `toJSON()` writes it. */
export const promptAnswer = { id: 'credential-1', type: 'public-key', response: { clientDataJSON: 'data' } };

/** The browser's WebAuthn, as far as the page uses it; happy-dom has none. */
export interface FakeWebAuthn {
  /** `navigator.credentials.get`, answering a credential unless a test says otherwise. */
  get: Mock;
  /** `navigator.credentials.create`, answering a credential unless a test says otherwise. */
  create: Mock;
}

/**
 * Installs a browser that can make and use passkeys: `PublicKeyCredential` with the JSON helpers the
 * ceremonies go through (each answering the options it was given, marked parsed), and `navigator.credentials`
 * whose prompts answer `promptAnswer`.
 */
export function installFakeWebAuthn(options: { autofill?: boolean } = {}): FakeWebAuthn {
  class FakePublicKeyCredential {
    static parseRequestOptionsFromJSON(json: unknown): unknown {
      return { parsed: json };
    }

    static parseCreationOptionsFromJSON(json: unknown): unknown {
      return { parsed: json };
    }

    static isConditionalMediationAvailable(): Promise<boolean> {
      return Promise.resolve(options.autofill ?? false);
    }

    toJSON(): unknown {
      return promptAnswer;
    }
  }

  vi.stubGlobal('PublicKeyCredential', FakePublicKeyCredential);
  const fake: FakeWebAuthn = {
    get: vi.fn(async () => new FakePublicKeyCredential()),
    create: vi.fn(async () => new FakePublicKeyCredential()),
  };
  Object.defineProperty(navigator, 'credentials', { value: { get: fake.get, create: fake.create }, configurable: true });
  return fake;
}
