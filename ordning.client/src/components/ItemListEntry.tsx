import { Link } from 'react-router-dom';
import type { components } from '../types/api';
import { IdTag } from './IdTag';
import { ItemThumbnail } from './ItemThumbnail';
import { TakenOutBadge } from './TakenOutBadge';

type Item = components['schemas']['Item'];

const SURFACES = {
  // A row straight on the page's background.
  page: 'p-4 bg-[var(--elevation-level-2-dark)] hover:bg-[var(--elevation-level-3-dark)]',
  // A row inside a card, a level above the card's own background.
  card: 'p-3 bg-[var(--elevation-level-3-dark)] hover:bg-[var(--elevation-level-4-dark)]',
};

/**
 * An item in a list, opening its page: its thumbnail, its name, whether it is taken out, and its description.
 * `showLocation` adds its usual location's id, for a list that mixes locations.
 */
export function ItemListEntry({ item, surface, showLocation = false }: { item: Item; surface: keyof typeof SURFACES; showLocation?: boolean }) {
  return (
    <Link
      to={`/items/${item.id}`}
      className={`flex items-center gap-3 border border-[var(--color-border)] rounded-md transition-colors ${SURFACES[surface]}`}
    >
      <ItemThumbnail item={item} />
      <div className="flex-1 min-w-0">
        <div className="flex items-center justify-between gap-4">
          <div className="flex items-center gap-2 flex-wrap min-w-0">
            <span className="text-[var(--color-fg)] font-medium">{item.name}</span>
            {item.takeOut && <TakenOutBadge />}
          </div>
          {showLocation && <IdTag id={item.locationId} className="shrink-0" />}
        </div>
        {item.description && (
          <div className="text-[var(--color-fg)] opacity-70 text-sm mt-1">
            {item.description}
          </div>
        )}
      </div>
    </Link>
  );
}
