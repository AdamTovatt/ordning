import { useState, type FormEvent } from 'react';
import toast from 'react-hot-toast';
import { apiClient, isOutdatedRefusal, messageOf, unwrapResponse } from '../services/apiClient';
import type { components } from '../types/api';
import { Button, ConfirmationModal, Modal, ModalActions, Textarea } from './ui';

type Item = components['schemas']['Item'];

/**
 * Takes an item out, asking why. Left without a note, it asks once more before taking the item out, since the
 * note is what tells whoever looks for the item next where it went. `onTakenOut` gets the item as it is after;
 * `onOutdated` is called when the server refuses because the item changed or is gone, for the page to read it
 * again.
 */
export function TakeOutItemModal({ item, isOpen, onClose, onTakenOut, onOutdated }: {
  item: Item;
  isOpen: boolean;
  onClose: () => void;
  onTakenOut: (item: Item) => void;
  onOutdated: () => void;
}) {
  const [note, setNote] = useState<string>('');
  const [isAskingWithoutNote, setIsAskingWithoutNote] = useState<boolean>(false);
  const [isTakingOut, setIsTakingOut] = useState<boolean>(false);

  const close = () => {
    setNote('');
    setIsAskingWithoutNote(false);
    onClose();
  };

  const takeOut = async () => {
    setIsTakingOut(true);
    try {
      const takenOut = await unwrapResponse<Item>(apiClient.POST('/api/Item/{id}/take-out', {
        params: { path: { id: item.id } },
        body: { note: note.trim() === '' ? null : note },
      }));
      toast.success('Item taken out');
      setNote('');
      setIsAskingWithoutNote(false);
      onTakenOut(takenOut);
    } catch (error) {
      console.error('Failed to take out item:', error);
      toast.error(messageOf(error, 'Failed to take out item'));
      setIsAskingWithoutNote(false);
      if (isOutdatedRefusal(error)) {
        setNote('');
        onOutdated();
      }
    } finally {
      setIsTakingOut(false);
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
      <Modal isOpen={isOpen && !isAskingWithoutNote} onClose={close} title="Take out item">
        <form onSubmit={handleSubmit} className="space-y-4">
          <Textarea
            label="Why is it being taken out?"
            value={note}
            onChange={(event) => setNote(event.target.value)}
            placeholder="Lent to a friend, at the repair shop, packed for a trip..."
            autoFocus
          />
          <ModalActions>
            <Button type="button" variant="secondary" onClick={close} disabled={isTakingOut}>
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
