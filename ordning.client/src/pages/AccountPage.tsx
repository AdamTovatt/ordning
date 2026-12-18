import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { IconLogout } from '@tabler/icons-react';
import { apiClient, unwrapResponse } from '../services/apiClient';
import type { components } from '../types/api';
import { Button } from '../components/ui';
import { AdminSection } from '../components/AdminSection';
import { ChangePasswordSection } from '../components/ChangePasswordSection';
import { Field } from '../components/Field';
import { Header } from '../components/Header';
import { PasskeysSection } from '../components/PasskeysSection';
import { RoleTag } from '../components/RoleTag';
import { Section } from '../components/Section';
import { UserInfo } from '../components/UserInfo';
import { useAuth } from '../contexts/useAuth';
import toast from 'react-hot-toast';

type User = components['schemas']['User'];

export function AccountPage() {
  const navigate = useNavigate();
  const { signOut } = useAuth();
  const [currentUser, setCurrentUser] = useState<User | null>(null);
  const [isAdmin, setIsAdmin] = useState<boolean>(false);
  const [isLoading, setIsLoading] = useState<boolean>(true);

  useEffect(() => {
    let active = true;
    Promise.all([
      unwrapResponse<User>(apiClient.GET('/api/User/me')),
      unwrapResponse<boolean>(apiClient.GET('/api/User/is-admin')),
    ]).then(
      ([user, admin]) => {
        if (active) {
          setCurrentUser(user);
          setIsAdmin(admin);
          setIsLoading(false);
        }
      },
      (error: unknown) => {
        console.error('Failed to fetch user data:', error);
        if (active) {
          toast.error('Failed to load account information');
          setIsLoading(false);
        }
      },
    );

    return () => {
      active = false;
    };
  }, []);

  if (isLoading) {
    return (
      <div className="min-h-screen bg-[var(--elevation-level-1-dark)]">
        <Header />
        <div className="p-4">
          <div className="max-w-2xl mx-auto">
            <div className="text-[var(--color-fg)] opacity-70 text-center py-8">
              Loading account information...
            </div>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="min-h-screen bg-[var(--elevation-level-1-dark)]">
      <Header />
      <div className="p-4">
        <div className="max-w-2xl mx-auto">
          <h1 className="text-2xl font-semibold text-[var(--color-fg)] mb-6">
            Account
          </h1>

          <div className="space-y-6">
            {currentUser && (
              <UserInfo user={currentUser}>
                {currentUser.roles && currentUser.roles.length > 0 && (
                  <Field label="Roles">
                    <div className="flex flex-wrap gap-2">
                      {currentUser.roles.map((role) => (
                        <RoleTag key={role} role={role} />
                      ))}
                    </div>
                  </Field>
                )}
              </UserInfo>
            )}

            <ChangePasswordSection />

            <PasskeysSection />

            {isAdmin && <AdminSection />}

            <Section title="Session">
              <Button
                type="button"
                variant="outlineDanger"
                onClick={() => {
                  signOut();
                  navigate('/login');
                  toast.success('Logged out successfully');
                }}
                icon={<IconLogout size={20} />}
                className="w-full md:w-auto"
              >
                Logout
              </Button>
            </Section>
          </div>
        </div>
      </div>
    </div>
  );
}
