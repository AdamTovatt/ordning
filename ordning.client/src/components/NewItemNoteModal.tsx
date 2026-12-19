import { type FormEvent } from 'react';
import type { ItemTakeOutActions } from '../hooks/useItemTakeOut';
import { useNoteDraft } from '../hooks/useNoteDraft';
import type { components } from '../types/api';
import { Button, Modal, ModalActions, Textarea } from './ui';

type Item = components['schemas']['Item'];

/**
 * Gives a taken-out item a new note, which becomes its current one. What becomes of the note is `useNoteDraft`'s.
 */
export function NewItemNoteModal({ item, isOpen, onClose, takeOutActions }: {
  item: Item;
  isOpen: boolean;
  onClose: () => void;
  takeOutActions: ItemTakeOutActions;
}) {
  const { isAddingNote } = takeOutActions;
  const { note, setNote, discard, settle } = useNoteDraft(onClose, isAddingNote);

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault();
    settle(await takeOutActions.addNote(item, note));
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
