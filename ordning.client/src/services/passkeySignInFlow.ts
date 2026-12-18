import { messageOf } from './apiClient';
import { beginPasskeySignIn, PasskeySignInError, signInWithPasskey, type SignInCeremony } from './passkeyService';
import { isCancelled, passkeyAutofillSupported } from '../lib/webauthn';

/** How one ceremony ended: signed in, failed and reported, or stopped short with nothing to report. */
type Outcome = 'signedIn' | 'failed' | 'stopped';

/**
 * How far into a ceremony's timeout the suggestions ask for a new one. The server lets a ceremony's challenge
 * go once its timeout has passed, while browsers keep suggestions open past it, so a page left open would
 * otherwise refuse the first passkey picked.
 */
export const RENEW_AT = 0.9;

const BROWSER_FAILED = 'This browser could not use a passkey here. Try again, or use your password.';
const SIGN_IN_FAILED = 'Signing in with a passkey did not work. Try again, or use your password.';

/** Passkey sign-in on the sign-in page (`createPasskeySignInFlow`). */
export interface PasskeySignInFlow {
  /**
   * Begins the first ceremony and offers the saved passkeys with it, as `offerSuggestions` does. Answers
   * whether the server takes passkey sign-ins, which is when the page offers its button.
   */
  start(): Promise<boolean>;
  /**
   * Offers the saved passkeys in the email field (conditional mediation), with `begun` or a new ceremony,
   * until one signs in, the browser stops it, or this is started again or `stop` is called. A new ceremony
   * replaces one that failed, or one about to run out (`RENEW_AT`).
   */
  offerSuggestions(begun?: SignInCeremony): Promise<void>;
  /** For the button: stops the suggestions, asks for a passkey in the browser's prompt, and offers the suggestions again unless it signed in. */
  signIn(): Promise<void>;
  /** Stops the suggestions for good, as the page closes, including those of a ceremony still being begun. */
  stop(): void;
}

/**
 * Passkey sign-in on the sign-in page, apart from React: the button, and the saved passkeys as suggestions in
 * the email field for as long as the page is open, where the browser offers them. A sign-in saves the session,
 * which the page hears as every sign-in. `onFailed` hears why a sign-in failed, except where no one asked for
 * anything: the person closing the prompt, and a browser that refuses the suggestions at once (a page reached
 * at another host than APP_BASE_URL's), say nothing.
 */
export function createPasskeySignInFlow(onFailed: (message: string) => void): PasskeySignInFlow {
  let suggestions: AbortController | null = null;
  // Once the page has closed nothing is offered again: `start` and the button may still be waiting on a ceremony.
  let stopped = false;

  /** Runs one ceremony to its end. */
  const run = async (ceremony: SignInCeremony, options: { conditional?: boolean; signal?: AbortSignal }): Promise<Outcome> => {
    try {
      await signInWithPasskey(ceremony, options);
      return 'signedIn';
    } catch (caught) {
      if (options.signal?.aborted || isCancelled(caught)) {
        return 'stopped';
      }

      // Any other browser error comes before a passkey is picked: for the suggestions, no one asked yet.
      const fromBrowser = caught instanceof DOMException;
      if (fromBrowser && options.conditional) {
        return 'stopped';
      }

      onFailed(caught instanceof PasskeySignInError ? caught.message : fromBrowser ? BROWSER_FAILED : messageOf(caught, SIGN_IN_FAILED));
      return 'failed';
    }
  };

  const offerSuggestions = async (begun?: SignInCeremony): Promise<void> => {
    suggestions?.abort();
    if (stopped) {
      return;
    }

    const stop = new AbortController();
    suggestions = stop;
    if (!(await passkeyAutofillSupported())) {
      return;
    }

    let ceremony: SignInCeremony | null = begun ?? null;
    while (!stop.signal.aborted) {
      try {
        ceremony ??= await beginPasskeySignIn();
      } catch {
        return;
      }

      if (stop.signal.aborted) {
        return;
      }

      const round = new AbortController();
      const endRound = (): void => round.abort();
      stop.signal.addEventListener('abort', endRound);
      const renew = setTimeout(endRound, (ceremony.options.timeout ?? 60_000) * RENEW_AT);
      const outcome = await run(ceremony, { conditional: true, signal: round.signal });
      clearTimeout(renew);
      stop.signal.removeEventListener('abort', endRound);

      const renewing = outcome === 'stopped' && round.signal.aborted;
      if (outcome !== 'failed' && !renewing) {
        return;
      }

      ceremony = null;
    }
  };

  return {
    async start(): Promise<boolean> {
      let ceremony: SignInCeremony;
      try {
        ceremony = await beginPasskeySignIn();
      } catch {
        return false;
      }

      void offerSuggestions(ceremony);
      return true;
    },

    offerSuggestions,

    async signIn(): Promise<void> {
      suggestions?.abort();
      let outcome: Outcome = 'failed';
      try {
        outcome = await run(await beginPasskeySignIn(), {});
      } catch (caught) {
        onFailed(messageOf(caught, SIGN_IN_FAILED));
      }

      if (outcome !== 'signedIn') {
        void offerSuggestions();
      }
    },

    stop(): void {
      stopped = true;
      suggestions?.abort();
    },
  };
}
