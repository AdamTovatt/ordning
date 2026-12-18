import type { components } from '../types/api';
import { Photo } from './ui';

type Item = components['schemas']['Item'];

interface ItemThumbnailProps {
  item: Item;
}

/**
 * The item's photo as a small square for a list of items, or nothing when the item has no photo.
 */
export function ItemThumbnail({ item }: ItemThumbnailProps) {
  if (!item.photo?.thumbnailUrl) {
    return null;
  }

  return (
    <Photo
      src={item.photo.thumbnailUrl}
      alt={item.name || 'Item photo'}
      className="w-12 h-12 shrink-0 rounded-md"
    />
  );
}
