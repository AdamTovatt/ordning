import { useState } from 'react';
import { IconAlertTriangle, IconRefresh, IconReplace, IconTrash } from '@tabler/icons-react';
import type { components } from '../types/api';
import type { ItemPhotoActions } from '../hooks/useItemPhoto';
import { Button, ConfirmationModal, Photo, PhotoPicker } from './ui';
import { WarningPanel } from './WarningPanel';

type Item = components['schemas']['Item'];

interface ItemPhotoSectionProps {
  item: Item;
  photoActions: ItemPhotoActions;
}

/**
 * The item's photo on its page, with Replace and Remove, and the offer to upload again a photo AddItemPage could not.
 * Shows nothing for an item with no photo and no photo to upload again.
 */
export function ItemPhotoSection({ item, photoActions }: ItemPhotoSectionProps) {
  const [isRemoveConfirmOpen, setIsRemoveConfirmOpen] = useState<boolean>(false);
  const { unsavedPhoto, isSaving, isRemoving, save, remove, dismissUnsavedPhoto } = photoActions;

  const handleRemove = async () => {
    setIsRemoveConfirmOpen(false);
    await remove();
  };

  return (
    <>
      {unsavedPhoto && (
        <WarningPanel
          label="Photo not uploaded"
          icon={<IconAlertTriangle size={20} className="shrink-0" />}
          heading="The item was saved, but its photo did not upload."
        >
          <div className="flex gap-3">
            <Button
              type="button"
              variant="outlinePrimary"
              size="sm"
              onClick={() => save(unsavedPhoto)}
              loading={isSaving}
              icon={<IconRefresh size={16} />}
            >
              Try Again
            </Button>
            <Button
              type="button"
              variant="ghost"
              size="sm"
              onClick={dismissUnsavedPhoto}
              disabled={isSaving}
            >
              Dismiss
            </Button>
          </div>
        </WarningPanel>
      )}

      {item.photo && (
        <div className="space-y-3">
          <Photo
            src={item.photo.previewUrl}
            alt={item.name}
            fit="contain"
            className="w-full aspect-[4/3] rounded-md border border-[var(--color-border)]"
          />
          <div className="flex gap-3">
            <PhotoPicker
              variant="outlinePrimary"
              size="sm"
              onPick={save}
              loading={isSaving}
              disabled={isRemoving}
              icon={<IconReplace size={16} />}
            >
              Replace
            </PhotoPicker>
            <Button
              type="button"
              variant="outlineDanger"
              size="sm"
              onClick={() => setIsRemoveConfirmOpen(true)}
              loading={isRemoving}
              disabled={isSaving}
              icon={<IconTrash size={16} />}
            >
              Remove
            </Button>
          </div>
        </div>
      )}

      <ConfirmationModal
        isOpen={isRemoveConfirmOpen}
        onClose={() => setIsRemoveConfirmOpen(false)}
        onConfirm={handleRemove}
        title="Remove Photo"
        message={`Are you sure you want to remove the photo of "${item.name}"?`}
        confirmText="Remove"
        cancelText="Cancel"
        variant="danger"
        isLoading={isRemoving}
      />
    </>
  );
}
