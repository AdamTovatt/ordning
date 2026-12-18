import { useEffect, useState } from 'react';
import { IconPhotoPlus, IconReplace, IconX } from '@tabler/icons-react';
import { Button, PhotoPicker, PhotoPreview } from './ui';

export interface PhotoFieldProps {
  /** Called with each photo picked, and with null once it is removed. */
  onChange: (photo: File | null) => void;
  disabled?: boolean;
}

interface PickedPhoto {
  file: File;
  previewUrl: string;
}

/**
 * A form's optional photo: picks one, shows it from the device with its name, and replaces or removes it.
 */
export function PhotoField({ onChange, disabled = false }: PhotoFieldProps) {
  const [picked, setPicked] = useState<PickedPhoto | null>(null);

  // Frees each preview once it is replaced, removed or the form is gone.
  useEffect(() => {
    if (!picked) return;
    return () => URL.revokeObjectURL(picked.previewUrl);
  }, [picked]);

  const pick = (file: File | null) => {
    setPicked(file ? { file, previewUrl: URL.createObjectURL(file) } : null);
    onChange(file);
  };

  return (
    <div className="space-y-1.5">
      <div className="flex items-center justify-between">
        <label className="text-sm font-medium text-[var(--color-fg)]">
          Photo (optional)
        </label>
        <PhotoPicker
          variant="ghost"
          size="sm"
          onPick={pick}
          icon={picked ? <IconReplace size={16} /> : <IconPhotoPlus size={16} />}
          disabled={disabled}
        >
          {picked ? 'Replace Photo' : 'Add Photo'}
        </PhotoPicker>
      </div>
      {picked && (
        <div className="flex items-center gap-3">
          <PhotoPreview
            src={picked.previewUrl}
            alt="Photo to add"
            className="w-20 h-20 shrink-0 rounded-md border border-[var(--color-border)]"
          />
          <span className="flex-1 min-w-0 truncate text-sm text-[var(--color-fg)] opacity-70">
            {picked.file.name}
          </span>
          <Button
            type="button"
            variant="ghost"
            size="sm"
            onClick={() => pick(null)}
            disabled={disabled}
            icon={<IconX size={16} />}
            className="shrink-0"
            aria-label="Remove photo"
          />
        </div>
      )}
    </div>
  );
}
