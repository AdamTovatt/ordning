import { useState, type FormEvent } from 'react';
import type { ItemTakeOutActions } from '../hooks/useItemTakeOut';
import type { components } from '../types/api';
import { Button, ConfirmationModal, Modal, ModalActions, Textarea } from './ui';

type Item = components['schemas']['Item'];

/**
 * Takes an item out, asking why. Left without a note, it asks once more before taking the item out, since the
 * note is what tells whoever looks for the item next where it went. It closes once the take-out is done, or refused
 * because the item changed, keeping the note for when it is opened again; any other failure keeps it open with the
 * note to send again.
 */
export function TakeOutItemModal({ item, isOpen, onClose, takeOutActions }: {
  item: Item;
  isOpen: boolean;
  onClose: () => void;
  takeOutActions: ItemTakeOutActions;
}) {
  const [note, setNote] = useState<string>('');
  const [isAskingWithoutNote, setIsAskingWithoutNote] = useState<boolean>(false);
  const { isTakingOut } = takeOutActions;

  const discard = () => {
    setNote('');
    setIsAskingWithoutNote(false);
    onClose();
  };

  const takeOut = async () => {
    const outcome = await takeOutActions.takeOut(item, note.trim() === '' ? null : note);
    setIsAskingWithoutNote(false);
    if (outcome === 'done') {
      setNote('');
    }

    if (outcome !== 'failed') {
      onClose();
    }
  };

  const handleSubmit = (event: FormEvent) => {
    event.preventDefault();
    if (note.trim() === '') {
      setIsAskingWithoutNote(true);
      return;
    }

    void takeOut();
  };

  return (
    <>
      <Modal isOpen={isOpen && !isAskingWithoutNote} onClose={discard} title="Take out item">
        <form onSubmit={handleSubmit} className="space-y-4">
          <Textarea
            label="Why is it being taken out?"
            value={note}
            onChange={(event) => setNote(event.target.value)}
            placeholder="Lent to a friend, at the repair shop, packed for a trip..."
            autoFocus
          />
          <ModalActions>
            <Button type="button" variant="secondary" onClick={discard} disabled={isTakingOut}>
              Cancel
            </Button>
            <Button type="submit" variant="primary" loading={isTakingOut}>
              Take out
            </Button>
          </ModalActions>
        </form>
      </Modal>

      <ConfirmationModal
        isOpen={isOpen && isAskingWithoutNote}
        onClose={() => setIsAskingWithoutNote(false)}
        onConfirm={takeOut}
        title="Take out without a note?"
        message={`Nobody will see why "${item.name}" is out or where it went.`}
        confirmText="Take out"
        cancelText="Add a note"
        isLoading={isTakingOut}
      />
    </>
  );
}
