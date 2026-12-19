import type { ReactNode } from 'react';

/**
 * A panel in the warning colour, for something about what a page shows that needs attention: a heading with its
 * icon, then what there is to say and do about it. `label` names the panel for a screen reader.
 */
export function WarningPanel({ label, icon, heading, children }: {
  label: string;
  icon: ReactNode;
  heading: ReactNode;
  children: ReactNode;
}) {
  return (
    <section aria-label={label} className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-warning)] rounded-md p-4 space-y-3">
      <div className="flex items-center gap-2 text-[var(--color-warning)] font-medium">
        {icon}
        <span>{heading}</span>
      </div>
      {children}
    </section>
  );
}
