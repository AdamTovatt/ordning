import { useEffect, useState, type FormEvent } from 'react';
import { IconKey, IconPencil, IconTrash } from '@tabler/icons-react';
import toast from 'react-hot-toast';
import { Button, ConfirmationModal, IconButton, Input, Modal, PasswordInput } from './ui';
import { Section } from './Section';
import { useAuth } from '../contexts/useAuth';
import { messageOf } from '../services/apiClient';
import { addPasskey, fetchPasskeys, removePasskey, renamePasskey, type Passkey, type PasskeyList } from '../services/passkeyService';
import { deviceName } from '../lib/deviceName';
import { PASSKEY_NAME_MAXIMUM_LENGTH } from '../lib/userFields';
import { isCancelled, passkeysSupported } from '../lib/webauthn';

/** The signed-in account's passkeys on the Account page: one line each, adding one, renaming and removing. */
export function PasskeysSection() {
  const [list, setList] = useState<PasskeyList | null>(null);
  const [loadError, setLoadError] = useState<string | undefined>(undefined);
  const [adding, setAdding] = useState(false);
  const [renaming, setRenaming] = useState<Passkey | null>(null);
  const [removing, setRemoving] = useState<Passkey | null>(null);
  // Bumped after each change, to read the list again.
  const [loads, setLoads] = useState(0);
  const supported = passkeysSupported();
  const reload = (): void => setLoads((count) => count + 1);

  useEffect(() => {
    let active = true;
    fetchPasskeys().then(
      (loaded) => {
        if (active) {
          setList(loaded);
          setLoadError(undefined);
        }
      },
      (error: unknown) => {
        if (active) {
          setLoadError(messageOf(error, 'Could not load the passkeys'));
        }
      },
    );

    return () => {
      active = false;
    };
  }, [loads]);

  const passkeys = list?.passkeys ?? [];

  return (
    <Section title="Passkeys" className="space-y-3">
      <p className="text-sm text-[var(--color-fg)] opacity-70">
        {supported
          ? 'Sign in with your fingerprint, face or screen lock instead of your password, which keeps working too.'
          : 'This browser cannot make or use passkeys.'}
      </p>
      {loadError && <p className="text-sm text-danger-dark">{loadError}</p>}
      {passkeys.length > 0 && (
        <ul className="divide-y divide-[var(--color-border)]">
          {passkeys.map((passkey) => (
            <li key={passkey.id} className="flex items-center gap-2 py-2">
              <div className="min-w-0 flex-1">
                <div className="truncate text-[var(--color-fg)]">{passkey.name}</div>
                <div className="text-sm text-[var(--color-fg)] opacity-70">
                  {passkey.id === list?.sessionPasskeyId ? 'Signed in here · ' : ''}
                  Added {new Date(passkey.createdAt).toLocaleDateString()} · {passkey.lastUsedAt ? `last used ${new Date(passkey.lastUsedAt).toLocaleString()}` : 'not used yet'}
                </div>
              </div>
              <IconButton variant="ghost" size="sm" aria-label={`Rename the passkey ${passkey.name}`} onClick={() => setRenaming(passkey)}>
                <IconPencil size={16} />
              </IconButton>
              <IconButton variant="ghost" size="sm" aria-label={`Remove the passkey ${passkey.name}`} onClick={() => setRemoving(passkey)}>
                <IconTrash size={16} />
              </IconButton>
            </li>
          ))}
        </ul>
      )}
      {supported && (
        <Button type="button" variant="outlinePrimary" icon={<IconKey size={16} />} onClick={() => setAdding(true)} className="w-full md:w-auto">
          Add passkey
        </Button>
      )}
      {adding && <AddPasskeyModal onClose={() => setAdding(false)} onAdded={reload} />}
      {renaming && <RenamePasskeyModal passkey={renaming} onClose={() => setRenaming(null)} onRenamed={reload} />}
      {removing && (
        <RemovePasskeyModal
          passkey={removing}
          signedInHere={removing.id === list?.sessionPasskeyId}
          onClose={() => setRemoving(null)}
          onRemoved={reload}
        />
      )}
    </Section>
  );
}

/** A passkey modal's buttons: `submitText` sends its form, Cancel closes it. */
function ModalActions({ submitText, isSaving, onCancel }: { submitText: string; isSaving: boolean; onCancel: () => void }) {
  return (
    <div className="flex flex-wrap gap-3">
      <Button type="submit" variant="outlinePrimary" loading={isSaving} disabled={isSaving}>
        {submitText}
      </Button>
      <Button type="button" variant="ghost" onClick={onCancel} disabled={isSaving}>
        Cancel
      </Button>
    </div>
  );
}

/** Adding a passkey takes the account's password, then the browser's prompt makes it. */
function AddPasskeyModal({ onClose, onAdded }: { onClose: () => void; onAdded: () => void }) {
  const [currentPassword, setCurrentPassword] = useState('');
  const [name, setName] = useState(() => deviceName(navigator.userAgent));
  const [error, setError] = useState<string | undefined>(undefined);
  const [isSaving, setIsSaving] = useState(false);

  const handleSubmit = async (e: FormEvent<HTMLFormElement>): Promise<void> => {
    e.preventDefault();
    if (!name.trim()) {
      setError('A passkey needs a name');
      return;
    }

    setError(undefined);
    setIsSaving(true);
    try {
      const added = await addPasskey(currentPassword, name.trim());
      toast.success(`Added ${added.name}`);
      onAdded();
      onClose();
    } catch (caught) {
      // Closing the browser's prompt is the person changing their mind, not a failure.
      if (!isCancelled(caught)) {
        setError(messageOf(caught, 'Could not add the passkey'));
      }
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal isOpen onClose={onClose} title="Add passkey">
      <form onSubmit={handleSubmit} className="space-y-3">
        <p className="text-[var(--color-fg)]">Your browser then asks you to make the passkey.</p>
        {/* Ids of their own: the labels' would be the password section's fields' too. */}
        <PasswordInput
          id="passkey-current-password"
          label="Current Password"
          value={currentPassword}
          onChange={(e) => setCurrentPassword(e.target.value)}
          placeholder="Enter your current password"
          disabled={isSaving}
          required
          autoComplete="current-password"
        />
        <Input
          id="passkey-name"
          label="Name"
          value={name}
          onChange={(e) => setName(e.target.value)}
          disabled={isSaving}
          required
          maxLength={PASSKEY_NAME_MAXIMUM_LENGTH}
          autoComplete="off"
          error={error}
        />
        <ModalActions submitText="Continue" isSaving={isSaving} onCancel={onClose} />
      </form>
    </Modal>
  );
}

function RenamePasskeyModal({ passkey, onClose, onRenamed }: { passkey: Passkey; onClose: () => void; onRenamed: () => void }) {
  const [name, setName] = useState(passkey.name ?? '');
  const [error, setError] = useState<string | undefined>(undefined);
  const [isSaving, setIsSaving] = useState(false);

  const handleSubmit = async (e: FormEvent<HTMLFormElement>): Promise<void> => {
    e.preventDefault();
    if (!name.trim()) {
      setError('A passkey needs a name');
      return;
    }

    setError(undefined);
    setIsSaving(true);
    try {
      await renamePasskey(passkey.id, name.trim());
      onRenamed();
      onClose();
    } catch (caught) {
      setError(messageOf(caught, 'Could not rename the passkey'));
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal isOpen onClose={onClose} title="Rename passkey">
      <form onSubmit={handleSubmit} className="space-y-3">
        <Input
          id="passkey-new-name"
          label="Name"
          value={name}
          onChange={(e) => setName(e.target.value)}
          disabled={isSaving}
          required
          maxLength={PASSKEY_NAME_MAXIMUM_LENGTH}
          autoComplete="off"
          error={error}
        />
        <ModalActions submitText="Save" isSaving={isSaving} onCancel={onClose} />
      </form>
    </Modal>
  );
}

/**
 * Removing a passkey ends every session it started at once. When this browser signed in with it, that is this
 * session too, so the page says so first and signs this browser out after, rather than leave it to the next
 * request to find the session over.
 */
function RemovePasskeyModal({ passkey, signedInHere, onClose, onRemoved }: { passkey: Passkey; signedInHere: boolean; onClose: () => void; onRemoved: () => void }) {
  const { signOut } = useAuth();
  const [isRemoving, setIsRemoving] = useState(false);

  const handleRemove = async (): Promise<void> => {
    setIsRemoving(true);
    try {
      await removePasskey(passkey.id);
    } catch (caught) {
      toast.error(messageOf(caught, 'Could not remove the passkey'));
      setIsRemoving(false);
      return;
    }

    if (signedInHere) {
      toast.success(`Removed ${passkey.name}. Sign in again.`);
      signOut();
      return;
    }

    toast.success(`Removed ${passkey.name}`);
    onRemoved();
    onClose();
  };

  return (
    <ConfirmationModal
      isOpen
      onClose={onClose}
      onConfirm={() => void handleRemove()}
      title={`Remove the passkey ${passkey.name}?`}
      message={signedInHere
        ? 'You signed in here with it, so this browser is signed out too, along with everywhere else signed in with it.'
        : 'It stops signing you in, and wherever you are signed in with it is signed out at once.'}
      confirmText="Remove"
      variant="danger"
      isLoading={isRemoving}
    />
  );
}
