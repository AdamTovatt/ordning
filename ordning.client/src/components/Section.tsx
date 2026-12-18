import { useId, type ReactNode } from 'react';

/** A titled card, as the Account page lays out each of its parts. `className` adds to the card's own, such as its spacing. */
export function Section({ title, className = '', children }: { title: string; className?: string; children: ReactNode }) {
  const titleId = useId();
  return (
    <section aria-labelledby={titleId}>
      <h2 id={titleId} className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">{title}</h2>
      <div className={`bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4 ${className}`}>
        {children}
      </div>
    </section>
  );
}
