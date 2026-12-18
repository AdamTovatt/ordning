import { useState } from 'react';
import { IconArrowBackUp, IconNote, IconPackageExport } from '@tabler/icons-react';
import toast from 'react-hot-toast';
import { apiClient, isOutdatedRefusal, messageOf, unwrapResponse } from '../services/apiClient';
import type { components } from '../types/api';
import { Button } from './ui';
import { NewItemNoteModal } from './NewItemNoteModal';
import { WarningPanel } from './WarningPanel';

type Item = components['schemas']['Item'];
type ItemTakeOut = components['schemas']['ItemTakeOut'];

/**
 * Says that an item is taken out, since when and its current note, and offers a new note or putting it back.
 * `onChanged` gets the item as it is after either; `onOutdated` is called when the server refuses one because
 * the item changed or is gone, for the page to read it again.
 */
export function TakenOutBanner({ item, takeOut, onChanged, onOutdated }: {
  item: Item;
  takeOut: ItemTakeOut;
  onChanged: (item: Item) => void;
  onOutdated: () => void;
}) {
  const [isNoteModalOpen, setIsNoteModalOpen] = useState<boolean>(false);
  const [isPuttingBack, setIsPuttingBack] = useState<boolean>(false);

  const putBack = async () => {
    setIsPuttingBack(true);
    try {
      const putBackItem = await unwrapResponse<Item>(apiClient.POST('/api/Item/{id}/put-back', {
        params: { path: { id: item.id } },
      }));
      toast.success('Item put back');
      onChanged(putBackItem);
    } catch (error) {
      console.error('Failed to put back item:', error);
      toast.error(messageOf(error, 'Failed to put back item'));
      if (isOutdatedRefusal(error)) {
        onOutdated();
      }
    } finally {
      setIsPuttingBack(false);
    }
  };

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
          onClick={putBack}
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
        onNoted={(noted) => {
          setIsNoteModalOpen(false);
          onChanged(noted);
        }}
        onOutdated={() => {
          setIsNoteModalOpen(false);
          onOutdated();
        }}
      />
    </WarningPanel>
  );
}
