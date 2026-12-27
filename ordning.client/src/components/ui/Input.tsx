import { type InputHTMLAttributes, type ReactNode, forwardRef } from 'react';

export interface InputProps extends InputHTMLAttributes<HTMLInputElement> {
  error?: string;
  label?: string;
  /**
   * Shown inside the field at its left end, such as an icon that says what the field is for. Clicks pass through it to the field.
   * A search field passes `<IconSearch size={20} />` here; that one prop is all the search fields share, so they have no
   * component of their own. It and `endElement` are drawn and padded for independently, so either may be given with the other.
   */
  startElement?: ReactNode;
  /** Shown inside the field at its right end, such as a button that acts on what was typed. */
  endElement?: ReactNode;
}

export const Input = forwardRef<HTMLInputElement, InputProps>(
  ({ error, label, startElement, endElement, className = '', id, ...props }, ref) => {
    const inputId = id || label?.toLowerCase().replace(/\s+/g, '-');

    return (
      <div className="flex flex-col gap-2 w-full">
        {label && (
          <label
            htmlFor={inputId}
            className="text-sm font-medium text-[var(--color-fg)]"
          >
            {label}
          </label>
        )}
        <div className="relative w-full">
          <input
            ref={ref}
            id={inputId}
            className={`
              w-full px-4 py-3 rounded-md
              bg-[var(--elevation-level-2-dark)] text-[var(--color-fg)]
              border border-[var(--color-border)]
              placeholder:text-[var(--color-fg)] placeholder:opacity-50
              focus:outline-none focus:border-[var(--elevation-level-4-dark)] focus:shadow-[0_0_8px_2px_rgba(121,94,169,0.15)]
              disabled:opacity-60 disabled:cursor-not-allowed
              transition-[border-color,box-shadow]
              ${startElement ? 'pl-12' : ''}
              ${endElement ? 'pr-10' : ''}
              ${error ? 'border-danger-dark' : ''}
              ${className}
            `}
            {...props}
          />
          {startElement && (
            <div className="absolute left-4 top-1/2 -translate-y-1/2 z-10 flex items-center pointer-events-none text-[var(--color-fg)] opacity-50">
              {startElement}
            </div>
          )}
          {endElement && (
            <div className="absolute right-3 top-1/2 -translate-y-1/2 z-10 flex items-center">
              {endElement}
            </div>
          )}
        </div>
        {error && (
          <span className="text-sm text-danger-dark">{error}</span>
        )}
      </div>
    );
  }
);

Input.displayName = 'Input';
