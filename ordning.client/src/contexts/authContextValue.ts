import { createContext } from 'react';

export interface AuthContextType {
  isAuthenticated: boolean;
  signIn: (email: string, password: string) => Promise<void>;
  signOut: () => void;
}

/** What `AuthProvider` gives and `useAuth` reads, apart from both so the provider's file exports only it. */
export const AuthContext = createContext<AuthContextType | undefined>(undefined);
