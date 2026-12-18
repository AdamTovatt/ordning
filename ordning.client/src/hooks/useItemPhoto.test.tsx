// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ReactNode } from 'react';
import { MemoryRouter } from 'react-router-dom';
import { act, cleanup, renderHook, screen } from '@testing-library/react';
import toast, { Toaster } from 'react-hot-toast';
import { useItemPhoto, type UnsavedPhotoState } from './useItemPhoto';
import { saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json } from '../test/fakeServer';

const ITEM_ID = '9f3c1a52-0d7e-4b8a-9c1d-2e5f6a7b8c9d';
const PHOTO_PATH = `/api/Item/${ITEM_ID}/photo`;
const ITEM_WITH_PHOTO = {
  id: ITEM_ID,
  name: 'Drill',
  locationId: 'shelf-a',
  properties: {},
  photo: { thumbnailUrl: '/thumbnail', previewUrl: '/preview' },
};
const ITEM_WITHOUT_PHOTO = { ...ITEM_WITH_PHOTO, photo: null };
const STORE_DOWN = 'The photo store did not answer. Please try again later.';

describe('useItemPhoto', () => {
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

  /** The hook on the item's page, reached as AddItemPage reaches it, with `state` in the router, and its toasts. */
  function onTheItemsPage(state: unknown, onItemChange = vi.fn()) {
    function Router({ children }: { children: ReactNode }) {
      return (
        <MemoryRouter initialEntries={[{ pathname: `/items/${ITEM_ID}`, state }]}>
          <Toaster />
          {children}
        </MemoryRouter>
      );
    }

    return renderHook(() => useItemPhoto(ITEM_ID, onItemChange), { wrapper: Router });
  }

  it('offers the photo AddItemPage could not upload', () => {
    const photo = new File(['jpeg bytes'], 'drill.jpg');
    const handedOver: UnsavedPhotoState = { unsavedPhoto: photo };

    const { result } = onTheItemsPage(handedOver);

    expect(result.current.unsavedPhoto).toBe(photo);
  });

  it.each([
    ['no state', null],
    ['state without a photo', { somethingElse: true }],
    ['a photo that is no file', { unsavedPhoto: 'drill.jpg' }],
  ])('offers nothing for %s', (_, state) => {
    const { result } = onTheItemsPage(state);

    expect(result.current.unsavedPhoto).toBeNull();
  });

  it('forgets the photo AddItemPage could not upload once it is saved, and hands the page the item', async () => {
    fakeServer({ [PHOTO_PATH]: [json(200, ITEM_WITH_PHOTO)] });
    const photo = new File(['jpeg bytes'], 'drill.jpg');
    const onItemChange = vi.fn();
    const { result } = onTheItemsPage({ unsavedPhoto: photo }, onItemChange);

    await act(() => result.current.save(photo));

    expect(onItemChange).toHaveBeenCalledWith(ITEM_WITH_PHOTO);
    expect(result.current.unsavedPhoto).toBeNull();
  });

  it('keeps offering the photo when saving it fails again', async () => {
    fakeServer({ [PHOTO_PATH]: [json(502, { message: STORE_DOWN })] });
    const photo = new File(['jpeg bytes'], 'drill.jpg');
    const onItemChange = vi.fn();
    const { result } = onTheItemsPage({ unsavedPhoto: photo }, onItemChange);

    await act(() => result.current.save(photo));

    expect(onItemChange).not.toHaveBeenCalled();
    expect(result.current.unsavedPhoto).toBe(photo);
    expect(result.current.isSaving).toBe(false);
  });

  // The fallback messages are messageOf's, shown for a failure with no message of its own, which neither request throws:
  // a refusal carries the server's message or one for its status, and an unreachable server fetch's own error.
  it('tells the server\'s reason when a photo cannot be saved', async () => {
    fakeServer({ [PHOTO_PATH]: [json(502, { message: STORE_DOWN })] });
    const { result } = onTheItemsPage(null);

    await act(() => result.current.save(new File(['jpeg bytes'], 'drill.jpg')));

    expect(await screen.findByText(STORE_DOWN)).toBeTruthy();
  });

  it('removes the photo, hands the page the item and says so', async () => {
    const seen = fakeServer({ [PHOTO_PATH]: [json(200, ITEM_WITHOUT_PHOTO)] });
    const onItemChange = vi.fn();
    const { result } = onTheItemsPage(null, onItemChange);

    await act(() => result.current.remove());

    expect(onItemChange).toHaveBeenCalledWith(ITEM_WITHOUT_PHOTO);
    expect(await screen.findByText('Photo removed')).toBeTruthy();
    expect(seen.map((request) => `${request.method} ${request.url}`)).toEqual([`DELETE ${PHOTO_PATH}`]);
  });

  it('tells the server\'s reason when a photo cannot be removed, and leaves the item as it is', async () => {
    fakeServer({ [PHOTO_PATH]: [json(502, { message: STORE_DOWN })] });
    const onItemChange = vi.fn();
    const { result } = onTheItemsPage(null, onItemChange);

    await act(() => result.current.remove());

    expect(onItemChange).not.toHaveBeenCalled();
    expect(await screen.findByText(STORE_DOWN)).toBeTruthy();
  });

  it('marks the photo as being removed until the server answers', async () => {
    let answer: (response: Response) => void = () => {};
    const answered = new Promise<Response>((resolve) => {
      answer = resolve;
    });
    fakeServer({ [PHOTO_PATH]: [() => answered] });
    const { result } = onTheItemsPage(null);

    let removing: Promise<void> = Promise.resolve();
    act(() => {
      removing = result.current.remove();
    });
    expect(result.current.isRemoving).toBe(true);
    await act(async () => {
      answer(json(200, ITEM_WITHOUT_PHOTO));
      await removing;
    });

    expect(result.current.isRemoving).toBe(false);
  });

  it('forgets the photo when it is dismissed', () => {
    const { result } = onTheItemsPage({ unsavedPhoto: new File(['jpeg bytes'], 'drill.jpg') });

    act(() => result.current.dismissUnsavedPhoto());

    expect(result.current.unsavedPhoto).toBeNull();
  });
});
