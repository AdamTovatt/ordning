// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import toast, { Toaster } from 'react-hot-toast';
import { AddItemPage } from './AddItemPage';
import { saveSession } from '../services/session';
import { assertNoStrayRequests, fakeServer, firstSession, json } from '../test/fakeServer';
import { anItem } from '../test/items';
import type { components } from '../types/api';

type LocationTreeNode = components['schemas']['LocationTreeNode'];

const ITEM_ID = '9f3c1a52-0d7e-4b8a-9c1d-2e5f6a7b8c9d';
const ITEM = anItem({ id: ITEM_ID, locationId: 'shelf-a' });
const LOCATIONS: LocationTreeNode[] = [{
  location: {
    id: 'shelf-a',
    name: 'Shelf A',
    description: null,
    parentLocationId: null,
    createdAt: '2026-11-01T10:00:00Z',
    updatedAt: '2026-11-01T10:00:00Z',
  },
  children: [],
}];

/** The item's page, as far as the hand-off goes: which photo it was handed to offer again. */
function ItemPageProbe() {
  const state = useLocation().state as { unsavedPhoto?: File } | null;
  return <p>{`The item's page, offering ${state?.unsavedPhoto?.name ?? 'no photo'}`}</p>;
}

describe('AddItemPage', () => {
  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
    localStorage.setItem('lastSelectedLocationId', 'shelf-a');
    vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:photo-to-add');
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => {});
  });

  afterEach(() => {
    toast.remove();
    cleanup();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  async function addDrillWithPhoto(photo: File): Promise<void> {
    const { container } = render(
      <MemoryRouter initialEntries={['/items/new']}>
        <Toaster />
        <Routes>
          <Route path="/items/new" element={<AddItemPage />} />
          <Route path="/items/:id" element={<ItemPageProbe />} />
          <Route path="/dashboard" element={<p>The dashboard</p>} />
        </Routes>
      </MemoryRouter>,
    );
    await userEvent.type(screen.getByLabelText('Name'), 'Drill');
    await userEvent.upload(container.querySelector('input[type="file"]') as HTMLInputElement, photo);
    await userEvent.click(screen.getByRole('button', { name: 'Create Item' }));
  }

  it('creates the item, then uploads its photo, and goes on to the dashboard', async () => {
    const seen = fakeServer({
      '/api/Location/tree': [json(200, LOCATIONS)],
      '/api/Item': [json(201, ITEM)],
      [`/api/Item/${ITEM_ID}/photo`]: [json(200, { ...ITEM, photo: { thumbnailUrl: '/thumbnail', previewUrl: '/preview' } })],
    });

    await addDrillWithPhoto(new File(['jpeg bytes'], 'drill.jpg', { type: 'image/jpeg' }));

    expect(await screen.findByText('The dashboard')).toBeTruthy();
    expect(seen.filter((request) => request.url.startsWith('/api/Item')).map((request) => `${request.method} ${request.url}`))
      .toEqual(['POST /api/Item', `PUT /api/Item/${ITEM_ID}/photo`]);
  });

  it('opens the item\'s page with the photo to offer again when the upload fails, saying why', async () => {
    fakeServer({
      '/api/Location/tree': [json(200, LOCATIONS)],
      '/api/Item': [json(201, ITEM)],
      [`/api/Item/${ITEM_ID}/photo`]: [json(502, { message: 'The photo store did not answer. Please try again later.' })],
    });

    await addDrillWithPhoto(new File(['jpeg bytes'], 'drill.jpg', { type: 'image/jpeg' }));

    expect(await screen.findByText('The item\'s page, offering drill.jpg')).toBeTruthy();
    expect(await screen.findByText('Item created, but its photo did not upload: The photo store did not answer. Please try again later.')).toBeTruthy();
  });
});
