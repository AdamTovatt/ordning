// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { TakeOutItemModal } from './TakeOutItemModal';
import { saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json } from '../test/fakeServer';
import { anItem } from '../test/items';

const item = anItem();
const TAKE_OUT_PATH = `/api/Item/${item.id}/take-out`;
const takenOut = anItem({ takeOut: { takenOutAt: '2026-12-18T10:00:00Z', note: null } });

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

  function renderModal(): { onTakenOut: ReturnType<typeof vi.fn>; onOutdated: ReturnType<typeof vi.fn> } {
    const onTakenOut = vi.fn();
    const onOutdated = vi.fn();
    render(<TakeOutItemModal item={item} isOpen onClose={() => {}} onTakenOut={onTakenOut} onOutdated={onOutdated} />);
    return { onTakenOut, onOutdated };
  }

  it('asks why, with the note focused, and sends the note it is given', async () => {
    const seen = fakeServer({ [TAKE_OUT_PATH]: [json(200, takenOut)] });
    const { onTakenOut } = renderModal();

    const note = screen.getByLabelText('Why is it being taken out?');
    expect(document.activeElement).toBe(note);
    await userEvent.type(note, 'Lent to Bea');
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));

    await waitFor(() => expect(onTakenOut).toHaveBeenCalledWith(takenOut));
    expect(seen.map((request) => [request.method, request.url, JSON.parse(request.body)])).toEqual([
      ['POST', TAKE_OUT_PATH, { note: 'Lent to Bea' }],
    ]);
    expect(screen.queryByText('Take out without a note?')).toBeNull();
  });

  it('asks once more before taking an item out without a note, then takes it out without one', async () => {
    const seen = fakeServer({ [TAKE_OUT_PATH]: [json(200, takenOut)] });
    const { onTakenOut } = renderModal();

    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), '   ');
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));
    expect(screen.getByText('Take out without a note?')).toBeTruthy();
    expect(seen).toEqual([]);
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));

    await waitFor(() => expect(onTakenOut).toHaveBeenCalledWith(takenOut));
    expect(seen.map((request) => JSON.parse(request.body))).toEqual([{ note: null }]);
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

  it('keeps the note when the server refuses the note itself, so it can be changed and sent again', async () => {
    const seen = fakeServer({ [TAKE_OUT_PATH]: [json(400, { message: 'A note may be at most 1000 characters.' })] });
    const { onTakenOut, onOutdated } = renderModal();

    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), 'Lent to Bea');
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));

    await waitFor(() => expect(seen).toHaveLength(1));
    await waitFor(() => expect((screen.getByRole('button', { name: 'Take out' }) as HTMLButtonElement).disabled).toBe(false));
    expect((screen.getByLabelText('Why is it being taken out?') as HTMLTextAreaElement).value).toBe('Lent to Bea');
    expect(onTakenOut).not.toHaveBeenCalled();
    expect(onOutdated).not.toHaveBeenCalled();
  });

  it('has the item read again when the server says it changed, since sending again would be refused again', async () => {
    fakeServer({ [TAKE_OUT_PATH]: [json(409, { message: 'This item is already taken out.' })] });
    const { onTakenOut, onOutdated } = renderModal();

    await userEvent.type(screen.getByLabelText('Why is it being taken out?'), 'Lent to Bea');
    await userEvent.click(screen.getByRole('button', { name: 'Take out' }));

    await waitFor(() => expect(onOutdated).toHaveBeenCalledTimes(1));
    expect(onTakenOut).not.toHaveBeenCalled();
  });
});
