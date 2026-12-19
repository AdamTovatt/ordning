import { useState } from 'react';
import type { ItemTakeOutWriteOutcome } from './useItemTakeOut';

export interface NoteDraft {
  note: string;
  setNote: (note: string) => void;
  /** Closes the dialog, letting the note go; does nothing while it saves. */
  discard: () => void;
  /** Ends a save: the note goes once it is saved, and the dialog closes unless the save failed for another reason. */
  settle: (outcome: ItemTakeOutWriteOutcome) => void;
}

/**
 * The note a take-out or new-note dialog is writing. A save refused because the item changed closes the dialog but
 * keeps the note, for when it is opened again; any other failure keeps it open with the note to send again. While
 * the note saves the dialog does not close, as its Cancel does not, since a failure after it closed would lose it.
 */
export function useNoteDraft(onClose: () => void, isSaving: boolean): NoteDraft {
  const [note, setNote] = useState<string>('');

  const discard = () => {
    if (isSaving) {
      return;
    }

    setNote('');
    onClose();
  };

  const settle = (outcome: ItemTakeOutWriteOutcome) => {
    if (outcome === 'done') {
      setNote('');
    }

    if (outcome !== 'failed') {
      onClose();
    }
  };

  return { note, setNote, discard, settle };
}
