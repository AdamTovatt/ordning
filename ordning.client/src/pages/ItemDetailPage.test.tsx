// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { ItemDetailPage } from './ItemDetailPage';
import { saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json, type Answer, type Seen } from '../test/fakeServer';
import { anEvent, anItem } from '../test/items';

const inItem = anItem();
const ITEM_PATH = `/api/Item/${inItem.id}`;
const HISTORY_PATH = `${ITEM_PATH}/history`;
const shelf = { id: 'garage-shelf', name: 'Garage shelf', description: null, parentLocationId: null, createdAt: '2026-11-01T10:00:00Z', updatedAt: '2026-11-01T10:00:00Z' };
const attic = { ...shelf, id: 'attic', name: 'Attic' };

// The item as the server answers it at each step of its history: each write moves its lastSeq on by one.
const takenOutAt = '2026-12-18T09:30:00Z';
const outItem = anItem({ takeOut: { takenOutAt, note: 'Lent to Bea' }, lastSeq: 1 });
const takenOut = anEvent(1, { kind: 'taken_out', note: 'Lent to Bea', occurredAt: takenOutAt });
const backItem = anItem({ lastSeq: 2 });

describe('ItemDetailPage', () => {
  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  /** The page for the item, with the server answering its location and `answers` the rest. */
  function renderPage(answers: Record<string, Answer[]>): Seen[] {
    const seen = fakeServer({
      [`/api/Location/${shelf.id}`]: [json(200, shelf)],
      [`/api/Location/${shelf.id}/path`]: [json(200, [shelf])],
      ...answers,
    });
    render(
      <MemoryRouter initialEntries={[`/items/${inItem.id}`]}>
        <Routes>
          <Route path="/items/:id" element={<ItemDetailPage />} />
          <Route path="/locations/:id" element={<div>The location's page</div>} />
        </Routes>
      </MemoryRouter>,
    );
    return seen;
  }

  function historyReads(seen: Seen[]): number {
    return seen.filter((request) => request.url === HISTORY_PATH).length;
  }

  function historyEntries(): string[] {
    return within(screen.getByRole('region', { name: 'History' })).getAllByRole('listitem').map((entry) => entry.textContent ?? '');
  }

  it('shows an item that is in at its usual location, with Take out beside Move', async () => {
    renderPage({ [ITEM_PATH]: [json(200, inItem)], [HISTORY_PATH]: [json(200, [])] });

    expect(await screen.findByRole('region', { name: 'Usually at' })).toBeTruthy();
    expect(screen.getByRole('button', { name: 'Take out' })).toBeTruthy();
    expect(screen.queryByRole('region', { name: 'Taken out' })).toBeNull();
    expect(await within(screen.getByRole('region', { name: 'History' })).findByText('Not taken out or moved yet')).toBeTruthy();
  });

  it("opens the item's usual location from its card, by keyboard too", async () => {
    renderPage({ [ITEM_PATH]: [json(200, inItem)], [HISTORY_PATH]: [json(200, [])] });

    const card = within(await screen.findByRole('region', { name: 'Usually at' })).getByRole('button');
    await within(card).findByText('Garage shelf');
    card.focus();
    await userEvent.keyboard('{Enter}');

    expect(await screen.findByText("The location's page")).toBeTruthy();
  });

  it('reads the item again when a move is refused because the item changed meanwhile', async () => {
    const seen = renderPage({
      [ITEM_PATH]: [json(200, inItem), json(200, outItem)],
      ['/api/Location/tree']: [json(200, [{ location: attic, children: [] }])],
      ['/api/Item/move']: [json(409, { message: 'Someone else changed this item since you last saw it. Check it and try again.' })],
      [HISTORY_PATH]: [json(200, []), json(200, [takenOut])],
    });

    await userEvent.click(await screen.findByRole('button', { name: 'Move' }));
    await userEvent.click(await screen.findByText('Attic'));
    await userEvent.click(screen.getByRole('button', { name: 'Move Item' }));

    expect(await screen.findByRole('region', { name: 'Taken out' })).toBeTruthy();
    expect(screen.queryByRole('dialog', { name: 'Move Item' })).toBeNull();
    expect(seen.filter((request) => request.url === ITEM_PATH)).toHaveLength(2);
    await waitFor(() => expect(historyEntries()).toHaveLength(1));
  });

  it('keeps the move open while it is sent, even when asked to close', async () => {
    let answer: ((response: Response) => void) | undefined;
    renderPage({
      [ITEM_PATH]: [json(200, inItem)],
      ['/api/Location/tree']: [json(200, [{ location: attic, children: [] }])],
      ['/api/Item/move']: [() => new Promise<Response>((resolve) => { answer = resolve; })],
      [HISTORY_PATH]: [json(200, [])],
    });

    await userEvent.click(await screen.findByRole('button', { name: 'Move' }));
    await userEvent.click(await screen.findByText('Attic'));
    await userEvent.click(screen.getByRole('button', { name: 'Move Item' }));
    await waitFor(() => expect(answer).toBeDefined());
    await userEvent.keyboard('{Escape}');

    expect(screen.getByRole('dialog', { name: 'Move Item' })).toBeTruthy();
    answer?.(json(500, { message: 'An error occurred while processing your request.' }));
    await waitFor(() => expect((screen.getByRole('button', { name: 'Move Item' }) as HTMLButtonElement).disabled).toBe(false));
    expect(screen.getByRole('dialog', { name: 'Move Item' })).toBeTruthy();
  });

  it('takes the item out with a note, then shows it out and reads the history again', async () => {
    const seen = renderPage({
      [ITEM_PATH]: [json(200, inItem)],
      [`${ITEM_PATH}/take-out`]: [json(200, outItem)],
      [HISTORY_PATH]: [json(200, []), json(200, [takenOut])],
    });

    await userEvent.click(await screen.findByRole('button', { name: 'Take out' }));
    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), 'Lent to Bea');
    await userEvent.click(within(screen.getByRole('dialog', { name: 'Take out item' })).getByRole('button', { name: 'Take out' }));

    const banner = await screen.findByRole('region', { name: 'Taken out' });
    expect(within(banner).getByText('Lent to Bea')).toBeTruthy();
    expect(screen.queryByRole('button', { name: 'Take out' })).toBeNull();
    await waitFor(() => expect(historyEntries()).toHaveLength(1));
    expect(historyReads(seen)).toBe(2);
  });

  it('shows since when a taken-out item is out and its note, and puts it back', async () => {
    const seen = renderPage({
      [ITEM_PATH]: [json(200, outItem)],
      [`${ITEM_PATH}/put-back`]: [json(200, backItem)],
      [HISTORY_PATH]: [json(200, [takenOut]), json(200, [anEvent(2, { kind: 'put_back' }), takenOut])],
    });

    const banner = await screen.findByRole('region', { name: 'Taken out' });
    expect(banner.textContent).toContain(`Taken out ${new Date(takenOutAt).toLocaleString()}`);
    expect(within(banner).getByText('Lent to Bea')).toBeTruthy();
    await userEvent.click(within(banner).getByRole('button', { name: 'Put back' }));

    await waitFor(() => expect(screen.queryByRole('region', { name: 'Taken out' })).toBeNull());
    expect(screen.getByRole('button', { name: 'Take out' })).toBeTruthy();
    await waitFor(() => expect(historyEntries()).toHaveLength(2));
    expect(seen.filter((request) => request.method === 'POST').map((request) => [request.url, JSON.parse(request.body)])).toEqual([
      [`${ITEM_PATH}/put-back`, { expectedSeq: 1 }],
    ]);
    expect(historyReads(seen)).toBe(2);
  });

  it('gives a taken-out item a new note, which then shows as its current one', async () => {
    const noted = anItem({ takeOut: { takenOutAt, note: 'Bea has it until Friday' }, lastSeq: 2 });
    const seen = renderPage({
      [ITEM_PATH]: [json(200, outItem)],
      [`${ITEM_PATH}/notes`]: [json(200, noted)],
      [HISTORY_PATH]: [json(200, [takenOut]), json(200, [anEvent(2, { kind: 'note', note: 'Bea has it until Friday' }), takenOut])],
    });

    await userEvent.click(within(await screen.findByRole('region', { name: 'Taken out' })).getByRole('button', { name: 'New note' }));
    expect((screen.getByRole('button', { name: 'Add note' }) as HTMLButtonElement).disabled).toBe(true);
    await userEvent.type(screen.getByLabelText('Note'), 'Bea has it until Friday');
    await userEvent.click(screen.getByRole('button', { name: 'Add note' }));

    await waitFor(() => expect(within(screen.getByRole('region', { name: 'Taken out' })).queryByText('Lent to Bea')).toBeNull());
    expect(within(screen.getByRole('region', { name: 'Taken out' })).getByText('Bea has it until Friday')).toBeTruthy();
    expect(screen.queryByLabelText('Note')).toBeNull();
    expect(seen.filter((request) => request.method === 'POST').map((request) => JSON.parse(request.body))).toEqual([{ note: 'Bea has it until Friday', expectedSeq: 1 }]);
    await waitFor(() => expect(historyEntries()).toHaveLength(2));
  });

  it('reads the item again when the server refuses to put it back because someone else already did', async () => {
    const seen = renderPage({
      [ITEM_PATH]: [json(200, outItem), json(200, backItem)],
      [`${ITEM_PATH}/put-back`]: [json(409, { message: 'Someone else changed this item since you last saw it. Check it and try again.' })],
      [HISTORY_PATH]: [json(200, [takenOut]), json(200, [anEvent(2, { kind: 'put_back', userName: 'Bea' }), takenOut])],
    });

    await userEvent.click(within(await screen.findByRole('region', { name: 'Taken out' })).getByRole('button', { name: 'Put back' }));

    await waitFor(() => expect(screen.queryByRole('region', { name: 'Taken out' })).toBeNull());
    expect(screen.getByRole('button', { name: 'Take out' })).toBeTruthy();
    expect(seen.filter((request) => request.url === ITEM_PATH)).toHaveLength(2);
    await waitFor(() => expect(historyEntries()).toHaveLength(2));
  });

  it('keeps the item as it is when putting it back fails for another reason', async () => {
    const seen = renderPage({
      [ITEM_PATH]: [json(200, outItem)],
      [`${ITEM_PATH}/put-back`]: ['unreachable'],
      [HISTORY_PATH]: [json(200, [takenOut])],
    });

    const banner = await screen.findByRole('region', { name: 'Taken out' });
    await userEvent.click(within(banner).getByRole('button', { name: 'Put back' }));

    await waitFor(() => expect((within(banner).getByRole('button', { name: 'Put back' }) as HTMLButtonElement).disabled).toBe(false));
    expect(screen.getByRole('region', { name: 'Taken out' })).toBe(banner);
    expect(seen.filter((request) => request.url === ITEM_PATH)).toHaveLength(1);
  });

  it('keeps a new note in its dialog when adding it fails for another reason, to send again', async () => {
    renderPage({
      [ITEM_PATH]: [json(200, outItem)],
      [`${ITEM_PATH}/notes`]: ['unreachable'],
      [HISTORY_PATH]: [json(200, [takenOut])],
    });

    await userEvent.click(within(await screen.findByRole('region', { name: 'Taken out' })).getByRole('button', { name: 'New note' }));
    await userEvent.type(screen.getByLabelText('Note'), 'Bea has it until Friday');
    await userEvent.click(screen.getByRole('button', { name: 'Add note' }));

    await waitFor(() => expect((screen.getByRole('button', { name: 'Add note' }) as HTMLButtonElement).disabled).toBe(false));
    expect((screen.getByLabelText('Note') as HTMLTextAreaElement).value).toBe('Bea has it until Friday');
  });

  it('keeps a new note open while it saves, even when asked to close, so a failure leaves it to send again', async () => {
    let answer: ((response: Response) => void) | undefined;
    renderPage({
      [ITEM_PATH]: [json(200, outItem)],
      [`${ITEM_PATH}/notes`]: [() => new Promise<Response>((resolve) => { answer = resolve; })],
      [HISTORY_PATH]: [json(200, [takenOut])],
    });

    await userEvent.click(within(await screen.findByRole('region', { name: 'Taken out' })).getByRole('button', { name: 'New note' }));
    await userEvent.type(screen.getByLabelText('Note'), 'Bea has it until Friday');
    await userEvent.click(screen.getByRole('button', { name: 'Add note' }));
    await waitFor(() => expect(answer).toBeDefined());
    await userEvent.keyboard('{Escape}');

    expect(screen.getByRole('dialog', { name: 'New note' })).toBeTruthy();
    answer?.(json(400, { message: 'A note can be at most 1000 characters long.' }));
    await waitFor(() => expect((screen.getByRole('button', { name: 'Add note' }) as HTMLButtonElement).disabled).toBe(false));
    expect((screen.getByLabelText('Note') as HTMLTextAreaElement).value).toBe('Bea has it until Friday');
  });

  it('closes the new note and reads the item again when the server says it was put back meanwhile', async () => {
    const seen = renderPage({
      [ITEM_PATH]: [json(200, outItem), json(200, backItem)],
      [`${ITEM_PATH}/notes`]: [json(409, { message: 'Someone else changed this item since you last saw it. Check it and try again.' })],
      [HISTORY_PATH]: [json(200, [takenOut])],
    });

    await userEvent.click(within(await screen.findByRole('region', { name: 'Taken out' })).getByRole('button', { name: 'New note' }));
    await userEvent.type(screen.getByLabelText('Note'), 'Bea has it until Friday');
    await userEvent.click(screen.getByRole('button', { name: 'Add note' }));

    await waitFor(() => expect(screen.queryByRole('region', { name: 'Taken out' })).toBeNull());
    expect(screen.queryByLabelText('Note')).toBeNull();
    expect(seen.filter((request) => request.url === ITEM_PATH)).toHaveLength(2);
  });

  it('keeps a note being written for when Take out is opened again, when the item changed meanwhile but is still in', async () => {
    renderPage({
      [ITEM_PATH]: [json(200, inItem), json(200, anItem({ lastSeq: 2 }))],
      [`${ITEM_PATH}/take-out`]: [json(409, { message: 'Someone else changed this item since you last saw it. Check it and try again.' })],
      [HISTORY_PATH]: [json(200, []), json(200, [anEvent(2, { kind: 'put_back', userName: 'Bea' }), anEvent(1, { kind: 'taken_out', note: null, userName: 'Bea' })])],
    });

    await userEvent.click(await screen.findByRole('button', { name: 'Take out' }));
    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), 'Lent to Cy');
    await userEvent.click(within(screen.getByRole('dialog', { name: 'Take out item' })).getByRole('button', { name: 'Take out' }));

    await waitFor(() => expect(historyEntries()).toHaveLength(2));
    expect(screen.queryByRole('dialog', { name: 'Take out item' })).toBeNull();
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));
    expect((screen.getByLabelText('Why is it being taken out?') as HTMLTextAreaElement).value).toBe('Lent to Cy');
  });

  it('lets a note being written go when someone else took the item out meanwhile, as it was for taking it out from here', async () => {
    renderPage({
      [ITEM_PATH]: [json(200, inItem), json(200, outItem)],
      [`${ITEM_PATH}/take-out`]: [json(409, { message: 'Someone else changed this item since you last saw it. Check it and try again.' })],
      [`${ITEM_PATH}/put-back`]: [json(200, backItem)],
      [HISTORY_PATH]: [json(200, []), json(200, [takenOut]), json(200, [anEvent(2, { kind: 'put_back' }), takenOut])],
    });

    await userEvent.click(await screen.findByRole('button', { name: 'Take out' }));
    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), 'Lent to Cy');
    await userEvent.click(within(screen.getByRole('dialog', { name: 'Take out item' })).getByRole('button', { name: 'Take out' }));
    await userEvent.click(within(await screen.findByRole('region', { name: 'Taken out' })).getByRole('button', { name: 'Put back' }));

    await waitFor(() => expect(historyEntries()).toHaveLength(2));
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));
    expect((screen.getByLabelText('Why is it being taken out?') as HTMLTextAreaElement).value).toBe('');
  });

  it('keeps a new note being written for when it is opened again, when someone else gave the item a note meanwhile', async () => {
    renderPage({
      [ITEM_PATH]: [json(200, outItem), json(200, anItem({ takeOut: { takenOutAt, note: 'Bea has it' }, lastSeq: 2 }))],
      [`${ITEM_PATH}/notes`]: [json(409, { message: 'Someone else changed this item since you last saw it. Check it and try again.' })],
      [HISTORY_PATH]: [json(200, [takenOut]), json(200, [anEvent(2, { kind: 'note', note: 'Bea has it', userName: 'Bea' }), takenOut])],
    });

    await userEvent.click(within(await screen.findByRole('region', { name: 'Taken out' })).getByRole('button', { name: 'New note' }));
    await userEvent.type(screen.getByLabelText('Note'), 'Back on Friday');
    await userEvent.click(screen.getByRole('button', { name: 'Add note' }));

    await waitFor(() => expect(historyEntries()).toHaveLength(2));
    expect(screen.queryByLabelText('Note')).toBeNull();
    const banner = screen.getByRole('region', { name: 'Taken out' });
    expect(within(banner).getByText('Bea has it')).toBeTruthy();
    await userEvent.click(within(banner).getByRole('button', { name: 'New note' }));
    expect((screen.getByLabelText('Note') as HTMLTextAreaElement).value).toBe('Back on Friday');
  });

  it('says so when the history cannot be loaded', async () => {
    renderPage({ [ITEM_PATH]: [json(200, inItem)], [HISTORY_PATH]: [json(500, { message: 'An error occurred while processing your request.' })] });

    expect(await within(await screen.findByRole('region', { name: 'History' })).findByText('Could not load the history')).toBeTruthy();
  });

  it('lists the history newest first: what happened, the note or the locations, when, and who', async () => {
    const moved = anEvent(3, {
      kind: 'moved',
      from: { id: 'garage-shelf', name: 'Garage shelf' },
      to: { id: 'attic', name: 'Attic' },
      userName: 'Bea',
    });
    renderPage({
      [ITEM_PATH]: [json(200, inItem)],
      [HISTORY_PATH]: [json(200, [moved, anEvent(2, { kind: 'put_back' }), takenOut])],
    });

    await waitFor(() => expect(historyEntries()).toHaveLength(3));
    const [movedEntry, putBackEntry, takenOutEntry] = historyEntries();
    expect(movedEntry).toContain('Moved');
    expect(movedEntry).toContain('From Garage shelf to Attic');
    expect(movedEntry).toContain(`${new Date(moved.occurredAt).toLocaleString()} · Bea`);
    expect(putBackEntry).toContain('Put back');
    expect(takenOutEntry).toContain('Taken out');
    expect(takenOutEntry).toContain('Lent to Bea');
    expect(takenOutEntry).toContain(`${new Date(takenOutAt).toLocaleString()} · Ada`);
  });
});
