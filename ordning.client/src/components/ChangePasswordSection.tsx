import { useState, type FormEvent } from 'react';
import toast from 'react-hot-toast';
import { Button, PasswordInput } from './ui';
import { Section } from './Section';
import { apiClient, messageOf, unwrapNoContentResponse } from '../services/apiClient';
import { fetchPasskeys } from '../services/passkeyService';
import { passwordChangedMessage } from '../lib/passwordChanged';
import { passwordProblem } from '../lib/passwordValidation';
import type { components } from '../types/api';

type UpdatePasswordRequest = components['schemas']['UpdatePasswordRequest'];

const EMPTY_PASSWORD_CHANGE = { currentPassword: '', newPassword: '', confirmPassword: '' };

/** Long enough to read the passkeys a changed password leaves able to sign in. */
const CHANGED_MESSAGE_DURATION = 12_000;

/** Changing the signed-in account's password on the Account page, which signs out every other session. */
export function ChangePasswordSection() {
  const [passwordData, setPasswordData] = useState<typeof EMPTY_PASSWORD_CHANGE>(EMPTY_PASSWORD_CHANGE);
  const [passwordError, setPasswordError] = useState<string | undefined>(undefined);
  const [isSaving, setIsSaving] = useState<boolean>(false);

  const handleSubmit = async (e: FormEvent<HTMLFormElement>): Promise<void> => {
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
    setIsSaving(true);

    try {
      const request: UpdatePasswordRequest = {
        currentPassword: passwordData.currentPassword,
        newPassword: passwordData.newPassword,
      };

      await unwrapNoContentResponse(apiClient.PUT('/api/User/me/password', { body: request }));
      setPasswordData(EMPTY_PASSWORD_CHANGE);
    } catch (error) {
      console.error('Failed to update password:', error);
      const message = messageOf(error, 'Failed to update password');
      toast.error(message);
      setPasswordError(message);
      setIsSaving(false);
      return;
    }

    const passkeyNames = await fetchPasskeys().then(
      (list) => (list.passkeys ?? []).map((passkey) => passkey.name ?? ''),
      () => null,
    );
    toast.success(passwordChangedMessage(passkeyNames), { duration: CHANGED_MESSAGE_DURATION });
    setIsSaving(false);
  };

  return (
    <Section title="Change Password">
      <form onSubmit={handleSubmit} className="space-y-3">
        <PasswordInput
          label="Current Password"
          value={passwordData.currentPassword}
          onChange={(e) => setPasswordData({ ...passwordData, currentPassword: e.target.value })}
          placeholder="Enter your current password"
          disabled={isSaving}
          required
          autoComplete="current-password"
        />
        <PasswordInput
          label="New Password"
          value={passwordData.newPassword}
          onChange={(e) => setPasswordData({ ...passwordData, newPassword: e.target.value })}
          placeholder="At least 8 characters"
          disabled={isSaving}
          required
          autoComplete="new-password"
        />
        <PasswordInput
          label="Confirm Password"
          value={passwordData.confirmPassword}
          onChange={(e) => setPasswordData({ ...passwordData, confirmPassword: e.target.value })}
          placeholder="Confirm new password"
          disabled={isSaving}
          required
          autoComplete="new-password"
          error={passwordError}
        />
        <Button
          type="submit"
          variant="outlinePrimary"
          loading={isSaving}
          disabled={isSaving}
          className="w-full md:w-auto"
        >
          Update Password
        </Button>
      </form>
    </Section>
  );
}
