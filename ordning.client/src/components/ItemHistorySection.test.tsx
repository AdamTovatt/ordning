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
        json(200, [anEvent(1, 'taken_out', { note: 'Lent to Bea' })]),
        json(200, [anEvent(2, 'put_back'), anEvent(1, 'taken_out', { note: 'Lent to Bea' })]),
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
});
