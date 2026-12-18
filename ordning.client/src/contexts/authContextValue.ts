import { createContext } from 'react';

export interface AuthContextType {
  isAuthenticated: boolean;
  signOut: () => void;
}

/** What `AuthProvider` gives and `useAuth` reads, apart from both so the provider's file exports only it. */
export const AuthContext = createContext<AuthContextType | undefined>(undefined);
