import { apiClient, unwrapResponse } from './apiClient';
import type { components } from '../types/api';

type Item = components['schemas']['Item'];
type ItemEvent = components['schemas']['ItemEvent'];

/**
 * An item's history, newest first.
 */
export async function getItemHistory(id: string): Promise<ItemEvent[]> {
  return await unwrapResponse<ItemEvent[]>(apiClient.GET('/api/Item/{id}/history', {
    params: { path: { id } },
  }));
}

// A take-out, note or put-back sends the item's lastSeq as this client last saw it, so the server refuses it (409)
// when someone else has written to the item's history since, instead of acting on a history this client never showed.

/**
 * Takes an item out, saying why when `note` is given, and answers the item as it now is.
 */
export async function takeOutItem(item: Item, note: string | null): Promise<Item> {
  return await unwrapResponse<Item>(apiClient.POST('/api/Item/{id}/take-out', {
    params: { path: { id: item.id } },
    body: { note, expectedSeq: item.lastSeq },
  }));
}

/**
 * Gives a taken-out item a new note, which becomes its current one, and answers the item as it now is.
 */
export async function addItemNote(item: Item, note: string): Promise<Item> {
  return await unwrapResponse<Item>(apiClient.POST('/api/Item/{id}/notes', {
    params: { path: { id: item.id } },
    body: { note, expectedSeq: item.lastSeq },
  }));
}

/**
 * Moves items to a location, which becomes their usual one, and answers how many moved. It sends no lastSeq, as "move
 * these here" means the same whatever happened to the items since.
 */
export async function moveItems(itemIds: string[], newLocationId: string): Promise<number> {
  return await unwrapResponse<number>(apiClient.POST('/api/Item/move', {
    body: { itemIds, newLocationId },
  }));
}

/**
 * Puts a taken-out item back in its usual location and answers the item as it now is.
 */
export async function putBackItem(item: Item): Promise<Item> {
  return await unwrapResponse<Item>(apiClient.POST('/api/Item/{id}/put-back', {
    params: { path: { id: item.id } },
    body: { expectedSeq: item.lastSeq },
  }));
}
