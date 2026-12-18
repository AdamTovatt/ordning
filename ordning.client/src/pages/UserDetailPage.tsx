import { useState, useEffect } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { IconArrowLeft, IconX, IconPlus } from '@tabler/icons-react';
import { ApiError, apiClient, messageOf, unwrapNoContentResponse, unwrapResponse } from '../services/apiClient';
import type { components } from '../types/api';
import { Button, IconButton } from '../components/ui';
import { Header } from '../components/Header';
import { IdTag } from '../components/IdTag';
import toast from 'react-hot-toast';

type User = components['schemas']['User'];
type UpdateRolesRequest = components['schemas']['UpdateRolesRequest'];

// The server's UserRole names (Ordning.Server/Auth/UserRole.cs).
const AVAILABLE_ROLES = ['admin', 'write'] as const;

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
  const saveRoles = async (roles: string[], success: string) => {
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
  const availableRolesToAdd = AVAILABLE_ROLES.filter((role) => !currentRoles.includes(role));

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
            {user.displayName || 'Unnamed User'}
          </h1>

          {user.email && (
            <p className="text-[var(--color-fg)] opacity-70 mb-6">
              {user.email}
            </p>
          )}

          <div className="space-y-6">
            <div>
              <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-2">
                User Information
              </div>
              <div className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4">
                <div className="space-y-2">
                  {user.id && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                        User ID
                      </div>
                      <div className="flex items-center gap-2">
                        <IdTag id={user.id} />
                      </div>
                    </div>
                  )}
                  {user.displayName && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                        Display Name
                      </div>
                      <div className="text-[var(--color-fg)]">
                        {user.displayName}
                      </div>
                    </div>
                  )}
                  {user.email && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                        Email
                      </div>
                      <div className="text-[var(--color-fg)]">
                        {user.email}
                      </div>
                    </div>
                  )}
                </div>
              </div>
            </div>

            <div>
              <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-2">
                Roles
              </div>
              <div className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4">
                {currentRoles.length === 0 ? (
                  <div className="text-[var(--color-fg)] opacity-60 text-sm mb-3">
                    No roles assigned
                  </div>
                ) : (
                  <div className="flex flex-wrap gap-2 mb-3">
                    {currentRoles.map((role) => (
                      <div
                        key={role}
                        className="pl-3 pr-1 py-1 bg-[var(--elevation-level-3-dark)] border border-[var(--color-border)] rounded flex items-center gap-1"
                      >
                        <span className="text-sm text-[var(--color-fg)]">{role}</span>
                        <IconButton
                          type="button"
                          size="sm"
                          onClick={() => saveRoles(currentRoles.filter((held) => held !== role), `Role "${role}" removed successfully`)}
                          disabled={isUpdating}
                          aria-label={`Remove the role ${role}`}
                        >
                          <IconX size={16} />
                        </IconButton>
                      </div>
                    ))}
                  </div>
                )}

                {availableRolesToAdd.length > 0 && (
                  <div>
                    <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-2">
                      Add Role
                    </div>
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
                  </div>
                )}
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
