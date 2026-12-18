// @vitest-environment happy-dom
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import { createPasskeySignInFlow, RENEW_AT, type PasskeySignInFlow } from './passkeySignInFlow';
import { getToken } from './session';
import { assertNoStrayRequests, fakeServer, installWebLocks, json, refreshedSession } from '../test/fakeServer';
import { installFakeWebAuthn, type FakeWebAuthn } from '../test/fakeWebAuthn';

const CEREMONY_PATH = '/api/auth/passkey/ceremony';
const SIGN_IN_PATH = '/api/auth/passkey';
const TIMEOUT = 300_000;

function ceremony(id: string): Response {
  return json(200, { ceremonyId: id, options: { challenge: `challenge-${id}`, timeout: TIMEOUT } });
}

describe('createPasskeySignInFlow', () => {
  let webAuthn: FakeWebAuthn;
  let picksAPasskey: (request: CredentialRequestOptions) => Promise<unknown>;
  let failures: string[];
  let flow: PasskeySignInFlow;

  beforeAll(() => {
    installWebLocks();
  });

  beforeEach(() => {
    vi.useFakeTimers();
    localStorage.clear();
    webAuthn = installFakeWebAuthn({ autofill: true });
    picksAPasskey = webAuthn.get.getMockImplementation()!;
    failures = [];
    flow = createPasskeySignInFlow((message) => failures.push(message));
  });

  afterEach(() => {
    flow.stop();
    vi.useRealTimers();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  /** From now on the browser's prompt waits, as suggestions do, until the page stops it. */
  function promptWaits(): void {
    webAuthn.get.mockImplementation((request: CredentialRequestOptions) => new Promise((_, reject) => {
      request.signal?.addEventListener('abort', () => reject(new DOMException('The page stopped the request.', 'AbortError')));
    }));
  }

  /** The next prompt answers with a passkey the person picked, after which prompts wait. */
  function nextPromptPicksAPasskey(): void {
    promptWaits();
    webAuthn.get.mockImplementationOnce(picksAPasskey);
  }

  /** What each prompt the browser was asked for asked: its ceremony's challenge and whether it was the suggestions. */
  function prompts(): { challenge: string; conditional: boolean }[] {
    return webAuthn.get.mock.calls.map((call) => {
      const request = call[0] as CredentialRequestOptions;
      return {
        challenge: (request.publicKey as unknown as { parsed: { challenge: string } }).parsed.challenge,
        conditional: request.mediation === 'conditional',
      };
    });
  }

  it('offers the first ceremony as suggestions, and says the server takes passkeys', async () => {
    fakeServer({ [CEREMONY_PATH]: [ceremony('1')] });
    promptWaits();

    expect(await flow.start()).toBe(true);

    await vi.waitFor(() => expect(prompts()).toEqual([{ challenge: 'challenge-1', conditional: true }]));
    expect(failures).toEqual([]);
  });

  it('says the server takes no passkeys when it begins no ceremony, and offers nothing', async () => {
    fakeServer({ [CEREMONY_PATH]: [json(500, { message: 'Down' })] });

    expect(await flow.start()).toBe(false);

    expect(webAuthn.get).not.toHaveBeenCalled();
  });

  it('asks for a new ceremony once the one offered nears its timeout', async () => {
    const seen = fakeServer({ [CEREMONY_PATH]: [ceremony('1'), ceremony('2')] });
    promptWaits();
    await flow.start();
    await vi.waitFor(() => expect(prompts()).toHaveLength(1));

    // A second either side: waiting for the first prompt moved the clock on a little already.
    await vi.advanceTimersByTimeAsync(TIMEOUT * RENEW_AT - 1_000);
    expect(seen).toHaveLength(1);

    await vi.advanceTimersByTimeAsync(2_000);
    await vi.waitFor(() => expect(prompts()).toEqual([
      { challenge: 'challenge-1', conditional: true },
      { challenge: 'challenge-2', conditional: true },
    ]));
    expect(failures).toEqual([]);
  });

  it('reports a picked passkey the server refuses, and offers new suggestions', async () => {
    fakeServer({ [CEREMONY_PATH]: [ceremony('1'), ceremony('2')], [SIGN_IN_PATH]: [json(401, { message: 'That passkey did not sign you in.' })] });
    nextPromptPicksAPasskey();

    await flow.start();

    await vi.waitFor(() => expect(prompts()).toHaveLength(2));
    expect(prompts()[1]).toEqual({ challenge: 'challenge-2', conditional: true });
    expect(failures).toEqual(['That passkey did not sign you in. Try again, or use your password.']);
  });

  it('reports the server\'s own answer when a picked passkey fails for another reason', async () => {
    fakeServer({ [CEREMONY_PATH]: [ceremony('1'), ceremony('2')], [SIGN_IN_PATH]: [json(429, { message: 'Too many requests. Wait a minute.' })] });
    nextPromptPicksAPasskey();

    await flow.start();

    await vi.waitFor(() => expect(failures).toEqual(['Too many requests. Wait a minute.']));
  });

  it('signs in with a picked passkey and offers nothing more', async () => {
    const seen = fakeServer({ [CEREMONY_PATH]: [ceremony('1')], [SIGN_IN_PATH]: [json(200, refreshedSession)] });
    nextPromptPicksAPasskey();

    await flow.start();

    await vi.waitFor(() => expect(getToken()).toBe('second-token'));
    await vi.advanceTimersByTimeAsync(TIMEOUT);
    expect(seen.map((request) => request.url)).toEqual([CEREMONY_PATH, SIGN_IN_PATH]);
    expect(failures).toEqual([]);
  });

  it('says nothing when the browser refuses the suggestions at once, and offers no more', async () => {
    const seen = fakeServer({ [CEREMONY_PATH]: [ceremony('1')] });
    promptWaits();
    webAuthn.get.mockRejectedValueOnce(new DOMException('Not on this origin.', 'SecurityError'));

    await flow.start();

    await vi.waitFor(() => expect(webAuthn.get).toHaveBeenCalledTimes(1));
    await vi.advanceTimersByTimeAsync(TIMEOUT);
    expect(seen).toHaveLength(1);
    expect(failures).toEqual([]);
  });

  it('stops offering when the page closes', async () => {
    const seen = fakeServer({ [CEREMONY_PATH]: [ceremony('1')] });
    promptWaits();
    await flow.start();
    await vi.waitFor(() => expect(prompts()).toHaveLength(1));

    flow.stop();

    const [request] = webAuthn.get.mock.calls[0] as [CredentialRequestOptions];
    expect(request.signal?.aborted).toBe(true);
    await vi.advanceTimersByTimeAsync(TIMEOUT);
    expect(seen).toHaveLength(1);
  });

  it('offers nothing when the page closes while the first ceremony is still being begun', async () => {
    let answer: (response: Response) => void = () => {};
    const seen = fakeServer({ [CEREMONY_PATH]: [() => new Promise<Response>((resolve) => { answer = resolve; })] });
    promptWaits();
    const started = flow.start();
    await vi.waitFor(() => expect(seen).toHaveLength(1));

    flow.stop();
    answer(ceremony('1'));
    await started;

    await vi.advanceTimersByTimeAsync(TIMEOUT);
    expect(webAuthn.get).not.toHaveBeenCalled();
    expect(seen).toHaveLength(1);
  });

  describe('the button', () => {
    it('takes over from the suggestions and signs in with the passkey picked in the prompt', async () => {
      const seen = fakeServer({ [CEREMONY_PATH]: [ceremony('1'), ceremony('2')], [SIGN_IN_PATH]: [json(200, refreshedSession)] });
      promptWaits();
      await flow.start();
      await vi.waitFor(() => expect(prompts()).toHaveLength(1));
      nextPromptPicksAPasskey();

      await flow.signIn();

      const [suggestions] = webAuthn.get.mock.calls[0] as [CredentialRequestOptions];
      expect(suggestions.signal?.aborted).toBe(true);
      expect(prompts()[1]).toEqual({ challenge: 'challenge-2', conditional: false });
      expect(getToken()).toBe('second-token');
      await vi.advanceTimersByTimeAsync(TIMEOUT);
      expect(seen.map((request) => request.url)).toEqual([CEREMONY_PATH, CEREMONY_PATH, SIGN_IN_PATH]);
    });

    it('says nothing when the person closes the prompt, and offers the suggestions again', async () => {
      fakeServer({ [CEREMONY_PATH]: [ceremony('1'), ceremony('2')] });
      promptWaits();
      webAuthn.get.mockRejectedValueOnce(new DOMException('The person closed the prompt.', 'NotAllowedError'));

      await flow.signIn();

      await vi.waitFor(() => expect(prompts()).toEqual([
        { challenge: 'challenge-1', conditional: false },
        { challenge: 'challenge-2', conditional: true },
      ]));
      expect(failures).toEqual([]);
    });

    it('reports a browser that cannot use a passkey here', async () => {
      fakeServer({ [CEREMONY_PATH]: [ceremony('1'), ceremony('2')] });
      promptWaits();
      webAuthn.get.mockRejectedValueOnce(new DOMException('Not on this origin.', 'SecurityError'));

      await flow.signIn();

      expect(failures).toEqual(['This browser could not use a passkey here. Try again, or use your password.']);
    });

    it('reports the server\'s answer when it begins no ceremony', async () => {
      fakeServer({ [CEREMONY_PATH]: [json(429, { message: 'Too many requests. Wait a minute.' })] });

      await flow.signIn();

      expect(failures).toEqual(['Too many requests. Wait a minute.']);
      expect(webAuthn.get).not.toHaveBeenCalled();
    });
  });
});
