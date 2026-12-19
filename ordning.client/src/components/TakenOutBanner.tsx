import { useState } from 'react';
import { IconArrowBackUp, IconNote, IconPackageExport } from '@tabler/icons-react';
import type { ItemTakeOutActions } from '../hooks/useItemTakeOut';
import type { components } from '../types/api';
import { Button } from './ui';
import { NewItemNoteModal } from './NewItemNoteModal';
import { WarningPanel } from './WarningPanel';

type Item = components['schemas']['Item'];
type ItemTakeOut = components['schemas']['ItemTakeOut'];

/**
 * Says that an item is taken out, since when and its current note, and offers a new note or putting it back,
 * through the page's `takeOutActions`. A new note being written lasts as long as the banner, while the item is out.
 */
export function TakenOutBanner({ item, takeOut, takeOutActions }: {
  item: Item;
  takeOut: ItemTakeOut;
  takeOutActions: ItemTakeOutActions;
}) {
  const [isNoteModalOpen, setIsNoteModalOpen] = useState<boolean>(false);
  const { isPuttingBack } = takeOutActions;

  return (
    <WarningPanel
      label="Taken out"
      icon={<IconPackageExport size={20} className="shrink-0" />}
      heading={`Taken out ${new Date(takeOut.takenOutAt).toLocaleString()}`}
    >
      {takeOut.note ? (
        <p className="text-[var(--color-fg)] whitespace-pre-wrap break-words">{takeOut.note}</p>
      ) : (
        <p className="text-[var(--color-fg)] opacity-60 italic">No note</p>
      )}
      <div className="flex flex-col md:flex-row gap-3">
        <Button
          type="button"
          variant="outlinePrimary"
          size="sm"
          onClick={() => setIsNoteModalOpen(true)}
          disabled={isPuttingBack}
          icon={<IconNote size={18} />}
        >
          New note
        </Button>
        <Button
          type="button"
          variant="primary"
          size="sm"
          onClick={() => void takeOutActions.putBack(item)}
          loading={isPuttingBack}
          icon={<IconArrowBackUp size={18} />}
        >
          Put back
        </Button>
      </div>

      <NewItemNoteModal
        item={item}
        isOpen={isNoteModalOpen}
        onClose={() => setIsNoteModalOpen(false)}
        takeOutActions={takeOutActions}
      />
    </WarningPanel>
  );
}
