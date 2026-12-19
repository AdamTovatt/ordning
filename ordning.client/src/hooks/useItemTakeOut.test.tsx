// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, renderHook, waitFor } from '@testing-library/react';
import toast from 'react-hot-toast';
import { useItemTakeOut, type ItemTakeOutActions, type ItemTakeOutWriteOutcome } from './useItemTakeOut';
import { saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json, type Answer } from '../test/fakeServer';
import { anItem } from '../test/items';

const out = anItem({ takeOut: { takenOutAt: '2026-12-18T10:00:00Z', note: 'Lent to Bea' }, lastSeq: 7 });
const answered = anItem({ lastSeq: 8 });

type BusyFlag = 'isTakingOut' | 'isAddingNote' | 'isPuttingBack';

/** Each write, the path it goes to, the body it sends for `out`, and the flag that shows it busy. */
const WRITES: [string, string, (actions: ItemTakeOutActions) => Promise<ItemTakeOutWriteOutcome>, object, BusyFlag][] = [
  ['take-out', 'take-out', (actions) => actions.takeOut(out, 'Lent to Cy'), { note: 'Lent to Cy', expectedSeq: 7 }, 'isTakingOut'],
  ['new note', 'notes', (actions) => actions.addNote(out, 'Bea has it'), { note: 'Bea has it', expectedSeq: 7 }, 'isAddingNote'],
  ['put-back', 'put-back', (actions) => actions.putBack(out), { expectedSeq: 7 }, 'isPuttingBack'],
];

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
    const { result } = renderHook(() => useItemTakeOut(onItemChange, onOutdated));
    let outcome: ItemTakeOutWriteOutcome | undefined;
    await act(async () => {
      outcome = await send(result.current);
    });
    return { seen, onItemChange, onOutdated, outcome };
  }

  it.each(WRITES)('sends a %s as of the history the page saw, and hands the page the item it answers', async (_, path, send, body) => {
    const { seen, onItemChange, onOutdated, outcome } = await write(path, json(200, answered), send);

    expect(seen.map((request) => [request.method, request.url, JSON.parse(request.body)])).toEqual([
      ['POST', `/api/Item/${out.id}/${path}`, body],
    ]);
    expect(outcome).toBe('done');
    expect(onItemChange).toHaveBeenCalledWith(answered);
    expect(onOutdated).not.toHaveBeenCalled();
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

  it.each([409, 404])('has the page read the item again when a write is refused with %i', async (status) => {
    const { onItemChange, onOutdated, outcome } = await write('put-back', json(status, { message: 'Someone else changed this item since you last saw it. Check it and try again.' }), (actions) => actions.putBack(out));

    expect(outcome).toBe('outdated');
    expect(onOutdated).toHaveBeenCalledTimes(1);
    expect(onItemChange).not.toHaveBeenCalled();
  });

  it.each([
    ['a refused note', json(400, { message: 'A note may be at most 1000 characters.' })],
    ['an unreachable server', 'unreachable' as const],
  ])('leaves the item as it is after %s, so what was entered can be sent again', async (_, answer) => {
    const { onItemChange, onOutdated, outcome } = await write('notes', answer, (actions) => actions.addNote(out, 'Bea has it'));

    expect(outcome).toBe('failed');
    expect(onItemChange).not.toHaveBeenCalled();
    expect(onOutdated).not.toHaveBeenCalled();
  });
});
