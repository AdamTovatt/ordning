import { useSyncExternalStore, type ReactNode } from 'react';
import { signIn, signOut } from '../services/authService';
import { hasSession, subscribeToSession } from '../services/session';
import { AuthContext } from './authContextValue';

function signOutInBackground(): void {
  void signOut();
}

/**
 * Whether this browser is signed in, following the session wherever it changes: a sign-in, a refresh that
 * ended it, a sign-out, or another tab.
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const isAuthenticated = useSyncExternalStore(subscribeToSession, hasSession);

  return (
    <AuthContext.Provider value={{ isAuthenticated, signIn, signOut: signOutInBackground }}>
      {children}
    </AuthContext.Provider>
  );
}
