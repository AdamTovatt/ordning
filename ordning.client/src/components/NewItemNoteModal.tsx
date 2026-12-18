import { useState, type FormEvent } from 'react';
import toast from 'react-hot-toast';
import { apiClient, isOutdatedRefusal, messageOf, unwrapResponse } from '../services/apiClient';
import type { components } from '../types/api';
import { Button, Modal, ModalActions, Textarea } from './ui';

type Item = components['schemas']['Item'];

/**
 * Gives a taken-out item a new note, which becomes its current one. `onNoted` gets the item as it is after;
 * `onOutdated` is called when the server refuses because the item changed or is gone, for the page to read it
 * again.
 */
export function NewItemNoteModal({ item, isOpen, onClose, onNoted, onOutdated }: {
  item: Item;
  isOpen: boolean;
  onClose: () => void;
  onNoted: (item: Item) => void;
  onOutdated: () => void;
}) {
  const [note, setNote] = useState<string>('');
  const [isSaving, setIsSaving] = useState<boolean>(false);

  const close = () => {
    setNote('');
    onClose();
  };

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    setIsSaving(true);
    try {
      const noted = await unwrapResponse<Item>(apiClient.POST('/api/Item/{id}/notes', {
        params: { path: { id: item.id } },
        body: { note },
      }));
      toast.success('Note added');
      setNote('');
      onNoted(noted);
    } catch (error) {
      console.error('Failed to add note:', error);
      toast.error(messageOf(error, 'Failed to add note'));
      if (isOutdatedRefusal(error)) {
        setNote('');
        onOutdated();
      }
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <Modal isOpen={isOpen} onClose={close} title="New note">
      <form onSubmit={handleSubmit} className="space-y-4">
        <Textarea
          label="Note"
          value={note}
          onChange={(event) => setNote(event.target.value)}
          placeholder="Where it is now, or when it comes back..."
          autoFocus
        />
        <ModalActions>
          <Button type="button" variant="secondary" onClick={close} disabled={isSaving}>
            Cancel
          </Button>
          <Button type="submit" variant="primary" loading={isSaving} disabled={note.trim() === ''}>
            Add note
          </Button>
        </ModalActions>
      </form>
    </Modal>
  );
}
