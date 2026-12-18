import { useState, useEffect } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { IconFingerprint, IconLogin } from '@tabler/icons-react';
import { useAuth } from '../contexts/useAuth';
import { usePasskeySignIn } from '../hooks/usePasskeySignIn';
import { ApiError } from '../services/apiClient';
import { signIn } from '../services/authService';
import { Button, Input, PasswordInput } from '../components/ui';

export function LoginPage() {
  const [email, setEmail] = useState<string>('');
  const [password, setPassword] = useState<string>('');
  const [error, setError] = useState<string>('');
  const [isLoading, setIsLoading] = useState<boolean>(false);
  const { isAuthenticated } = useAuth();
  const navigate = useNavigate();
  const passkey = usePasskeySignIn(setError);

  // Signed in here or in another tab: on to the dashboard.
  useEffect(() => {
    if (isAuthenticated) {
      navigate('/dashboard', { replace: true });
    }
  }, [isAuthenticated, navigate]);

  if (isAuthenticated) {
    return null;
  }

  const handleSubmit = async (e: FormEvent<HTMLFormElement>): Promise<void> => {
    e.preventDefault();
    e.stopPropagation();
    if (!email.trim() || !password) {
      setError('Please enter both your email and your password');
      return;
    }

    setError('');
    setIsLoading(true);

    try {
      await signIn(email.trim(), password);
    } catch (err) {
      setError(err instanceof ApiError && err.status === 401 ? 'Wrong email or password' : 'Sign-in failed. Please try again.');
      setIsLoading(false);
    }
  };

  return (
    <div className="min-h-screen h-screen flex flex-col items-center justify-center bg-[var(--color-bg)] text-[var(--color-fg)] p-0 gap-8 overflow-hidden">
      <div className="w-full max-w-[400px] px-4">
        <div className="login-form-wrapper">
          <div className="login-form-animated-border"></div>
          <div className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-2xl p-10 shadow-[0_8px_32px_rgba(0,0,0,0.3)] relative z-[1]">
            <form onSubmit={handleSubmit} action="#" className="flex flex-col gap-5">
            {error && (
              <div className="flex items-center gap-2 p-3 rounded-md bg-[rgba(182,35,36,0.1)] border border-[rgba(182,35,36,0.3)] text-[var(--dark-danger-color)] text-sm">
                <svg className="w-4 h-4 flex-shrink-0" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                  <path strokeLinecap="round" strokeLinejoin="round" strokeWidth={2} d="M12 9v2m0 4h.01m-6.938 4h13.856c1.54 0 2.502-1.667 1.732-3L13.732 4c-.77-1.333-2.694-1.333-3.464 0L3.34 16c-.77 1.333.192 3 1.732 3z" />
                </svg>
                <span>{error}</span>
              </div>
            )}

            <Input
              id="email"
              label="Email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="Enter your email"
              disabled={isLoading}
              required
              // "webauthn" lets the browser offer saved passkeys here (usePasskeySignIn).
              autoComplete="username webauthn"
            />

            <PasswordInput
              id="password"
              label="Password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder="Enter your password"
              disabled={isLoading}
              required
              autoComplete="current-password"
            />

            <Button
              type="submit"
              variant="outlinePrimary"
              size="md"
              className="w-full mt-2"
              disabled={isLoading || !email.trim() || !password}
              loading={isLoading}
              icon={!isLoading ? <IconLogin size={16} /> : undefined}
            >
              {!isLoading && 'Sign In'}
            </Button>

            {passkey.available && (
              <Button
                type="button"
                variant="secondary"
                size="md"
                className="w-full"
                onClick={() => {
                  setError('');
                  void passkey.signIn();
                }}
                disabled={isLoading || passkey.pending}
                loading={passkey.pending}
                icon={!passkey.pending ? <IconFingerprint size={16} /> : undefined}
              >
                {!passkey.pending && 'Sign in with passkey'}
              </Button>
            )}
          </form>
          </div>
        </div>
      </div>
    </div>
  );
}
