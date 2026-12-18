import { apiClient, ApiError, unwrapResponse } from './apiClient';
import type { components } from '../types/api';

type Item = components['schemas']['Item'];

/**
 * Sets an item's photo, replacing any photo it had, and answers the item as it now is.
 */
export async function setItemPhoto(itemId: string, photo: File): Promise<Item> {
  try {
    return await unwrapResponse<Item>(apiClient.PUT('/api/Item/{id}/photo', {
      params: {
        path: {
          id: itemId,
        },
      },
      // The generated type describes the file as a string, so the photo goes into the form here, not through the body.
      body: {},
      bodySerializer: () => {
        const form = new FormData();
        form.append('photo', photo);
        return form;
      },
    }));
  } catch (error) {
    // nginx in front of the server answers an upload over its own limit with a page of HTML, so only the status says it.
    if (error instanceof ApiError && error.status === 413) {
      throw new ApiError('The photo is too large to upload.', error.status);
    }

    throw error;
  }
}

/**
 * Removes an item's photo and answers the item as it now is.
 */
export async function removeItemPhoto(itemId: string): Promise<Item> {
  return await unwrapResponse<Item>(apiClient.DELETE('/api/Item/{id}/photo', {
    params: {
      path: {
        id: itemId,
      },
    },
  }));
}
