// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiError } from './apiClient';
import { removeItemPhoto, setItemPhoto } from './itemPhotos';
import { saveSession } from './session';
import { assertNoStrayRequests, fakeServer, firstSession, json } from '../test/fakeServer';

const ITEM_ID = '9f3c1a52-0d7e-4b8a-9c1d-2e5f6a7b8c9d';
const PHOTO_PATH = `/api/Item/${ITEM_ID}/photo`;
const ITEM = { id: ITEM_ID, name: 'Drill', locationId: 'shelf-a', properties: {}, photo: null };

describe('itemPhotos', () => {
  beforeEach(() => {
    localStorage.clear();
    saveSession(firstSession);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  it('sends the photo as the form\'s photo field and answers the item', async () => {
    const seen = fakeServer({ [PHOTO_PATH]: [json(200, ITEM)] });

    const item = await setItemPhoto(ITEM_ID, new File(['jpeg bytes'], 'drill.jpg', { type: 'image/jpeg' }));

    expect(item).toEqual(ITEM);
    expect(seen).toHaveLength(1);
    expect(seen[0].method).toBe('PUT');
    expect(seen[0].body).toContain('name="photo"; filename="drill.jpg"');
    expect(seen[0].body).toContain('jpeg bytes');
  });

  it('says the photo is too large when a 413 comes back, though a proxy answers it with a page of HTML', async () => {
    fakeServer({ [PHOTO_PATH]: [new Response('<html><body>413 Request Entity Too Large</body></html>', { status: 413, headers: { 'Content-Type': 'text/html' } })] });

    const upload = setItemPhoto(ITEM_ID, new File(['jpeg bytes'], 'drill.jpg'));

    await expect(upload).rejects.toBeInstanceOf(ApiError);
    await expect(upload).rejects.toMatchObject({ message: 'The photo is too large to upload.', status: 413 });
  });

  it('passes on any other refusal with the server\'s own message', async () => {
    fakeServer({ [PHOTO_PATH]: [json(400, { message: 'The photo must be a JPEG, PNG, WebP or HEIC/HEIF image.' })] });

    const upload = setItemPhoto(ITEM_ID, new File(['GIF89a'], 'lamp.gif'));

    await expect(upload).rejects.toMatchObject({ message: 'The photo must be a JPEG, PNG, WebP or HEIC/HEIF image.', status: 400 });
  });

  it('removes the photo and answers the item without one', async () => {
    const seen = fakeServer({ [PHOTO_PATH]: [json(200, ITEM)] });

    expect(await removeItemPhoto(ITEM_ID)).toEqual(ITEM);
    expect(seen.map((request) => request.method)).toEqual(['DELETE']);
  });
});
