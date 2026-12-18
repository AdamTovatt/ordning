import { vi } from 'vitest';
import type { AuthResponse } from '../services/session';

/** A time `ms` from now, written as the server writes one. */
export function fromNow(ms: number): string {
  return new Date(Date.now() + ms).toISOString();
}

/** A session the server issued, and the one a refresh of it gives: each token in force for an hour or so. */
export const firstSession: AuthResponse = { token: 'first-token', expiresAt: fromNow(3_600_000), refreshToken: 'first-refresh' };
export const refreshedSession: AuthResponse = { token: 'second-token', expiresAt: fromNow(7_200_000), refreshToken: 'second-refresh' };

/** One request the fake server was sent. */
export interface Seen {
  /** The path and the query string, so anything put in the URL shows. */
  url: string;
  method: string;
  authorization: string | null;
  body: string;
}

/** An answer: a response, a way to make one when it is asked for, or the server out of reach. */
export type Answer = Response | (() => Response | Promise<Response>) | 'unreachable';

const strays: string[] = [];

/**
 * Stands in for the server, as the page's `fetch`: answers each path from its queue in turn, the last one
 * again once the rest are spent, and records every request it is sent. A request to a path it has no
 * answer for fails, and is held against the test by `assertNoStrayRequests`, even where the page swallows
 * the failure.
 */
export function fakeServer(answers: Record<string, Answer[]>): Seen[] {
  const seen: Seen[] = [];
  vi.stubGlobal('fetch', async (input: RequestInfo | URL, init?: RequestInit): Promise<Response> => {
    const request = new Request(input, init);
    const url = new URL(request.url, window.location.origin);
    seen.push({ url: url.pathname + url.search, method: request.method, authorization: request.headers.get('Authorization'), body: await request.text() });

    const queue = answers[url.pathname] ?? [];
    if (queue.length === 0) {
      strays.push(`${request.method} ${url.pathname}`);
      throw new Error(`The fake server has no answer for ${request.method} ${url.pathname}.`);
    }

    const answer = queue.length > 1 ? queue.shift()! : queue[0];
    if (answer === 'unreachable') {
      throw new TypeError('Failed to fetch');
    }

    return typeof answer === 'function' ? answer() : answer.clone();
  });
  return seen;
}

/** Fails when the fake server was sent a request it had no answer for; call it after each test. */
export function assertNoStrayRequests(): void {
  const sent = strays.splice(0);
  if (sent.length > 0) {
    throw new Error(`The page sent requests the test did not expect: ${sent.join(', ')}.`);
  }
}

/** Web Locks as a browser grants them: one holder of a name at a time, in the order asked. happy-dom has none. */
export function installWebLocks(): void {
  const queues = new Map<string, Promise<unknown>>();
  const locks = {
    request(name: string, callback: () => Promise<unknown>): Promise<unknown> {
      const granted = (queues.get(name) ?? Promise.resolve()).then(() => callback());
      queues.set(name, granted.catch(() => undefined));
      return granted;
    },
  };
  Object.defineProperty(navigator, 'locks', { value: locks, configurable: true });
}

export function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
}

/** A refusal; a 401 is one of the session, with the bearer challenge the server sends with those. */
export function refused(status = 401): Response {
  const headers: HeadersInit = status === 401 ? { 'WWW-Authenticate': 'Bearer error="invalid_token"' } : {};
  return new Response(null, { status, headers });
}
