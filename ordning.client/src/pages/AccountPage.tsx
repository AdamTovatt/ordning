import { useState, useEffect, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { IconEdit, IconUserPlus, IconLogout } from '@tabler/icons-react';
import { apiClient, messageOf, unwrapNoContentResponse, unwrapResponse } from '../services/apiClient';
import type { components } from '../types/api';
import { Input, Button, PasswordInput } from '../components/ui';
import { Header } from '../components/Header';
import { IdTag } from '../components/IdTag';
import { useAuth } from '../contexts/useAuth';
import { passwordProblem } from '../lib/passwordValidation';
import toast from 'react-hot-toast';

type User = components['schemas']['User'];
type CreateUserRequest = components['schemas']['CreateUserRequest'];
type UpdatePasswordRequest = components['schemas']['UpdatePasswordRequest'];

const EMPTY_PASSWORD_CHANGE = { currentPassword: '', newPassword: '', confirmPassword: '' };
const EMPTY_NEW_USER = { email: '', displayName: '', password: '' };

export function AccountPage() {
  const navigate = useNavigate();
  const { signOut } = useAuth();
  const [currentUser, setCurrentUser] = useState<User | null>(null);
  const [isAdmin, setIsAdmin] = useState<boolean>(false);
  const [userCount, setUserCount] = useState<number | null>(null);
  const [users, setUsers] = useState<User[]>([]);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [isLoadingPassword, setIsLoadingPassword] = useState<boolean>(false);
  const [isLoadingCreateUser, setIsLoadingCreateUser] = useState<boolean>(false);

  const [passwordData, setPasswordData] = useState<typeof EMPTY_PASSWORD_CHANGE>(EMPTY_PASSWORD_CHANGE);
  const [passwordError, setPasswordError] = useState<string | undefined>(undefined);

  const [createUserData, setCreateUserData] = useState<typeof EMPTY_NEW_USER>(EMPTY_NEW_USER);
  const [createUserErrors, setCreateUserErrors] = useState<{
    email?: string;
    displayName?: string;
    password?: string;
  }>({});
  const [showCreateUserForm, setShowCreateUserForm] = useState<boolean>(false);

  useEffect(() => {
    fetchUserData();
  }, []);

  const fetchUsers = async (): Promise<void> => {
    const [count, allUsers] = await Promise.all([
      unwrapResponse<number>(apiClient.GET('/api/User/count')),
      unwrapResponse<User[]>(apiClient.GET('/api/User')),
    ]);
    setUserCount(count);
    setUsers(allUsers || []);
  };

  const fetchUserData = async () => {
    setIsLoading(true);
    try {
      const [user, admin] = await Promise.all([
        unwrapResponse<User>(apiClient.GET('/api/User/me')),
        unwrapResponse<boolean>(apiClient.GET('/api/User/is-admin')),
      ]);

      setCurrentUser(user);
      setIsAdmin(admin);

      if (admin) {
        try {
          await fetchUsers();
        } catch (error) {
          console.error('Failed to fetch user data:', error);
        }
      }
    } catch (error) {
      console.error('Failed to fetch user data:', error);
      toast.error('Failed to load account information');
    } finally {
      setIsLoading(false);
    }
  };

  const handlePasswordChange = async (e: FormEvent<HTMLFormElement>): Promise<void> => {
    e.preventDefault();

    if (!passwordData.currentPassword) {
      setPasswordError('Your current password is required');
      return;
    }

    const problem = passwordProblem(passwordData.newPassword);
    if (problem) {
      setPasswordError(problem);
      return;
    }

    if (passwordData.newPassword !== passwordData.confirmPassword) {
      setPasswordError('Passwords do not match');
      return;
    }

    setPasswordError(undefined);
    setIsLoadingPassword(true);

    try {
      const request: UpdatePasswordRequest = {
        currentPassword: passwordData.currentPassword,
        newPassword: passwordData.newPassword,
      };

      await unwrapNoContentResponse(apiClient.PUT('/api/User/me/password', { body: request }));
      // Their access tokens last out their hour; only the refresh after is refused.
      toast.success('Password updated. Your other devices will be signed out within an hour.');
      setPasswordData(EMPTY_PASSWORD_CHANGE);
    } catch (error) {
      console.error('Failed to update password:', error);
      const message = messageOf(error, 'Failed to update password');
      toast.error(message);
      setPasswordError(message);
    } finally {
      setIsLoadingPassword(false);
    }
  };

  const validateCreateUserForm = (): boolean => {
    const newErrors: typeof createUserErrors = {};

    if (!createUserData.email.trim()) {
      newErrors.email = 'Email is required';
    }

    if (!createUserData.displayName.trim()) {
      newErrors.displayName = 'Display name is required';
    }

    const problem = passwordProblem(createUserData.password);
    if (problem) {
      newErrors.password = problem;
    }

    setCreateUserErrors(newErrors);
    return Object.keys(newErrors).length === 0;
  };

  const handleCreateUser = async (e: FormEvent<HTMLFormElement>): Promise<void> => {
    e.preventDefault();

    if (!validateCreateUserForm()) {
      return;
    }

    setIsLoadingCreateUser(true);

    try {
      const request: CreateUserRequest = {
        email: createUserData.email.trim(),
        displayName: createUserData.displayName.trim(),
        password: createUserData.password,
      };

      await unwrapResponse<User>(apiClient.POST('/api/User', { body: request }));
      toast.success('User created successfully');
      setCreateUserData(EMPTY_NEW_USER);
      setShowCreateUserForm(false);
      setCreateUserErrors({});

      try {
        await fetchUsers();
      } catch (error) {
        console.error('Failed to refresh user data:', error);
      }
    } catch (error) {
      console.error('Failed to create user:', error);
      toast.error(messageOf(error, 'Failed to create user'));
    } finally {
      setIsLoadingCreateUser(false);
    }
  };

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
            {/* User Information */}
            <div>
              <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                User Information
              </div>
              <div className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4">
                <div className="space-y-2">
                  {currentUser?.id && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                        User ID
                      </div>
                      <div className="flex items-center gap-2">
                        <IdTag id={currentUser.id} />
                      </div>
                    </div>
                  )}
                  {currentUser?.displayName && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                        Display Name
                      </div>
                      <div className="text-[var(--color-fg)]">
                        {currentUser.displayName}
                      </div>
                    </div>
                  )}
                  {currentUser?.email && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                        Email
                      </div>
                      <div className="text-[var(--color-fg)]">
                        {currentUser.email}
                      </div>
                    </div>
                  )}
                  {currentUser?.roles && currentUser.roles.length > 0 && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                        Roles
                      </div>
                      <div className="flex flex-wrap gap-2">
                        {currentUser.roles.map((role, index) => (
                          <span
                            key={index}
                            className="px-2 py-1 bg-[var(--elevation-level-3-dark)] border border-[var(--color-border)] rounded text-sm text-[var(--color-fg)]"
                          >
                            {role}
                          </span>
                        ))}
                      </div>
                    </div>
                  )}
                </div>
              </div>
            </div>

            {/* Change Password */}
            <div>
              <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                Change Password
              </div>
              <div className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4">
                <form onSubmit={handlePasswordChange} className="space-y-3">
                  <PasswordInput
                    label="Current Password"
                    value={passwordData.currentPassword}
                    onChange={(e) => setPasswordData({ ...passwordData, currentPassword: e.target.value })}
                    placeholder="Enter your current password"
                    disabled={isLoadingPassword}
                    required
                    autoComplete="current-password"
                  />
                  <PasswordInput
                    label="New Password"
                    value={passwordData.newPassword}
                    onChange={(e) => setPasswordData({ ...passwordData, newPassword: e.target.value })}
                    placeholder="At least 8 characters"
                    disabled={isLoadingPassword}
                    required
                    autoComplete="new-password"
                  />
                  <PasswordInput
                    label="Confirm Password"
                    value={passwordData.confirmPassword}
                    onChange={(e) => setPasswordData({ ...passwordData, confirmPassword: e.target.value })}
                    placeholder="Confirm new password"
                    disabled={isLoadingPassword}
                    required
                    autoComplete="new-password"
                    error={passwordError}
                  />
                  <Button
                    type="submit"
                    variant="outlinePrimary"
                    loading={isLoadingPassword}
                    disabled={isLoadingPassword}
                    className="w-full md:w-auto"
                  >
                    Update Password
                  </Button>
                </form>
              </div>
            </div>

            {/* Admin Section */}
            {isAdmin && (
              <div>
                <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                  Admin
                </div>
                <div className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4 space-y-4">
                  {userCount !== null && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                        Total Users
                      </div>
                      <div className="text-[var(--color-fg)] text-lg font-semibold">
                        {userCount}
                      </div>
                    </div>
                  )}

                  {users.length > 0 && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-2">
                        Users
                      </div>
                      <div className="space-y-2">
                        {users.map((user) => (
                          <div
                            key={user.id}
                            onClick={() => navigate(`/users/${user.id}`)}
                            className="bg-[var(--elevation-level-3-dark)] border border-[var(--color-border)] rounded-md p-3 cursor-pointer hover:bg-[var(--elevation-level-4-dark)] transition-colors flex items-center justify-between"
                          >
                            <div className="flex-1 min-w-0">
                              <div className="text-[var(--color-fg)] font-medium truncate">
                                {user.displayName || 'Unnamed User'}
                              </div>
                              <div className="text-[var(--color-fg)] opacity-70 text-sm truncate">
                                {user.email || 'No email'}
                              </div>
                              {user.roles && user.roles.length > 0 && (
                                <div className="flex flex-wrap gap-1 mt-1">
                                  {user.roles.map((role, index) => (
                                    <span
                                      key={index}
                                      className="px-1.5 py-0.5 bg-[var(--elevation-level-4-dark)] border border-[var(--color-border)] rounded text-xs text-[var(--color-fg)] opacity-80"
                                    >
                                      {role}
                                    </span>
                                  ))}
                                </div>
                              )}
                            </div>
                            <IconEdit size={20} className="text-[var(--color-fg)] opacity-50 ml-2 flex-shrink-0" />
                          </div>
                        ))}
                      </div>
                    </div>
                  )}

                  {!showCreateUserForm ? (
                    <Button
                      type="button"
                      variant="outlinePrimary"
                      onClick={() => setShowCreateUserForm(true)}
                      icon={<IconUserPlus size={20} />}
                      className="w-full md:w-auto"
                    >
                      Create New User
                    </Button>
                  ) : (
                    <div className="space-y-3">
                      <div className="flex items-center justify-between">
                        <div className="text-sm font-medium text-[var(--color-fg)]">
                          Create New User
                        </div>
                        <Button
                          type="button"
                          variant="ghost"
                          size="sm"
                          onClick={() => {
                            setShowCreateUserForm(false);
                            setCreateUserData(EMPTY_NEW_USER);
                            setCreateUserErrors({});
                          }}
                        >
                          Cancel
                        </Button>
                      </div>
                      <form onSubmit={handleCreateUser} className="space-y-3">
                        <Input
                          label="Email"
                          type="email"
                          placeholder="Enter email"
                          value={createUserData.email}
                          onChange={(e) => setCreateUserData({ ...createUserData, email: e.target.value })}
                          error={createUserErrors.email}
                          required
                          disabled={isLoadingCreateUser}
                          autoComplete="off"
                        />
                        <Input
                          label="Display Name"
                          type="text"
                          placeholder="Enter the name the app shows"
                          value={createUserData.displayName}
                          onChange={(e) => setCreateUserData({ ...createUserData, displayName: e.target.value })}
                          error={createUserErrors.displayName}
                          required
                          disabled={isLoadingCreateUser}
                          autoComplete="off"
                        />
                        <PasswordInput
                          label="Password"
                          placeholder="At least 8 characters"
                          value={createUserData.password}
                          onChange={(e) => setCreateUserData({ ...createUserData, password: e.target.value })}
                          error={createUserErrors.password}
                          required
                          disabled={isLoadingCreateUser}
                          autoComplete="new-password"
                        />
                        <Button
                          type="submit"
                          variant="outlinePrimary"
                          loading={isLoadingCreateUser}
                          disabled={isLoadingCreateUser}
                          icon={<IconUserPlus size={20} />}
                          className="w-full md:w-auto"
                        >
                          Create User
                        </Button>
                      </form>
                    </div>
                  )}
                </div>
              </div>
            )}

            {/* Logout Section */}
            <div>
              <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                Session
              </div>
              <div className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4">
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
              </div>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
