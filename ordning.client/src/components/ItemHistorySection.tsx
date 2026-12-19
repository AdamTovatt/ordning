import { useEffect, useState, type ReactNode } from 'react';
import { IconArrowBackUp, IconArrowsMove, IconNote, IconPackageExport } from '@tabler/icons-react';
import { getItemHistory } from '../services/itemHistory';
import type { components } from '../types/api';
import { Section } from './Section';

type Item = components['schemas']['Item'];
type ItemEvent = components['schemas']['ItemEvent'];
type ItemEventKind = components['schemas']['ItemEventKind'];

const KINDS: Record<ItemEventKind, { title: string; icon: ReactNode }> = {
  taken_out: { title: 'Taken out', icon: <IconPackageExport size={18} /> },
  note: { title: 'New note', icon: <IconNote size={18} /> },
  put_back: { title: 'Put back', icon: <IconArrowBackUp size={18} /> },
  moved: { title: 'Moved', icon: <IconArrowsMove size={18} /> },
};

/**
 * An item's history, newest first: what happened, its note or where the item moved, when, and who did it.
 * It reads the history again whenever the item's `lastSeq` changes, as every write to the history changes it; an
 * item given anew with its history as it was, as a photo's write answers it, reads nothing.
 */
export function ItemHistorySection({ item }: { item: Item }) {
  const [events, setEvents] = useState<ItemEvent[] | null>(null);
  const [hasFailed, setHasFailed] = useState<boolean>(false);
  const { id, lastSeq } = item;

  useEffect(() => {
    let isCurrent = true;
    const fetchHistory = async () => {
      try {
        const history = await getItemHistory(id);
        if (isCurrent) {
          setEvents(history);
          setHasFailed(false);
        }
      } catch (error) {
        console.error('Failed to fetch item history:', error);
        if (isCurrent) {
          setHasFailed(true);
        }
      }
    };

    void fetchHistory();
    return () => {
      isCurrent = false;
    };
  }, [id, lastSeq]);

  return (
    <Section title="History">
      {hasFailed ? (
        <div className="text-[var(--color-fg)] opacity-60 text-sm">Could not load the history</div>
      ) : events === null ? (
        <div className="text-[var(--color-fg)] opacity-60 text-sm">Loading history...</div>
      ) : events.length === 0 ? (
        <div className="text-[var(--color-fg)] opacity-60 text-sm">Not taken out or moved yet</div>
      ) : (
        <ol className="divide-y divide-[var(--color-border)]">
          {events.map((itemEvent) => (
            <li key={itemEvent.id} className="py-3 first:pt-0 last:pb-0 space-y-1">
              <div className="flex items-center gap-2 text-[var(--color-fg)] font-medium">
                <span className="opacity-60">{KINDS[itemEvent.kind].icon}</span>
                <span>{KINDS[itemEvent.kind].title}</span>
              </div>
              {itemEvent.move && (
                <div className="text-[var(--color-fg)] opacity-80 text-sm">
                  From {itemEvent.move.from.name} to {itemEvent.move.to.name}
                </div>
              )}
              {itemEvent.note && (
                <p className="text-[var(--color-fg)] opacity-80 text-sm whitespace-pre-wrap break-words">{itemEvent.note}</p>
              )}
              <div className="text-[var(--color-fg)] opacity-50 text-xs">
                {new Date(itemEvent.occurredAt).toLocaleString()} · {itemEvent.userName}
              </div>
            </li>
          ))}
        </ol>
      )}
    </Section>
  );
}
