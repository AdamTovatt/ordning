import { IconPackageExport } from '@tabler/icons-react';

/** Marks an item that is taken out of its usual location. */
export function TakenOutBadge() {
  return (
    <span className="inline-flex items-center gap-1 px-1.5 py-0.5 rounded text-xs font-medium border border-[var(--color-warning)] text-[var(--color-warning)]">
      <IconPackageExport size={14} />
      Taken out
    </span>
  );
}
