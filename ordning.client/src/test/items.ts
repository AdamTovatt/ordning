import type { components } from '../types/api';

type Item = components['schemas']['Item'];
type ItemEvent = components['schemas']['ItemEvent'];
type ItemEventKind = components['schemas']['ItemEventKind'];

/** An item that is in its usual location, as the server answers one; `changes` replaces any of its fields. */
export function anItem(changes: Partial<Item> = {}): Item {
  return {
    id: 'item-drill',
    name: 'Drill',
    description: 'Cordless, 18 V',
    locationId: 'garage-shelf',
    properties: {},
    photo: null,
    createdAt: '2026-11-01T10:00:00Z',
    updatedAt: '2026-11-01T10:00:00Z',
    takeOut: null,
    lastSeq: 0,
    ...changes,
  };
}

/** The `seq`th event in an item's history, done by Ada on the `seq`th of December; `changes` replaces any of its fields. */
export function anEvent(seq: number, kind: ItemEventKind, changes: Partial<ItemEvent> = {}): ItemEvent {
  return {
    id: `event-${seq}`,
    seq,
    kind,
    note: null,
    move: null,
    addedTo: null,
    userName: 'Ada',
    occurredAt: new Date(Date.UTC(2026, 11, seq, 10)).toISOString(),
    ...changes,
  };
}
