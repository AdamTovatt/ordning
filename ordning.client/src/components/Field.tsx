import type { ReactNode } from 'react';

/** One labelled value inside a `Section`, such as an account's email. */
export function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div>
      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">{label}</div>
      {children}
    </div>
  );
}
