import type { ReactNode } from 'react';

const SIZES = {
  md: 'px-2 py-1 text-sm bg-[var(--elevation-level-3-dark)]',
  // For a tag inside a list's row, a level above the row's own background.
  sm: 'px-1.5 py-0.5 text-xs bg-[var(--elevation-level-4-dark)] opacity-80',
};

/** An account's role as a tag. `action`, such as a button that removes the role, sits at its right end. */
export function RoleTag({ role, size = 'md', action }: { role: string; size?: keyof typeof SIZES; action?: ReactNode }) {
  return (
    <span className={`inline-flex items-center gap-1 border border-[var(--color-border)] rounded text-[var(--color-fg)] ${SIZES[size]} ${action ? 'pr-1' : ''}`}>
      {role}
      {action}
    </span>
  );
}
