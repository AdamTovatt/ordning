import { useEffect, useState } from 'react';
import toast from 'react-hot-toast';
import { apiClient, isOutdatedRefusal, messageOf, unwrapResponse } from '../services/apiClient';
import { moveItems } from '../services/itemHistory';
import type { components } from '../types/api';
import { Button, Modal, ModalActions } from './ui';
import { LocationTree } from './LocationTree';

type Item = components['schemas']['Item'];
type LocationTreeNode = components['schemas']['LocationTreeNode'];

/**
 * Moves an item to a location picked from the tree, which becomes its usual one. `onItemChanged` is called once the
 * item has changed, by the move or by a write the move was refused over (409, 404), for the page to read it again.
 * It closes then; any other failure keeps it open with the location picked, to send again. While the move is sent it
 * does not close, as its Cancel does not.
 */
export function MoveItemModal({ item, isOpen, onClose, onItemChanged }: {
  item: Item;
  isOpen: boolean;
  onClose: () => void;
  onItemChanged: () => void;
}) {
  const [locationTree, setLocationTree] = useState<LocationTreeNode[]>([]);
  const [isLoadingLocationTree, setIsLoadingLocationTree] = useState<boolean>(false);
  const [selectedLocationId, setSelectedLocationId] = useState<string | null>(null);
  const [isMoving, setIsMoving] = useState<boolean>(false);

  useEffect(() => {
    if (!isOpen) {
      return;
    }

    let isCurrent = true;
    const fetchLocationTree = async () => {
      setIsLoadingLocationTree(true);
      try {
        const tree = await unwrapResponse<LocationTreeNode[]>(apiClient.GET('/api/Location/tree'));
        if (isCurrent) {
          setLocationTree(tree);
        }
      } catch (error) {
        console.error('Failed to fetch location tree:', error);
        toast.error('Failed to load locations');
        if (isCurrent) {
          setLocationTree([]);
        }
      } finally {
        if (isCurrent) {
          setIsLoadingLocationTree(false);
        }
      }
    };

    void fetchLocationTree();
    return () => {
      isCurrent = false;
    };
  }, [isOpen]);

  const finish = () => {
    setSelectedLocationId(null);
    onClose();
    onItemChanged();
  };

  const close = () => {
    if (isMoving) {
      return;
    }

    setSelectedLocationId(null);
    onClose();
  };

  const move = async () => {
    if (!selectedLocationId) return;

    setIsMoving(true);
    try {
      await moveItems([item.id], selectedLocationId);
      toast.success('Item moved successfully');
      finish();
    } catch (error) {
      console.error('Failed to move item:', error);
      toast.error(messageOf(error, 'Failed to move item'));
      if (isOutdatedRefusal(error)) {
        finish();
      }
    } finally {
      setIsMoving(false);
    }
  };

  return (
    <Modal isOpen={isOpen} onClose={close} title="Move Item" className="max-w-2xl">
      <div className="space-y-4">
        <div className="text-[var(--color-fg)] opacity-70 text-sm">
          Select a new location for "{item.name}":
        </div>
        {isLoadingLocationTree ? (
          <div className="text-center py-8 text-[var(--color-fg)] opacity-70">
            Loading locations...
          </div>
        ) : (
          <div className="max-h-[60vh] overflow-y-auto border border-[var(--color-border)] rounded-lg p-2 bg-[var(--elevation-level-1-dark)]">
            <LocationTree
              nodes={locationTree}
              selectedLocationId={selectedLocationId}
              onSelectLocation={(location) => setSelectedLocationId(location.id)}
            />
          </div>
        )}
        <ModalActions>
          <Button type="button" variant="secondary" onClick={close} disabled={isMoving}>
            Cancel
          </Button>
          <Button
            type="button"
            variant="primary"
            onClick={move}
            loading={isMoving}
            disabled={isMoving || !selectedLocationId}
          >
            Move Item
          </Button>
        </ModalActions>
      </div>
    </Modal>
  );
}
