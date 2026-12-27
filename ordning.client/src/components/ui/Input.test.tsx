// @vitest-environment happy-dom
import { afterEach, describe, expect, it } from 'vitest';
import { cleanup, render, screen } from '@testing-library/react';
import { Input } from './Input';

function classesOf(element: Element | null): string[] {
  return element?.className.split(/\s+/) ?? [];
}

describe('Input', () => {
  afterEach(() => {
    cleanup();
  });

  // happy-dom paints nothing, so what is drawn over what, and whether a click lands on the field, can't be
  // checked here. The case pins the structure that decides them instead: the start element inside the
  // field's positioned wrapper, letting clicks through, and the padding that leaves room for it.
  it('draws its start element inside the field and pads the field for it', () => {
    render(
      <>
        <Input placeholder="Search" startElement={<span data-testid="start" />} />
        <Input placeholder="Plain" />
      </>
    );

    const input = screen.getByPlaceholderText('Search');
    const start = screen.getByTestId('start');
    expect(input.parentElement?.contains(start)).toBe(true);
    expect(classesOf(start.parentElement)).toContain('pointer-events-none');
    expect(classesOf(input)).toContain('pl-12');
    expect(classesOf(screen.getByPlaceholderText('Plain'))).not.toContain('pl-12');
  });
});
