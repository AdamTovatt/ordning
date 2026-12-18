import { useState } from 'react';
import { IconEye, IconEyeOff } from '@tabler/icons-react';
import { Input, type InputProps } from './Input';
import { IconButton } from './IconButton';

export type PasswordInputProps = Omit<InputProps, 'type' | 'endElement'>;

/**
 * An `Input` for a password, with a button that shows or hides what was typed. It keeps whether it is
 * shown itself, so a page uses it as it would a plain password field.
 */
export function PasswordInput({ disabled, ...props }: PasswordInputProps) {
  const [visible, setVisible] = useState(false);
  return (
    <Input
      {...props}
      type={visible ? 'text' : 'password'}
      disabled={disabled}
      endElement={
        <IconButton
          type="button"
          onClick={() => setVisible(!visible)}
          disabled={disabled}
          size="sm"
          aria-label={visible ? 'Hide password' : 'Show password'}
        >
          {visible ? <IconEyeOff size={16} /> : <IconEye size={16} />}
        </IconButton>
      }
    />
  );
}
