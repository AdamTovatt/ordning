import createClient from 'openapi-fetch';
import type { paths } from '../types/api';
import { authFetch } from './authFetch';

export class ApiError extends Error {
  public status: number;

  constructor(message: string, status: number) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
  }
}

/**
 * Whether the server refused because what the page shows is out of date: it changed meanwhile (409) or is
 * gone (404). The page reads it again rather than let the same request be refused again.
 */
export function isOutdatedRefusal(error: unknown): boolean {
  return error instanceof ApiError && (error.status === 409 || error.status === 404);
}

/** The message to show for a failure: its own when it has one (an `ApiError` carries the server's), else `fallback`. */
export function messageOf(error: unknown, fallback: string): string {
  return error instanceof Error && error.message ? error.message : fallback;
}

/** The server's API on the generated paths, with the session (`authFetch`). */
export const apiClient = createClient<paths>({ baseUrl: '', fetch: authFetch });

interface ApiFetchResult<T> {
  data?: T;
  error?: unknown;
  response: Response;
}

/**
 * The error an answer is: the message the server put in it (`{ message }` from its error handling, or a
 * problem's `detail` or `title`), else a plain one for its status.
 */
function errorOf(error: unknown, response: Response): ApiError {
  if (response.status === 403) {
    return new ApiError('You lack the required privileges to perform this action', response.status);
  }

  if (typeof error === 'string' && error.length > 0) {
    return new ApiError(error, response.status);
  }

  if (typeof error === 'object' && error !== null) {
    const body = error as { message?: string; detail?: string; title?: string };
    const message = body.message || body.detail || body.title;
    if (message) {
      return new ApiError(message, response.status);
    }
  }

  return new ApiError(`Request failed: ${response.status} ${response.statusText}`, response.status);
}

export async function unwrapResponse<T>(promise: Promise<ApiFetchResult<T>>): Promise<T> {
  const { data, error, response } = await promise;
  if (error !== undefined || !response.ok) {
    throw errorOf(error, response);
  }

  if (data === undefined || data === null) {
    throw new ApiError('No data returned', response.status);
  }

  return data;
}

/** For an endpoint that answers 204 No Content: throws the server's refusal as an `ApiError`. */
export async function unwrapNoContentResponse(promise: Promise<ApiFetchResult<unknown>>): Promise<void> {
  const { error, response } = await promise;
  if (error !== undefined || !response.ok) {
    throw errorOf(error, response);
  }
}
