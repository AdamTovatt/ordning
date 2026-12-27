import type { components } from '../types/api';

type Item = components['schemas']['Item'];
type ItemEvent = components['schemas']['ItemEvent'];

/** What every kind of event records: its place, who did it and when. */
type EventBasics = Pick<ItemEvent, 'id' | 'seq' | 'userName' | 'occurredAt'>;

/** Each kind of event in `Event` without its basics: what that kind records, and its `kind`. */
type WithoutBasics<Event> = Event extends unknown ? Omit<Event, keyof EventBasics> : never;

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

/**
 * The `seq`th event in an item's history, done by Ada on the `seq`th of December, of the kind `fields` names with
 * what that kind records; `fields` replaces any of its basics too.
 */
export function anEvent(seq: number, fields: WithoutBasics<ItemEvent> & Partial<EventBasics>): ItemEvent {
  return {
    id: `event-${seq}`,
    seq,
    userName: 'Ada',
    occurredAt: new Date(Date.UTC(2026, 11, seq, 10)).toISOString(),
    ...fields,
  };
}
