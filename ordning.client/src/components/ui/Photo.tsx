import { useEffect, useRef, useState } from 'react';
import { IconPhoto, IconPhotoOff } from '@tabler/icons-react';

export interface PhotoProps {
  src: string;
  alt: string;
  fit?: 'cover' | 'contain';
  className?: string;
}

// The server answers 503 with Retry-After for a size it is still making, as it may be just after an upload. A photo
// still not made after this long is shown as broken.
const giveUpAfterMs = 2 * 60 * 1000;

// For a 503 whose Retry-After the photo cannot read.
const defaultRetryAfterMs = 5000;

type PhotoState = 'loading' | 'loaded' | 'checking' | 'waiting' | 'failed';

type PhotoCheck =
  | { kind: 'ready' }
  | { kind: 'not-ready'; retryAfterMs: number }
  | { kind: 'unavailable' };

/**
 * A photo from a URL, sized by className. Shows a placeholder until it loads, and a broken-photo mark, labelled as one,
 * if it never does.
 */
export function Photo(props: PhotoProps) {
  // Keyed by its URL, so a new photo starts over instead of carrying on with the previous one's attempts.
  return <PhotoFromSource key={props.src} {...props} />;
}

function PhotoFromSource({ src, alt, fit = 'cover', className = '' }: PhotoProps) {
  const [attempt, setAttempt] = useState<number>(0);
  const [state, setState] = useState<PhotoState>('loading');
  const [waitMs, setWaitMs] = useState<number>(0);
  const notReadySince = useRef<number | null>(null);
  const retriedOnceReady = useRef<boolean>(false);

  // An image cannot see why it failed, so the URL is asked once for its status, and only a photo still being made is
  // tried again. Any other failure, such as an expired URL or a photo since replaced, would fail the same way again.
  useEffect(() => {
    if (state !== 'checking') {
      return;
    }

    const controller = new AbortController();
    void checkPhoto(src, controller.signal).then((check) => {
      if (controller.signal.aborted) {
        return;
      }

      if (check.kind === 'not-ready') {
        const now = Date.now();
        notReadySince.current ??= now;
        if (now - notReadySince.current + check.retryAfterMs > giveUpAfterMs) {
          setState('failed');
          return;
        }

        setWaitMs(check.retryAfterMs);
        setState('waiting');
      } else if (check.kind === 'ready' && !retriedOnceReady.current) {
        // Made between the image's request and this one. Only once, so an image the browser cannot show is not asked
        // for over and over.
        retriedOnceReady.current = true;
        setAttempt((previous) => previous + 1);
        setState('loading');
      } else {
        setState('failed');
      }
    });

    return () => controller.abort();
  }, [state, src]);

  useEffect(() => {
    if (state !== 'waiting') {
      return;
    }

    const timeout = window.setTimeout(() => {
      setAttempt((previous) => previous + 1);
      setState('loading');
    }, waitMs);

    return () => window.clearTimeout(timeout);
  }, [state, waitMs]);

  const PlaceholderIcon = state === 'failed' ? IconPhotoOff : IconPhoto;
  const placeholderLabel = state === 'failed' ? `${alt} (could not be loaded)` : alt;

  return (
    <div className={`relative overflow-hidden bg-[var(--elevation-level-3-dark)] ${className}`}>
      {state !== 'loaded' && (
        <div
          role="img"
          aria-label={placeholderLabel}
          className="absolute inset-0 flex items-center justify-center text-[var(--color-fg)] opacity-40"
        >
          <PlaceholderIcon className="w-1/3 h-1/3 max-w-[3rem] max-h-[3rem]" />
        </div>
      )}
      {/* Keyed by the attempt, so each attempt is a new image that asks the server again. */}
      {(state === 'loading' || state === 'loaded') && (
        <img
          key={attempt}
          src={src}
          alt={alt}
          loading="lazy"
          onLoad={() => setState('loaded')}
          onError={() => setState('checking')}
          className={`absolute inset-0 w-full h-full ${fit === 'cover' ? 'object-cover' : 'object-contain'} ${state === 'loaded' ? '' : 'opacity-0'}`}
        />
      )}
    </div>
  );
}

async function checkPhoto(src: string, signal: AbortSignal): Promise<PhotoCheck> {
  let response: Response;
  try {
    response = await fetch(src, { signal });
  } catch {
    return { kind: 'unavailable' };
  }

  if (response.ok) {
    return { kind: 'ready' };
  }

  if (response.status === 503) {
    const retryAfterSeconds = Number(response.headers.get('Retry-After'));
    return {
      kind: 'not-ready',
      retryAfterMs: Number.isFinite(retryAfterSeconds) && retryAfterSeconds > 0 ? retryAfterSeconds * 1000 : defaultRetryAfterMs,
    };
  }

  return { kind: 'unavailable' };
}
