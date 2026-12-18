// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { cleanup, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { PhotoField } from './PhotoField';

describe('PhotoField', () => {
  const urls = new Map<Blob | MediaSource, string>();
  let revoked: string[] = [];

  beforeEach(() => {
    urls.clear();
    revoked = [];
    vi.spyOn(URL, 'createObjectURL').mockImplementation((file: Blob | MediaSource) => {
      const url = `blob:preview-${urls.size + 1}`;
      urls.set(file, url);
      return url;
    });
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation((url: string) => {
      revoked.push(url);
    });
  });

  afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
  });

  function renderField(onChange = vi.fn()) {
    const rendered = render(<PhotoField onChange={onChange} />);
    const input = rendered.container.querySelector('input[type="file"]') as HTMLInputElement;
    return { ...rendered, pick: (photo: File) => userEvent.upload(input, photo) };
  }

  it('shows the picked photo from the device with its name, and hands it to the form', async () => {
    const onChange = vi.fn();
    const drill = new File(['jpeg bytes'], 'drill.jpg', { type: 'image/jpeg' });
    const { pick } = renderField(onChange);

    await pick(drill);

    expect(screen.getByRole('img', { name: 'Photo to add' }).getAttribute('src')).toBe(urls.get(drill));
    expect(screen.getByText('drill.jpg')).toBeTruthy();
    expect(onChange).toHaveBeenLastCalledWith(drill);
  });

  it('frees each photo\'s URL once it is replaced or removed, and hands the form no photo once removed', async () => {
    const onChange = vi.fn();
    const first = new File(['jpeg bytes'], 'first.jpg', { type: 'image/jpeg' });
    const second = new File(['jpeg bytes'], 'second.jpg', { type: 'image/jpeg' });
    const { pick } = renderField(onChange);

    await pick(first);
    await pick(second);
    expect(revoked).toEqual([urls.get(first)]);

    await userEvent.click(screen.getByRole('button', { name: 'Remove photo' }));
    expect(revoked).toEqual([urls.get(first), urls.get(second)]);
    expect(onChange).toHaveBeenLastCalledWith(null);
  });

  it('frees the photo\'s URL once the form is gone', async () => {
    const drill = new File(['jpeg bytes'], 'drill.jpg', { type: 'image/jpeg' });
    const { pick, unmount } = renderField();
    await pick(drill);

    unmount();

    expect(revoked).toEqual([urls.get(drill)]);
  });
});
