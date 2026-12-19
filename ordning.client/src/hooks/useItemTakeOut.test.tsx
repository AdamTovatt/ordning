// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ReactNode } from 'react';
import { act, cleanup, renderHook, screen, waitFor } from '@testing-library/react';
import toast, { Toaster } from 'react-hot-toast';
import { useItemTakeOut, type ItemTakeOutActions, type ItemTakeOutWriteOutcome } from './useItemTakeOut';
import { saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json, type Answer } from '../test/fakeServer';
import { anItem } from '../test/items';

const out = anItem({ takeOut: { takenOutAt: '2026-12-18T10:00:00Z', note: 'Lent to Bea' }, lastSeq: 7 });
const answered = anItem({ lastSeq: 8 });
const CHANGED = 'Someone else changed this item since you last saw it. Check it and try again.';

type BusyFlag = 'isTakingOut' | 'isAddingNote' | 'isPuttingBack';

/** Each write, the path it goes to, the body it sends for `out`, the flag that shows it busy, and what it says once done. */
const WRITES: [string, string, (actions: ItemTakeOutActions) => Promise<ItemTakeOutWriteOutcome>, object, BusyFlag, string][] = [
  ['take-out', 'take-out', (actions) => actions.takeOut(out, 'Lent to Cy'), { note: 'Lent to Cy', expectedSeq: 7 }, 'isTakingOut', 'Item taken out'],
  ['new note', 'notes', (actions) => actions.addNote(out, 'Bea has it'), { note: 'Bea has it', expectedSeq: 7 }, 'isAddingNote', 'Note added'],
  ['put-back', 'put-back', (actions) => actions.putBack(out), { expectedSeq: 7 }, 'isPuttingBack', 'Item put back'],
];

/** The hook's toasts, shown as the app shows them. */
function WithToasts({ children }: { children: ReactNode }) {
  return (
    <>
      <Toaster />
      {children}
    </>
  );
}

function busyFlags(actions: ItemTakeOutActions): Record<BusyFlag, boolean> {
  return { isTakingOut: actions.isTakingOut, isAddingNote: actions.isAddingNote, isPuttingBack: actions.isPuttingBack };
}

describe('useItemTakeOut', () => {
  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
  });

  afterEach(() => {
    toast.remove();
    cleanup();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  async function write(path: string, answer: Answer, send: (actions: ItemTakeOutActions) => Promise<ItemTakeOutWriteOutcome>) {
    const seen = fakeServer({ [`/api/Item/${out.id}/${path}`]: [answer] });
    const onItemChange = vi.fn();
    const onOutdated = vi.fn();
    const { result } = renderHook(() => useItemTakeOut(onItemChange, onOutdated), { wrapper: WithToasts });
    let outcome: ItemTakeOutWriteOutcome | undefined;
    await act(async () => {
      outcome = await send(result.current);
    });
    return { seen, onItemChange, onOutdated, outcome };
  }

  it.each(WRITES)('sends a %s as of the history the page saw, hands the page the item it answers, and says so', async (_, path, send, body, _flag, done) => {
    const { seen, onItemChange, onOutdated, outcome } = await write(path, json(200, answered), send);

    expect(seen.map((request) => [request.method, request.url, JSON.parse(request.body)])).toEqual([
      ['POST', `/api/Item/${out.id}/${path}`, body],
    ]);
    expect(outcome).toBe('done');
    expect(onItemChange).toHaveBeenCalledWith(answered);
    expect(onOutdated).not.toHaveBeenCalled();
    expect(await screen.findByText(done)).toBeTruthy();
  });

  it.each(WRITES)('shows a %s busy, and nothing else, until the server answers it', async (_, path, send, _body, flag) => {
    let answer: ((response: Response) => void) | undefined;
    fakeServer({ [`/api/Item/${out.id}/${path}`]: [() => new Promise<Response>((resolve) => { answer = resolve; })] });
    const { result } = renderHook(() => useItemTakeOut(vi.fn(), vi.fn()));

    let written: Promise<ItemTakeOutWriteOutcome> | undefined;
    act(() => {
      written = send(result.current);
    });
    await waitFor(() => expect(answer).toBeDefined());
    expect(busyFlags(result.current)).toEqual({ isTakingOut: false, isAddingNote: false, isPuttingBack: false, [flag]: true });

    await act(async () => {
      answer?.(json(200, answered));
      await written;
    });
    expect(busyFlags(result.current)).toEqual({ isTakingOut: false, isAddingNote: false, isPuttingBack: false });
  });

  it.each([
    [409, CHANGED],
    [404, `Item with ID '${out.id}' does not exist.`],
  ])('has the page read the item again when a write is refused with %i, telling the server\'s reason', async (status, reason) => {
    const { onItemChange, onOutdated, outcome } = await write('put-back', json(status, { message: reason }), (actions) => actions.putBack(out));

    expect(outcome).toBe('outdated');
    expect(onOutdated).toHaveBeenCalledTimes(1);
    expect(onItemChange).not.toHaveBeenCalled();
    expect(await screen.findByText(reason)).toBeTruthy();
  });

  it('tells the server\'s reason when it refuses what was entered', async () => {
    await write('notes', json(400, { message: 'A note can be at most 1000 characters long.' }), (actions) => actions.addNote(out, 'Bea has it'));

    expect(await screen.findByText('A note can be at most 1000 characters long.')).toBeTruthy();
  });

  it.each([
    ['a refused note', json(400, { message: 'A note can be at most 1000 characters long.' })],
    ['an unreachable server', 'unreachable' as const],
  ])('leaves the item as it is after %s, so what was entered can be sent again', async (_, answer) => {
    const { onItemChange, onOutdated, outcome } = await write('notes', answer, (actions) => actions.addNote(out, 'Bea has it'));

    expect(outcome).toBe('failed');
    expect(onItemChange).not.toHaveBeenCalled();
    expect(onOutdated).not.toHaveBeenCalled();
  });
});
