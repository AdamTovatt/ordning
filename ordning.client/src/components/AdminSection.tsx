import { useEffect, useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { IconEdit, IconUserPlus } from '@tabler/icons-react';
import toast from 'react-hot-toast';
import { Button, Input, PasswordInput } from './ui';
import { Field } from './Field';
import { RoleTag } from './RoleTag';
import { Section } from './Section';
import { apiClient, messageOf, unwrapResponse } from '../services/apiClient';
import { passwordProblem } from '../lib/passwordValidation';
import type { components } from '../types/api';

type User = components['schemas']['User'];
type CreateUserRequest = components['schemas']['CreateUserRequest'];

const EMPTY_NEW_USER = { email: '', displayName: '', password: '' };

/** An admin's part of the Account page: every account, each opening its own page, and making a new one. */
export function AdminSection() {
  const navigate = useNavigate();
  const [userCount, setUserCount] = useState<number | null>(null);
  const [users, setUsers] = useState<User[]>([]);
  const [creating, setCreating] = useState<boolean>(false);
  // Bumped after an account is made, to read the accounts again.
  const [loads, setLoads] = useState(0);

  useEffect(() => {
    let active = true;
    Promise.all([
      unwrapResponse<number>(apiClient.GET('/api/User/count')),
      unwrapResponse<User[]>(apiClient.GET('/api/User')),
    ]).then(
      ([count, allUsers]) => {
        if (active) {
          setUserCount(count);
          setUsers(allUsers || []);
        }
      },
      (error: unknown) => {
        console.error('Failed to fetch users:', error);
      },
    );

    return () => {
      active = false;
    };
  }, [loads]);

  return (
    <Section title="Admin" className="space-y-4">
      {userCount !== null && (
        <Field label="Total Users">
          <div className="text-[var(--color-fg)] text-lg font-semibold">{userCount}</div>
        </Field>
      )}

      {users.length > 0 && (
        <Field label="Users">
          <div className="space-y-2">
            {users.map((user) => (
              <div
                key={user.id}
                onClick={() => navigate(`/users/${user.id}`)}
                className="bg-[var(--elevation-level-3-dark)] border border-[var(--color-border)] rounded-md p-3 cursor-pointer hover:bg-[var(--elevation-level-4-dark)] transition-colors flex items-center justify-between"
              >
                <div className="flex-1 min-w-0">
                  <div className="text-[var(--color-fg)] font-medium truncate">{user.displayName}</div>
                  <div className="text-[var(--color-fg)] opacity-70 text-sm truncate">{user.email}</div>
                  {user.roles && user.roles.length > 0 && (
                    <div className="flex flex-wrap gap-1 mt-1">
                      {user.roles.map((role) => (
                        <RoleTag key={role} role={role} size="sm" />
                      ))}
                    </div>
                  )}
                </div>
                <IconEdit size={20} className="text-[var(--color-fg)] opacity-50 ml-2 flex-shrink-0" />
              </div>
            ))}
          </div>
        </Field>
      )}

      {creating ? (
        <CreateUserForm
          onCancel={() => setCreating(false)}
          onCreated={() => {
            setCreating(false);
            setLoads((count) => count + 1);
          }}
        />
      ) : (
        <Button
          type="button"
          variant="outlinePrimary"
          onClick={() => setCreating(true)}
          icon={<IconUserPlus size={20} />}
          className="w-full md:w-auto"
        >
          Create New User
        </Button>
      )}
    </Section>
  );
}

/** Making an account with a password and no roles. */
function CreateUserForm({ onCancel, onCreated }: { onCancel: () => void; onCreated: () => void }) {
  const [createUserData, setCreateUserData] = useState<typeof EMPTY_NEW_USER>(EMPTY_NEW_USER);
  const [createUserErrors, setCreateUserErrors] = useState<{
    email?: string;
    displayName?: string;
    password?: string;
  }>({});
  const [isSaving, setIsSaving] = useState<boolean>(false);

  const validate = (): boolean => {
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

  const handleSubmit = async (e: FormEvent<HTMLFormElement>): Promise<void> => {
    e.preventDefault();

    if (!validate()) {
      return;
    }

    setIsSaving(true);

    try {
      const request: CreateUserRequest = {
        email: createUserData.email.trim(),
        displayName: createUserData.displayName.trim(),
        password: createUserData.password,
      };

      await unwrapResponse<User>(apiClient.POST('/api/User', { body: request }));
      toast.success('User created successfully');
      onCreated();
    } catch (error) {
      console.error('Failed to create user:', error);
      toast.error(messageOf(error, 'Failed to create user'));
      setIsSaving(false);
    }
  };

  return (
    <div className="space-y-3">
      <div className="flex items-center justify-between">
        <div className="text-sm font-medium text-[var(--color-fg)]">
          Create New User
        </div>
        <Button type="button" variant="ghost" size="sm" onClick={onCancel}>
          Cancel
        </Button>
      </div>
      <form onSubmit={handleSubmit} className="space-y-3">
        <Input
          label="Email"
          type="email"
          placeholder="Enter email"
          value={createUserData.email}
          onChange={(e) => setCreateUserData({ ...createUserData, email: e.target.value })}
          error={createUserErrors.email}
          required
          disabled={isSaving}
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
          disabled={isSaving}
          autoComplete="off"
        />
        <PasswordInput
          label="Password"
          placeholder="At least 8 characters"
          value={createUserData.password}
          onChange={(e) => setCreateUserData({ ...createUserData, password: e.target.value })}
          error={createUserErrors.password}
          required
          disabled={isSaving}
          autoComplete="new-password"
        />
        <Button
          type="submit"
          variant="outlinePrimary"
          loading={isSaving}
          disabled={isSaving}
          icon={<IconUserPlus size={20} />}
          className="w-full md:w-auto"
        >
          Create User
        </Button>
      </form>
    </div>
  );
}
