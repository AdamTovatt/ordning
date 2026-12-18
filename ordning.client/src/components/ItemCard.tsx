import { useNavigate } from 'react-router-dom';
import type { components } from '../types/api';
import { ItemThumbnail } from './ItemThumbnail';

type Item = components['schemas']['Item'];

// A card on a panel is raised one shade more than one on the page, and sits closer to its neighbours.
const placementClasses = {
  page: 'p-4 bg-[var(--elevation-level-2-dark)] hover:bg-[var(--elevation-level-3-dark)]',
  panel: 'p-3 bg-[var(--elevation-level-3-dark)] hover:bg-[var(--elevation-level-4-dark)]',
};

interface ItemCardProps {
  item: Item;
  placement: keyof typeof placementClasses;
  /** Shows the item's location beside its name, for a list of items from more than one location. */
  showLocation?: boolean;
}

/**
 * An item in a list of items, with its thumbnail, that opens the item's page.
 */
export function ItemCard({ item, placement, showLocation = false }: ItemCardProps) {
  const navigate = useNavigate();

  return (
    <div
      className={`border border-[var(--color-border)] rounded-md cursor-pointer transition-colors ${placementClasses[placement]}`}
      onClick={() => item.id && navigate(`/items/${item.id}`)}
    >
      <div className="flex items-center gap-3">
        <ItemThumbnail item={item} />
        <div className="flex-1 min-w-0">
          <div className="flex items-center justify-between gap-4">
            <div className="text-[var(--color-fg)] font-medium">{item.name || 'Unnamed Item'}</div>
            {showLocation && item.locationId && (
              <div className="text-[var(--color-fg)] opacity-50 text-sm shrink-0">
                {item.locationId}
              </div>
            )}
          </div>
          {item.description && (
            <div className="text-[var(--color-fg)] opacity-70 text-sm mt-1">
              {item.description}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
