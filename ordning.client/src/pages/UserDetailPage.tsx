import { useState, useEffect } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { IconArrowLeft, IconX, IconPlus } from '@tabler/icons-react';
import { ApiError, apiClient, messageOf, unwrapNoContentResponse, unwrapResponse } from '../services/apiClient';
import { userRoleValues, type components } from '../types/api';
import { Button, IconButton } from '../components/ui';
import { Field } from '../components/Field';
import { Header } from '../components/Header';
import { RoleTag } from '../components/RoleTag';
import { Section } from '../components/Section';
import { UserInfo } from '../components/UserInfo';
import toast from 'react-hot-toast';

type User = components['schemas']['User'];
type UpdateRolesRequest = components['schemas']['UpdateRolesRequest'];
type UserRole = components['schemas']['UserRole'];

export function UserDetailPage() {
  const navigate = useNavigate();
  const { id } = useParams<{ id: string }>();
  const [user, setUser] = useState<User | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [isUpdating, setIsUpdating] = useState<boolean>(false);

  useEffect(() => {
    if (id) {
      fetchUser();
    }
  }, [id]);

  const fetchUser = async () => {
    if (!id) return;

    setIsLoading(true);
    try {
      setUser(await unwrapResponse<User>(apiClient.GET('/api/User/{id}', { params: { path: { id } } })));
    } catch (error) {
      console.error('Failed to fetch user:', error);
      toast.error(error instanceof ApiError && error.status === 404 ? 'User not found' : 'Failed to load user');
      navigate('/account');
    } finally {
      setIsLoading(false);
    }
  };

  /** Sends the user's whole role set; the server refuses to take admin from the last admin. */
  const saveRoles = async (roles: UserRole[], success: string) => {
    if (!id) return;

    setIsUpdating(true);
    try {
      const request: UpdateRolesRequest = { roles };
      await unwrapNoContentResponse(apiClient.PUT('/api/User/{id}/roles', {
        params: { path: { id } },
        body: request,
      }));
      toast.success(success);
      await fetchUser();
    } catch (error) {
      console.error('Failed to update roles:', error);
      toast.error(messageOf(error, 'Failed to update roles'));
    } finally {
      setIsUpdating(false);
    }
  };

  if (isLoading) {
    return (
      <div className="min-h-screen bg-[var(--elevation-level-1-dark)]">
        <Header />
        <div className="p-4">
          <div className="max-w-2xl mx-auto">
            <div className="text-[var(--color-fg)] opacity-70 text-center py-8">
              Loading user...
            </div>
          </div>
        </div>
      </div>
    );
  }

  if (!user) {
    return (
      <div className="min-h-screen bg-[var(--elevation-level-1-dark)]">
        <Header />
        <div className="p-4">
          <div className="max-w-2xl mx-auto">
            <div className="text-[var(--color-fg)] opacity-70 text-center py-8">
              User not found
            </div>
          </div>
        </div>
      </div>
    );
  }

  const currentRoles = user.roles || [];
  const availableRolesToAdd = userRoleValues.filter((role) => !currentRoles.includes(role));

  return (
    <div className="min-h-screen bg-[var(--elevation-level-1-dark)]">
      <Header />
      <div className="p-4">
        <div className="max-w-2xl mx-auto">
          <div className="mb-6">
            <Button
              variant="ghost"
              onClick={() => navigate('/account')}
              icon={<IconArrowLeft size={20} />}
              size="sm"
            >
              Back
            </Button>
          </div>

          <h1 className="text-2xl font-semibold text-[var(--color-fg)] mb-2">
            {user.displayName}
          </h1>

          <p className="text-[var(--color-fg)] opacity-70 mb-6">
            {user.email}
          </p>

          <div className="space-y-6">
            <UserInfo user={user} />

            <Section title="Roles">
              {currentRoles.length === 0 ? (
                <div className="text-[var(--color-fg)] opacity-60 text-sm mb-3">
                  No roles assigned
                </div>
              ) : (
                <div className="flex flex-wrap gap-2 mb-3">
                  {currentRoles.map((role) => (
                    <RoleTag
                      key={role}
                      role={role}
                      action={
                        <IconButton
                          type="button"
                          size="sm"
                          onClick={() => saveRoles(currentRoles.filter((held) => held !== role), `Role "${role}" removed successfully`)}
                          disabled={isUpdating}
                          aria-label={`Remove the role ${role}`}
                        >
                          <IconX size={16} />
                        </IconButton>
                      }
                    />
                  ))}
                </div>
              )}

              {availableRolesToAdd.length > 0 && (
                <Field label="Add Role">
                  <div className="flex flex-wrap gap-2">
                    {availableRolesToAdd.map((role) => (
                      <Button
                        key={role}
                        type="button"
                        variant="outlinePrimary"
                        size="sm"
                        onClick={() => saveRoles([...currentRoles, role], `Role "${role}" added successfully`)}
                        disabled={isUpdating}
                        icon={<IconPlus size={16} />}
                      >
                        {role}
                      </Button>
                    ))}
                  </div>
                </Field>
              )}
            </Section>
          </div>
        </div>
      </div>
    </div>
  );
}
