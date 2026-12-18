import { useState } from 'react';
import { IconPhoto } from '@tabler/icons-react';

export interface PhotoPreviewProps {
  /** A URL of the picked file's own on the device, as `URL.createObjectURL` makes. */
  src: string;
  alt: string;
  className?: string;
}

/**
 * A photo picked on the device, shown from the device before it is uploaded, sized by className. Asks no server, and
 * shows a placeholder, labelled as having no preview, for a file the browser cannot draw.
 */
export function PhotoPreview({ src, alt, className = '' }: PhotoPreviewProps) {
  // By URL: each picked file has a URL of its own, so the next file is drawn afresh.
  const [undrawableSrc, setUndrawableSrc] = useState<string | null>(null);
  const undrawable = undrawableSrc === src;

  return (
    <div className={`relative overflow-hidden bg-[var(--elevation-level-3-dark)] ${className}`}>
      {undrawable ? (
        <div
          role="img"
          aria-label={`${alt} (no preview)`}
          className="absolute inset-0 flex items-center justify-center text-[var(--color-fg)] opacity-40"
        >
          <IconPhoto className="w-1/3 h-1/3 max-w-[3rem] max-h-[3rem]" />
        </div>
      ) : (
        <img
          key={src}
          src={src}
          alt={alt}
          onError={() => setUndrawableSrc(src)}
          className="absolute inset-0 w-full h-full object-cover"
        />
      )}
    </div>
  );
}
