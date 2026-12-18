import type { ReactNode } from 'react';
import type { components } from '../types/api';
import { Field } from './Field';
import { IdTag } from './IdTag';
import { Section } from './Section';

type User = components['schemas']['User'];

/** An account's id, display name and email as a `Section`; `children` adds fields after them. */
export function UserInfo({ user, children }: { user: User; children?: ReactNode }) {
  return (
    <Section title="User Information" className="space-y-2">
      <Field label="User ID">
        <IdTag id={user.id} />
      </Field>
      <Field label="Display Name">
        <div className="text-[var(--color-fg)]">{user.displayName}</div>
      </Field>
      <Field label="Email">
        <div className="text-[var(--color-fg)]">{user.email}</div>
      </Field>
      {children}
    </Section>
  );
}
