import { useRef, type ChangeEvent } from 'react';
import { Button, type ButtonProps } from './Button';

export interface PhotoPickerProps extends Omit<ButtonProps, 'onClick' | 'type'> {
  onPick: (photo: File) => void;
}

/**
 * A button that lets the user pick a photo. On a phone it offers the camera as well as the photo library.
 */
export function PhotoPicker({ onPick, children, ...buttonProps }: PhotoPickerProps) {
  const inputRef = useRef<HTMLInputElement>(null);

  const handleChange = (event: ChangeEvent<HTMLInputElement>) => {
    const photo = event.target.files?.[0];
    // Cleared, so picking the same photo again still counts as a pick.
    event.target.value = '';
    if (photo) {
      onPick(photo);
    }
  };

  return (
    <>
      <input
        ref={inputRef}
        type="file"
        accept="image/*"
        className="hidden"
        onChange={handleChange}
      />
      <Button type="button" {...buttonProps} onClick={() => inputRef.current?.click()}>
        {children}
      </Button>
    </>
  );
}
