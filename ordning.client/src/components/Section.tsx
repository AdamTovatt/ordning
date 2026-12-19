import { useId, type KeyboardEvent, type ReactNode } from 'react';

/**
 * A titled card, as the Account page lays out each of its parts. `icon` sits in the card's top right corner;
 * `onClick` makes the whole card a button, reached by keyboard too. `className` adds to the card's own, such as its
 * spacing.
 */
export function Section({ title, icon, onClick, className = '', children }: {
  title: string;
  icon?: ReactNode;
  onClick?: () => void;
  className?: string;
  children: ReactNode;
}) {
  const titleId = useId();

  const handleKeyDown = (event: KeyboardEvent) => {
    if (event.key === 'Enter' || event.key === ' ') {
      event.preventDefault();
      onClick?.();
    }
  };

  return (
    <section aria-labelledby={titleId}>
      <h2 id={titleId} className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">{title}</h2>
      <div
        className={`bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4 ${icon ? 'relative' : ''} ${onClick ? 'cursor-pointer hover:border-[var(--brand-color-light)] transition-colors' : ''} ${className}`}
        {...(onClick ? { role: 'button', tabIndex: 0, onClick, onKeyDown: handleKeyDown } : {})}
      >
        {icon && <span className="absolute top-4 right-4 text-[var(--color-fg)] opacity-40">{icon}</span>}
        {icon ? <div className="pr-6">{children}</div> : children}
      </div>
    </section>
  );
}
