// @vitest-environment happy-dom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { act, cleanup, fireEvent, render, screen } from '@testing-library/react';
import { Photo } from './Photo';
import { assertNoStrayRequests, fakeServer } from '../../test/fakeServer';

const PATH = '/api/Item/9f3c1a52-0d7e-4b8a-9c1d-2e5f6a7b8c9d/photo/thumbnail';
const SRC = `${PATH}?file=4b1d2c3e-5f6a-4b7c-8d9e-0f1a2b3c4d5e&expires=1797638400&sig=signed`;

function notReady(retryAfterSeconds: string | null): Response {
  return new Response(null, { status: 503, headers: retryAfterSeconds === null ? {} : { 'Retry-After': retryAfterSeconds } });
}

describe('Photo', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    cleanup();
    vi.useRealTimers();
    vi.unstubAllGlobals();
    assertNoStrayRequests();
  });

  /** Lets the photo's check of its URL answer, without moving the clock. */
  async function settle(): Promise<void> {
    await act(async () => {
      await vi.advanceTimersByTimeAsync(0);
    });
  }

  async function wait(ms: number): Promise<void> {
    await act(async () => {
      await vi.advanceTimersByTimeAsync(ms);
    });
  }

  /** The image fails to load, as a browser's does on any error status, and the photo checks why. */
  async function failToLoad(container: HTMLElement): Promise<void> {
    const image = container.querySelector('img');
    expect(image, 'There was no image to fail.').not.toBeNull();
    fireEvent.error(image!);
    await settle();
  }

  function isBroken(): boolean {
    return screen.queryByRole('img', { name: 'Drill (could not be loaded)' }) !== null;
  }

  it('shows the photo once it loads, without the placeholder', () => {
    const { container } = render(<Photo src={SRC} alt="Drill" />);

    fireEvent.load(container.querySelector('img')!);

    // happy-dom lays nothing out, so the class the image is hidden by until it loads is all there is to see of it.
    expect(container.querySelector('img')!.className).not.toContain('opacity-0');
    expect(container.querySelector('[role="img"]')).toBeNull();
  });

  it('waits as long as Retry-After says while the photo is still being made, then asks for it again', async () => {
    const seen = fakeServer({ [PATH]: [notReady('3')] });
    const { container } = render(<Photo src={SRC} alt="Drill" />);
    const first = container.querySelector('img');

    await failToLoad(container);
    expect(container.querySelector('img')).toBeNull();
    await wait(2999);
    expect(container.querySelector('img')).toBeNull();
    await wait(1);

    const second = container.querySelector('img');
    expect(second).not.toBeNull();
    expect(second).not.toBe(first);
    expect(isBroken()).toBe(false);
    expect(seen.map((request) => request.url)).toEqual([SRC]);
  });

  it('waits five seconds for a 503 without a Retry-After it can read', async () => {
    fakeServer({ [PATH]: [notReady(null)] });
    const { container } = render(<Photo src={SRC} alt="Drill" />);

    await failToLoad(container);
    await wait(4999);
    expect(container.querySelector('img')).toBeNull();
    await wait(1);

    expect(container.querySelector('img')).not.toBeNull();
  });

  it.each([
    ['an expired or forged URL', 403],
    ['a photo since replaced or removed', 404],
    ['the photo store down', 502],
  ])('shows a broken photo at once for %s, and never asks again', async (_, status) => {
    const seen = fakeServer({ [PATH]: [new Response(null, { status })] });
    const { container } = render(<Photo src={SRC} alt="Drill" />);

    await failToLoad(container);
    await wait(10 * 60 * 1000);

    expect(isBroken()).toBe(true);
    expect(container.querySelector('img')).toBeNull();
    expect(seen).toHaveLength(1);
  });

  it('starts over for a new URL, as a replaced photo has, after the last one was shown broken', async () => {
    const replacedSrc = `${PATH}?file=7c2e9d14-3b5a-4f6c-9e8d-1a2b3c4d5e6f&expires=1797638400&sig=replaced`;
    const seen = fakeServer({ [PATH]: [new Response(null, { status: 404 })] });
    const { container, rerender } = render(<Photo src={SRC} alt="Drill" />);
    await failToLoad(container);
    expect(isBroken()).toBe(true);

    rerender(<Photo src={replacedSrc} alt="Drill" />);

    expect(isBroken()).toBe(false);
    expect(container.querySelector('img')?.getAttribute('src')).toBe(replacedSrc);
    expect(seen).toHaveLength(1);
  });

  it('shows a broken photo when its URL cannot be reached', async () => {
    fakeServer({ [PATH]: ['unreachable'] });
    const { container } = render(<Photo src={SRC} alt="Drill" />);

    await failToLoad(container);

    expect(isBroken()).toBe(true);
  });

  it('tries again right away, once, when the photo was made between the image\'s request and the check', async () => {
    const seen = fakeServer({ [PATH]: [new Response('webp bytes', { status: 200 })] });
    const { container } = render(<Photo src={SRC} alt="Drill" />);

    await failToLoad(container);
    expect(container.querySelector('img')).not.toBeNull();
    expect(isBroken()).toBe(false);

    // An image the browser cannot show fails again however often it is asked for.
    await failToLoad(container);

    expect(isBroken()).toBe(true);
    expect(seen).toHaveLength(2);
  });

  it('gives up on a photo still not made two minutes after it was first found not ready', async () => {
    const seen = fakeServer({ [PATH]: [notReady('30')] });
    const { container } = render(<Photo src={SRC} alt="Drill" />);

    // Not ready at 0, 30, 60 and 90 seconds, each wait ending by the two minutes.
    for (let check = 0; check < 4; check++) {
      await failToLoad(container);
      expect(isBroken(), `Gave up at check ${check + 1}.`).toBe(false);
      await wait(30_000);
    }

    // At 120 seconds, a further wait would end after the two minutes.
    await failToLoad(container);

    expect(isBroken()).toBe(true);
    expect(seen).toHaveLength(5);
  });
});
