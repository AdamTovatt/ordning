import type { ReactNode } from 'react';

export interface ModalActionsProps {
  children: ReactNode;
}

/** The row of buttons at the foot of a dialog: a way back first, its action last. */
export function ModalActions({ children }: ModalActionsProps) {
  return <div className="flex gap-3 justify-end pt-2">{children}</div>;
}
