// @vitest-environment happy-dom
import { afterEach, describe, expect, it } from 'vitest';
import { cleanup, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { ItemListEntry } from './ItemListEntry';
import { anItem } from '../test/items';

describe('ItemListEntry', () => {
  afterEach(() => {
    cleanup();
  });

  it('marks an item that is taken out, and opens its page', () => {
    const item = anItem({ takeOut: { takenOutAt: '2026-12-18T10:00:00Z', note: 'Lent to Bea' } });

    render(<MemoryRouter><ItemListEntry item={item} surface="page" /></MemoryRouter>);

    const entry = screen.getByRole('link');
    expect(entry.getAttribute('href')).toBe(`/items/${item.id}`);
    expect(entry.textContent).toContain('Drill');
    expect(entry.textContent).toContain('Taken out');
  });

  it('leaves the mark off an item that is in, and shows its location only when asked', () => {
    const item = anItem();

    render(
      <MemoryRouter>
        <ItemListEntry item={item} surface="card" />
        <ItemListEntry item={item} surface="page" showLocation />
      </MemoryRouter>,
    );

    const [withoutLocation, withLocation] = screen.getAllByRole('link');
    expect(screen.queryByText('Taken out')).toBeNull();
    expect(withoutLocation.textContent).not.toContain('garage-shelf');
    expect(withLocation.textContent).toContain('garage-shelf');
  });

  it('shows the thumbnail of an item with a photo, and none for one without', () => {
    const withPhoto = anItem({ photo: { thumbnailUrl: '/thumbnail-of-the-drill', previewUrl: '/preview-of-the-drill' } });

    render(
      <MemoryRouter>
        <ItemListEntry item={withPhoto} surface="page" />
        <ItemListEntry item={anItem()} surface="page" />
      </MemoryRouter>,
    );

    const [photographed, plain] = screen.getAllByRole('link');
    expect(photographed.querySelector('img')?.getAttribute('src')).toBe('/thumbnail-of-the-drill');
    expect(plain.querySelector('img')).toBeNull();
  });
});
