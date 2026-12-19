import { useState, type FormEvent } from 'react';
import type { ItemTakeOutActions } from '../hooks/useItemTakeOut';
import type { components } from '../types/api';
import { Button, Modal, ModalActions, Textarea } from './ui';

type Item = components['schemas']['Item'];

/**
 * Gives a taken-out item a new note, which becomes its current one. It closes once the note is added, or refused
 * because the item changed, keeping the note for when it is opened again; any other failure keeps it open with the
 * note to send again.
 */
export function NewItemNoteModal({ item, isOpen, onClose, takeOutActions }: {
  item: Item;
  isOpen: boolean;
  onClose: () => void;
  takeOutActions: ItemTakeOutActions;
}) {
  const [note, setNote] = useState<string>('');
  const { isAddingNote } = takeOutActions;

  const discard = () => {
    setNote('');
    onClose();
  };

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    const outcome = await takeOutActions.addNote(item, note);
    if (outcome === 'done') {
      setNote('');
    }

    if (outcome !== 'failed') {
      onClose();
    }
  };

  return (
    <Modal isOpen={isOpen} onClose={discard} title="New note">
      <form onSubmit={handleSubmit} className="space-y-4">
        <Textarea
          label="Note"
          value={note}
          onChange={(event) => setNote(event.target.value)}
          placeholder="Where it is now, or when it comes back..."
          autoFocus
        />
        <ModalActions>
          <Button type="button" variant="secondary" onClick={discard} disabled={isAddingNote}>
            Cancel
          </Button>
          <Button type="submit" variant="primary" loading={isAddingNote} disabled={note.trim() === ''}>
            Add note
          </Button>
        </ModalActions>
      </form>
    </Modal>
  );
}
