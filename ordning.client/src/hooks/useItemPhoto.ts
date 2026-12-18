import { useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import toast from 'react-hot-toast';
import { removeItemPhoto, setItemPhoto } from '../services/itemPhotos';
import type { components } from '../types/api';

type Item = components['schemas']['Item'];

/**
 * The router state AddItemPage hands the item's page when the item was created but its photo did not upload, so the
 * item's page can offer to try again.
 */
export interface UnsavedPhotoState {
  unsavedPhoto: File;
}

export interface ItemPhotoActions {
  /** The photo AddItemPage could not upload, until it is saved, replaced or dismissed. */
  unsavedPhoto: File | null;
  isSaving: boolean;
  isRemoving: boolean;
  save: (photo: File) => Promise<void>;
  remove: () => Promise<void>;
  dismissUnsavedPhoto: () => void;
}

/**
 * Sets and removes the photo of the item a page shows, telling each outcome in a toast and handing the page the item as
 * it then is.
 */
export function useItemPhoto(itemId: string | undefined, onItemChange: (item: Item) => void): ItemPhotoActions {
  const navigate = useNavigate();
  const routerLocation = useLocation();
  const [isSaving, setIsSaving] = useState<boolean>(false);
  const [isRemoving, setIsRemoving] = useState<boolean>(false);
  const unsavedPhoto = unsavedPhotoFrom(routerLocation.state);

  const dismissUnsavedPhoto = () => {
    navigate(routerLocation.pathname, { replace: true, state: null });
  };

  const save = async (photo: File) => {
    if (!itemId) return;

    setIsSaving(true);
    try {
      onItemChange(await setItemPhoto(itemId, photo));
      toast.success('Photo saved');
      // Any photo AddItemPage could not upload is now either this one or replaced by it.
      if (unsavedPhoto) {
        dismissUnsavedPhoto();
      }
    } catch (error) {
      console.error('Failed to save photo:', error);
      if (error instanceof Error) {
        toast.error(error.message || 'Failed to save photo');
      } else {
        toast.error('Failed to save photo');
      }
    } finally {
      setIsSaving(false);
    }
  };

  const remove = async () => {
    if (!itemId) return;

    setIsRemoving(true);
    try {
      onItemChange(await removeItemPhoto(itemId));
      toast.success('Photo removed');
    } catch (error) {
      console.error('Failed to remove photo:', error);
      if (error instanceof Error) {
        toast.error(error.message || 'Failed to remove photo');
      } else {
        toast.error('Failed to remove photo');
      }
    } finally {
      setIsRemoving(false);
    }
  };

  return { unsavedPhoto, isSaving, isRemoving, save, remove, dismissUnsavedPhoto };
}

function unsavedPhotoFrom(routerState: unknown): File | null {
  if (typeof routerState === 'object' && routerState !== null && 'unsavedPhoto' in routerState
    && routerState.unsavedPhoto instanceof File) {
    return routerState.unsavedPhoto;
  }

  return null;
}
