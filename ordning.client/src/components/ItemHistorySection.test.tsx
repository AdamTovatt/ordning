// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor, within } from '@testing-library/react';
import { ItemHistorySection } from './ItemHistorySection';
import { saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json } from '../test/fakeServer';
import { anEvent, anItem } from '../test/items';

const item = anItem({ lastSeq: 1 });
const HISTORY_PATH = `/api/Item/${item.id}/history`;

describe('ItemHistorySection', () => {
  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  it('reads the history again when the item comes back with a new last seq, and not when only the rest of it does', async () => {
    const seen = fakeServer({
      [HISTORY_PATH]: [
        json(200, [anEvent(1, { kind: 'taken_out', note: 'Lent to Bea' })]),
        json(200, [anEvent(2, { kind: 'put_back' }), anEvent(1, { kind: 'taken_out', note: 'Lent to Bea' })]),
      ],
    });
    const { rerender } = render(<ItemHistorySection item={item} />);
    const history = screen.getByRole('region', { name: 'History' });
    await within(history).findByText('Lent to Bea');

    // As a photo's write answers the item: a new object, its history as it was.
    rerender(<ItemHistorySection item={{ ...item, photo: { thumbnailUrl: '/thumbnail', previewUrl: '/preview' } }} />);
    rerender(<ItemHistorySection item={{ ...item, lastSeq: 2 }} />);

    await within(history).findByText('Put back');
    await waitFor(() => expect(seen.filter((request) => request.url === HISTORY_PATH)).toHaveLength(2));
  });

  it("shows an item's added event as its last row: where it was added to, then when and by whom", async () => {
    const added = anEvent(1, { kind: 'added', to: { id: 'garage-shelf', name: 'Garage shelf' } });
    const moved = anEvent(2, { kind: 'moved', from: { id: 'garage-shelf', name: 'Garage shelf' }, to: { id: 'attic', name: 'Attic' } });
    fakeServer({ [HISTORY_PATH]: [json(200, [moved, added])] });

    render(<ItemHistorySection item={{ ...item, lastSeq: 2 }} />);
    const history = screen.getByRole('region', { name: 'History' });
    await within(history).findByText('Added');

    const rows = within(history).getAllByRole('listitem');
    expect(rows.map((row) => row.textContent)).toEqual([
      `MovedFrom Garage shelf to Attic${new Date(moved.occurredAt).toLocaleString()} · Ada`,
      `AddedTo Garage shelf${new Date(added.occurredAt).toLocaleString()} · Ada`,
    ]);
  });
});
