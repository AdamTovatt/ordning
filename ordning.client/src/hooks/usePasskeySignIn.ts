import { useCallback, useEffect, useRef, useState } from 'react';
import { createPasskeySignInFlow, type PasskeySignInFlow } from '../services/passkeySignInFlow';
import { passkeysSupported } from '../lib/webauthn';

/**
 * Signing in with a passkey on the sign-in page (`createPasskeySignInFlow`): `available` once the browser can
 * use passkeys and the server answers, `signIn` for the button, and the saved passkeys as suggestions in the
 * email field for as long as the page is open. `onFailed` hears why a passkey sign-in failed.
 */
export function usePasskeySignIn(onFailed: (message: string) => void) {
  const [available, setAvailable] = useState(false);
  const [pending, setPending] = useState(false);
  const flow = useRef<PasskeySignInFlow | null>(null);
  const onFailedRef = useRef(onFailed);
  useEffect(() => {
    onFailedRef.current = onFailed;
  });

  useEffect(() => {
    if (!passkeysSupported()) {
      return;
    }

    const started = createPasskeySignInFlow((message) => onFailedRef.current(message));
    flow.current = started;
    let active = true;
    void started.start().then((ready) => {
      if (active && ready) {
        setAvailable(true);
      }
    });

    return () => {
      active = false;
      started.stop();
    };
  }, []);

  const signIn = useCallback(async (): Promise<void> => {
    if (!flow.current) {
      return;
    }

    setPending(true);
    try {
      await flow.current.signIn();
    } finally {
      setPending(false);
    }
  }, []);

  return { available, pending, signIn };
}
