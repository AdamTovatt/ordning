// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { TakeOutItemModal } from './TakeOutItemModal';
import { useItemTakeOut } from '../hooks/useItemTakeOut';
import { saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json } from '../test/fakeServer';
import { anItem } from '../test/items';
import type { components } from '../types/api';

type Item = components['schemas']['Item'];

const item = anItem({ lastSeq: 4 });
const TAKE_OUT_PATH = `/api/Item/${item.id}/take-out`;
const takenOut = anItem({ takeOut: { takenOutAt: '2026-12-18T10:00:00Z', note: null }, lastSeq: 5 });

/**
 * The modal as the item's page shows it, its writes going through the page's useItemTakeOut. It stays open whatever
 * `onClose` is told, so a test can see what it keeps for when it is opened again.
 */
function OnTheItemsPage({ onItemChange, onOutdated, onClose }: { onItemChange: (item: Item) => void; onOutdated: () => void; onClose: () => void }) {
  const takeOutActions = useItemTakeOut(onItemChange, onOutdated);
  return <TakeOutItemModal item={item} isOpen onClose={onClose} takeOutActions={takeOutActions} />;
}

describe('TakeOutItemModal', () => {
  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
  });

  afterEach(() => {
    cleanup();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  function renderModal() {
    const onItemChange = vi.fn();
    const onOutdated = vi.fn();
    const onClose = vi.fn();
    render(<OnTheItemsPage onItemChange={onItemChange} onOutdated={onOutdated} onClose={onClose} />);
    return { onItemChange, onOutdated, onClose };
  }

  it('asks why, with the note focused, sends the note it is given as of the history it saw, and closes', async () => {
    const seen = fakeServer({ [TAKE_OUT_PATH]: [json(200, takenOut)] });
    const { onItemChange, onClose } = renderModal();

    const note = screen.getByLabelText('Why is it being taken out?');
    expect(document.activeElement).toBe(note);
    await userEvent.type(note, 'Lent to Bea');
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));

    await waitFor(() => expect(onItemChange).toHaveBeenCalledWith(takenOut));
    expect(seen.map((request) => [request.method, request.url, JSON.parse(request.body)])).toEqual([
      ['POST', TAKE_OUT_PATH, { note: 'Lent to Bea', expectedSeq: 4 }],
    ]);
    expect(onClose).toHaveBeenCalledTimes(1);
    expect(screen.queryByText('Take out without a note?')).toBeNull();
    expect((screen.getByLabelText('Why is it being taken out?') as HTMLTextAreaElement).value).toBe('');
  });

  it('lets the note go when the person cancels', async () => {
    const seen = fakeServer({});
    const { onClose } = renderModal();

    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), 'Lent to Bea');
    await userEvent.click(screen.getByRole('button', { name: 'Cancel' }));

    expect(onClose).toHaveBeenCalledTimes(1);
    expect((screen.getByLabelText('Why is it being taken out?') as HTMLTextAreaElement).value).toBe('');
    expect(seen).toEqual([]);
  });

  it('asks once more before taking an item out without a note, then takes it out without one', async () => {
    const seen = fakeServer({ [TAKE_OUT_PATH]: [json(200, takenOut)] });
    const { onItemChange } = renderModal();

    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), '   ');
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));
    expect(screen.getByText('Take out without a note?')).toBeTruthy();
    expect(seen).toEqual([]);
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));

    await waitFor(() => expect(onItemChange).toHaveBeenCalledWith(takenOut));
    expect(seen.map((request) => JSON.parse(request.body))).toEqual([{ note: null, expectedSeq: 4 }]);
  });

  it('goes back to the note, sending nothing, when the person chooses to add one', async () => {
    const seen = fakeServer({});
    renderModal();

    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));
    await userEvent.click(screen.getByRole('button', { name: 'Add a note' }));

    expect(screen.queryByText('Take out without a note?')).toBeNull();
    expect(document.activeElement).toBe(screen.getByLabelText('Why is it being taken out?'));
    expect(document.body.style.overflow).toBe('hidden');
    expect(seen).toEqual([]);
  });

  it('stays open with the note when the server refuses the note itself, so it can be changed and sent again', async () => {
    const seen = fakeServer({ [TAKE_OUT_PATH]: [json(400, { message: 'A note can be at most 1000 characters long.' })] });
    const { onItemChange, onOutdated, onClose } = renderModal();

    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), 'Lent to Bea');
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));

    await waitFor(() => expect(seen).toHaveLength(1));
    await waitFor(() => expect((screen.getByRole('button', { name: 'Take out' }) as HTMLButtonElement).disabled).toBe(false));
    expect((screen.getByLabelText('Why is it being taken out?') as HTMLTextAreaElement).value).toBe('Lent to Bea');
    expect(onItemChange).not.toHaveBeenCalled();
    expect(onOutdated).not.toHaveBeenCalled();
    expect(onClose).not.toHaveBeenCalled();
  });

  it('stays open with the note while it saves, even when asked to close, so a failure leaves it to send again', async () => {
    let answer: ((response: Response) => void) | undefined;
    fakeServer({ [TAKE_OUT_PATH]: [() => new Promise<Response>((resolve) => { answer = resolve; })] });
    const { onClose } = renderModal();

    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), 'Lent to Bea');
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));
    await waitFor(() => expect(answer).toBeDefined());
    await userEvent.keyboard('{Escape}');

    expect(onClose).not.toHaveBeenCalled();
    answer?.(json(400, { message: 'A note can be at most 1000 characters long.' }));
    await waitFor(() => expect((screen.getByRole('button', { name: 'Take out' }) as HTMLButtonElement).disabled).toBe(false));
    expect((screen.getByLabelText('Why is it being taken out?') as HTMLTextAreaElement).value).toBe('Lent to Bea');
    expect(onClose).not.toHaveBeenCalled();
  });

  it('closes, keeping the note, and has the item read again when the server says it changed, since sending again would be refused again', async () => {
    fakeServer({ [TAKE_OUT_PATH]: [json(409, { message: 'Someone else changed this item since you last saw it. Check it and try again.' })] });
    const { onItemChange, onOutdated, onClose } = renderModal();

    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), 'Lent to Bea');
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));

    await waitFor(() => expect(onOutdated).toHaveBeenCalledTimes(1));
    expect(onClose).toHaveBeenCalledTimes(1);
    expect(onItemChange).not.toHaveBeenCalled();
    expect((screen.getByLabelText('Why is it being taken out?') as HTMLTextAreaElement).value).toBe('Lent to Bea');
  });
});
