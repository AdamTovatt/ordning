// @vitest-environment happy-dom
import { afterEach, describe, expect, it } from 'vitest';
import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { PhotoPreview } from './PhotoPreview';

describe('PhotoPreview', () => {
  afterEach(() => {
    cleanup();
  });

  function shownImage(): HTMLImageElement | null {
    return screen.queryByRole('img', { name: 'Photo to add' }) as HTMLImageElement | null;
  }

  it('shows the picked photo from the device', () => {
    render(<PhotoPreview src="blob:drill-jpeg" alt="Photo to add" />);

    expect(shownImage()?.getAttribute('src')).toBe('blob:drill-jpeg');
  });

  it('says there is no preview of a file the browser cannot draw, rather than showing it broken', () => {
    render(<PhotoPreview src="blob:drill-heic" alt="Photo to add" />);

    fireEvent.error(shownImage()!);

    expect(shownImage()).toBeNull();
    expect(screen.getByRole('img', { name: 'Photo to add (no preview)' })).toBeTruthy();
  });

  it('shows a file picked after one it could not draw', () => {
    const { rerender } = render(<PhotoPreview src="blob:drill-heic" alt="Photo to add" />);
    fireEvent.error(shownImage()!);

    rerender(<PhotoPreview src="blob:drill-jpeg" alt="Photo to add" />);

    expect(shownImage()?.getAttribute('src')).toBe('blob:drill-jpeg');
  });
});
