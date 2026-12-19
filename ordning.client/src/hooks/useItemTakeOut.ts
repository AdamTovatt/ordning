import { useState } from 'react';
import toast from 'react-hot-toast';
import { isOutdatedRefusal, messageOf } from '../services/apiClient';
import { addItemNote, putBackItem, takeOutItem } from '../services/itemHistory';
import type { components } from '../types/api';

type Item = components['schemas']['Item'];

/**
 * How a take-out, note or put-back went: done; refused because the item changed or is gone, so the page reads it
 * again; or failed otherwise, so what was entered is kept to send again.
 */
export type ItemTakeOutWriteOutcome = 'done' | 'outdated' | 'failed';

export interface ItemTakeOutActions {
  isTakingOut: boolean;
  isAddingNote: boolean;
  isPuttingBack: boolean;
  takeOut: (item: Item, note: string | null) => Promise<ItemTakeOutWriteOutcome>;
  addNote: (item: Item, note: string) => Promise<ItemTakeOutWriteOutcome>;
  putBack: (item: Item) => Promise<ItemTakeOutWriteOutcome>;
}

/**
 * Takes the item a page shows out, gives it notes and puts it back, as of the item it is given, telling each outcome
 * in a toast. `onItemChange` gets the item as it is after a write; `onOutdated` is called when the server refuses one
 * because the item changed or is gone, for the page to read it again.
 */
export function useItemTakeOut(onItemChange: (item: Item) => void, onOutdated: () => void): ItemTakeOutActions {
  const [isTakingOut, setIsTakingOut] = useState<boolean>(false);
  const [isAddingNote, setIsAddingNote] = useState<boolean>(false);
  const [isPuttingBack, setIsPuttingBack] = useState<boolean>(false);

  const write = async (
    send: () => Promise<Item>,
    setIsBusy: (isBusy: boolean) => void,
    done: string,
    failed: string,
  ): Promise<ItemTakeOutWriteOutcome> => {
    setIsBusy(true);
    try {
      onItemChange(await send());
      toast.success(done);
      return 'done';
    } catch (error) {
      console.error(`${failed}:`, error);
      toast.error(messageOf(error, failed));
      if (isOutdatedRefusal(error)) {
        onOutdated();
        return 'outdated';
      }

      return 'failed';
    } finally {
      setIsBusy(false);
    }
  };

  return {
    isTakingOut,
    isAddingNote,
    isPuttingBack,
    takeOut: (item, note) => write(() => takeOutItem(item, note), setIsTakingOut, 'Item taken out', 'Failed to take out item'),
    addNote: (item, note) => write(() => addItemNote(item, note), setIsAddingNote, 'Note added', 'Failed to add note'),
    putBack: (item) => write(() => putBackItem(item), setIsPuttingBack, 'Item put back', 'Failed to put back item'),
  };
}
