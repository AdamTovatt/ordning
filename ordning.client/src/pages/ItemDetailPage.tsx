import { useState, useEffect } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { IconArrowLeft, IconTrash, IconMapPin, IconInfoCircle, IconChevronRight, IconArrowsMove, IconEdit, IconPackageExport, IconPhotoPlus } from '@tabler/icons-react';
import { apiClient, unwrapResponse } from '../services/apiClient';
import { useItemTakeOut } from '../hooks/useItemTakeOut';
import { useItemPhoto } from '../hooks/useItemPhoto';
import type { components } from '../types/api';
import { Button, ConfirmationModal, ModalActions, PhotoPicker } from '../components/ui';
import { Header } from '../components/Header';
import { IdTag } from '../components/IdTag';
import { ItemPhotoSection } from '../components/ItemPhotoSection';
import { LocationTree } from '../components/LocationTree';
import { ItemHistorySection } from '../components/ItemHistorySection';
import { TakenOutBanner } from '../components/TakenOutBanner';
import { TakeOutItemModal } from '../components/TakeOutItemModal';
import { Modal } from '../components/ui/Modal';
import toast from 'react-hot-toast';

type Item = components['schemas']['Item'];
type Location = components['schemas']['Location'];
type LocationTreeNode = components['schemas']['LocationTreeNode'];

export function ItemDetailPage() {
  const navigate = useNavigate();
  const { id } = useParams<{ id: string }>();
  const [item, setItem] = useState<Item | null>(null);
  const [location, setLocation] = useState<Location | null>(null);
  const [locationPath, setLocationPath] = useState<Location[]>([]);
  const [isLoading, setIsLoading] = useState<boolean>(true);
  const [isLoadingLocation, setIsLoadingLocation] = useState<boolean>(false);
  const [isLoadingPath, setIsLoadingPath] = useState<boolean>(false);
  const [isDeleting, setIsDeleting] = useState<boolean>(false);
  const [isMoveModalOpen, setIsMoveModalOpen] = useState<boolean>(false);
  const [selectedMoveLocationId, setSelectedMoveLocationId] = useState<string | null>(null);
  const [isMoving, setIsMoving] = useState<boolean>(false);
  const [locationTree, setLocationTree] = useState<LocationTreeNode[]>([]);
  const [isLoadingLocationTree, setIsLoadingLocationTree] = useState<boolean>(false);
  const [isDeleteConfirmOpen, setIsDeleteConfirmOpen] = useState<boolean>(false);
  const [isTakeOutModalOpen, setIsTakeOutModalOpen] = useState<boolean>(false);

  // Also reads the item again after a change, with the page left in place; only the first read shows the
  // loading screen (isLoading starts true).
  const fetchItem = async () => {
    if (!id) return;

    try {
      const responsePromise = apiClient.GET('/api/Item/{id}', {
        params: {
          path: {
            id: id,
          },
        },
      });

      const data = await unwrapResponse<Item>(responsePromise);
      setItem(data);
    } catch (error) {
      console.error('Failed to fetch item:', error);
      toast.error('Failed to load item');
      navigate('/dashboard');
    } finally {
      setIsLoading(false);
    }
  };

  const photoActions = useItemPhoto(id, setItem);
  const takeOutActions = useItemTakeOut(setItem, fetchItem);

  useEffect(() => {
    if (id) {
      fetchItem();
    }
  }, [id]);

  useEffect(() => {
    if (item?.locationId) {
      fetchLocation(item.locationId);
    } else {
      setLocation(null);
      setLocationPath([]);
    }
  }, [item?.locationId]);

  useEffect(() => {
    if (location) {
      fetchLocationPath(location);
    } else {
      setLocationPath([]);
    }
  }, [location]);

  useEffect(() => {
    if (isMoveModalOpen) {
      fetchLocationTree();
    }
  }, [isMoveModalOpen]);

  const fetchLocation = async (locationId: string) => {
    setIsLoadingLocation(true);
    try {
      const responsePromise = apiClient.GET('/api/Location/{id}', {
        params: {
          path: {
            id: locationId,
          },
        },
      });

      const data = await unwrapResponse<Location>(responsePromise);
      setLocation(data);
    } catch (error) {
      console.error('Failed to fetch location:', error);
      // Don't show error toast for location, just leave it as null
      setLocation(null);
    } finally {
      setIsLoadingLocation(false);
    }
  };

  const fetchLocationPath = async (currentLocation: Location) => {
    setIsLoadingPath(true);
    try {
      const responsePromise = apiClient.GET('/api/Location/{id}/path', {
        params: {
          path: {
            id: currentLocation.id,
          },
        },
      });

      const path = await unwrapResponse<Location[]>(responsePromise);
      setLocationPath(path);
    } catch (error) {
      console.error('Failed to fetch location path:', error);
      setLocationPath([currentLocation]); // At least show the current location
    } finally {
      setIsLoadingPath(false);
    }
  };

  const fetchLocationTree = async () => {
    setIsLoadingLocationTree(true);
    try {
      const responsePromise = apiClient.GET('/api/Location/tree');
      const data = await unwrapResponse<LocationTreeNode[]>(responsePromise);
      setLocationTree(data || []);
    } catch (error) {
      console.error('Failed to fetch location tree:', error);
      toast.error('Failed to load locations');
      setLocationTree([]);
    } finally {
      setIsLoadingLocationTree(false);
    }
  };

  const handleDeleteClick = () => {
    setIsDeleteConfirmOpen(true);
  };

  const handleDelete = async () => {
    if (!id || !item) return;

    setIsDeleteConfirmOpen(false);
    setIsDeleting(true);
    try {
      const response = await apiClient.DELETE('/api/Item/{id}', {
        params: {
          path: {
            id: id,
          },
        },
      });

      const responseData = response as { error?: unknown; response: Response };
      
      // Check for 403 Forbidden status first
      if (responseData.response.status === 403) {
        throw new Error('You lack the required privileges to perform this action');
      }
      
      if (responseData.error) {
        const errorMessage = typeof responseData.error === 'string' 
          ? responseData.error 
          : (responseData.error as { message?: string; detail?: string; title?: string })?.message 
            || (responseData.error as { message?: string; detail?: string; title?: string })?.detail 
            || (responseData.error as { message?: string; detail?: string; title?: string })?.title 
            || 'Failed to delete item';
        throw new Error(errorMessage);
      }

      // DELETE returns 204 No Content, so we just check for success
      if (responseData.response.status === 204 || responseData.response.ok) {
        toast.success('Item deleted successfully');
        navigate('/dashboard');
      } else {
        throw new Error('Failed to delete item');
      }
    } catch (error) {
      console.error('Failed to delete item:', error);
      if (error instanceof Error) {
        toast.error(error.message || 'Failed to delete item');
      } else {
        toast.error('Failed to delete item');
      }
    } finally {
      setIsDeleting(false);
    }
  };

  const handleMove = async () => {
    if (!id || !item || !selectedMoveLocationId) return;

    setIsMoving(true);
    try {
      const responsePromise = apiClient.POST('/api/Item/move', {
        body: {
          itemIds: [id],
          newLocationId: selectedMoveLocationId,
        },
      });

      await unwrapResponse<number>(responsePromise);
      toast.success('Item moved successfully');
      setIsMoveModalOpen(false);
      setSelectedMoveLocationId(null);
      // Refresh the item to show the new location
      await fetchItem();
    } catch (error) {
      console.error('Failed to move item:', error);
      if (error instanceof Error) {
        toast.error(error.message || 'Failed to move item');
      } else {
        toast.error('Failed to move item');
      }
    } finally {
      setIsMoving(false);
    }
  };

  if (isLoading) {
    return (
      <div className="min-h-screen bg-[var(--elevation-level-1-dark)]">
        <Header />
        <div className="p-4">
          <div className="max-w-2xl mx-auto">
            <div className="text-[var(--color-fg)] opacity-70 text-center py-8">
              Loading item...
            </div>
          </div>
        </div>
      </div>
    );
  }

  if (!item) {
    return (
      <div className="min-h-screen bg-[var(--elevation-level-1-dark)]">
        <Header />
        <div className="p-4">
          <div className="max-w-2xl mx-auto">
            <div className="text-[var(--color-fg)] opacity-70 text-center py-8">
              Item not found
            </div>
          </div>
        </div>
      </div>
    );
  }

  return (
    <div className="min-h-screen bg-[var(--elevation-level-1-dark)]">
      <Header />
      <div className="p-4">
        <div className="max-w-2xl mx-auto">
          <div className="mb-6">
            <Button
              variant="ghost"
              onClick={() => navigate('/dashboard')}
              icon={<IconArrowLeft size={20} />}
              size="sm"
            >
              Back
            </Button>
          </div>

          <h1 className="text-2xl font-semibold text-[var(--color-fg)] mb-2">
            {item.name}
          </h1>

          {item.description && (
            <p className="text-[var(--color-fg)] opacity-70 mb-6">
              {item.description}
            </p>
          )}

          <div className="space-y-6">
            {item.takeOut && (
              <TakenOutBanner item={item} takeOut={item.takeOut} takeOutActions={takeOutActions} />
            )}

            <ItemPhotoSection item={item} photoActions={photoActions} />

            <div>
              <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-2">
                Usually at:
              </div>
              <div
                className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4 relative cursor-pointer hover:border-[var(--brand-color-light)] transition-colors"
                onClick={() => navigate(`/locations/${item.locationId}`)}
              >
                <IconMapPin
                  className="absolute top-4 right-4 text-[var(--color-fg)] opacity-40"
                  size={20}
                />
                {isLoadingLocation ? (
                  <div className="text-[var(--color-fg)] opacity-60 text-sm">
                    Loading location...
                  </div>
                ) : location ? (
                  <div className="space-y-1 pr-6">
                    <div className="text-[var(--color-fg)] font-medium flex items-center gap-2 flex-wrap">
                      <IdTag id={location.id} />
                      <span>{location.name}</span>
                    </div>
                    {location.description && (
                      <div className="text-[var(--color-fg)] opacity-70 text-sm">
                        {location.description}
                      </div>
                    )}
                    <div className="text-[var(--color-fg)] opacity-50 text-xs font-mono mt-1">
                      ID: {location.id}
                    </div>
                    {locationPath.length > 1 && (
                      <div className="pt-2 mt-2 border-t border-[var(--color-border)]">
                        {isLoadingPath ? (
                          <div className="text-[var(--color-fg)] opacity-60 text-xs">
                            Loading path...
                          </div>
                        ) : (
                          <div className="text-[var(--color-fg)] opacity-60 text-xs flex items-center gap-1 flex-wrap">
                            {locationPath.map((pathLocation, index) => (
                              <span key={pathLocation.id} className="flex items-center gap-1">
                                {index > 0 && (
                                  <IconChevronRight size={12} className="opacity-40" />
                                )}
                                <span>{pathLocation.name}</span>
                              </span>
                            ))}
                          </div>
                        )}
                      </div>
                    )}
                  </div>
                ) : (
                  <div className="text-[var(--color-fg)] opacity-60 text-sm pr-6">
                    {item.locationId}
                  </div>
                )}
              </div>
            </div>

            <div>
              <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-2">
                Item information:
              </div>
              <div className="bg-[var(--elevation-level-2-dark)] border border-[var(--color-border)] rounded-md p-4 relative">
                <IconInfoCircle 
                  className="absolute top-4 right-4 text-[var(--color-fg)] opacity-40" 
                  size={20} 
                />
                <div className="pr-6 space-y-4">
                  <div>
                    <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-1">
                      Created At
                    </div>
                    <div className="text-[var(--color-fg)] opacity-60 text-sm">
                      {new Date(item.createdAt).toLocaleString()}
                    </div>
                  </div>

                  {Object.keys(item.properties).length > 0 && (
                    <div>
                      <div className="text-sm font-medium text-[var(--color-fg)] opacity-70 mb-2">
                        Properties
                      </div>
                      <div className="space-y-2">
                        {Object.entries(item.properties).map(([key, value]) => (
                          <div key={key} className="flex gap-2">
                            <div className="text-[var(--color-fg)] font-medium min-w-[100px]">
                              {key}:
                            </div>
                            <div className="text-[var(--color-fg)] opacity-80">
                              {value}
                            </div>
                          </div>
                        ))}
                      </div>
                    </div>
                  )}
                </div>
              </div>
            </div>

            <div className="flex flex-col md:flex-row gap-3 pt-4">
              <Button
                type="button"
                variant="outlinePrimary"
                onClick={() => navigate(`/items/${id}/edit`)}
                disabled={isDeleting}
                icon={<IconEdit size={20} />}
                className="w-full md:w-auto"
              >
                Edit
              </Button>
              <Button
                type="button"
                variant="outlinePrimary"
                onClick={() => setIsMoveModalOpen(true)}
                disabled={isDeleting}
                icon={<IconArrowsMove size={20} />}
                className="w-full md:w-auto"
              >
                Move
              </Button>
              {!item.takeOut && (
                <Button
                  type="button"
                  variant="outlinePrimary"
                  onClick={() => setIsTakeOutModalOpen(true)}
                  disabled={isDeleting}
                  icon={<IconPackageExport size={20} />}
                  className="w-full md:w-auto"
                >
                  Take out
                </Button>
              )}
              {!item.photo && (
                <PhotoPicker
                  variant="outlinePrimary"
                  onPick={photoActions.save}
                  loading={photoActions.isSaving}
                  disabled={isDeleting}
                  icon={<IconPhotoPlus size={20} />}
                  className="w-full md:w-auto"
                >
                  Add Photo
                </PhotoPicker>
              )}
              <Button
                type="button"
                variant="outlineDanger"
                onClick={handleDeleteClick}
                disabled={isDeleting}
                icon={<IconTrash size={20} />}
                className="w-full md:w-auto"
              >
                Delete
              </Button>
            </div>

            <ItemHistorySection item={item} />
          </div>
        </div>
      </div>

      <Modal
        isOpen={isMoveModalOpen}
        onClose={() => {
          setIsMoveModalOpen(false);
          setSelectedMoveLocationId(null);
        }}
        title="Move Item"
        className="max-w-2xl"
      >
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
                selectedLocationId={selectedMoveLocationId}
                onSelectLocation={(location) => {
                  setSelectedMoveLocationId(location.id);
                }}
              />
            </div>
          )}
          <ModalActions>
            <Button
              type="button"
              variant="secondary"
              onClick={() => {
                setIsMoveModalOpen(false);
                setSelectedMoveLocationId(null);
              }}
              disabled={isMoving}
            >
              Cancel
            </Button>
            <Button
              type="button"
              variant="primary"
              onClick={handleMove}
              loading={isMoving}
              disabled={isMoving || !selectedMoveLocationId}
            >
              Move Item
            </Button>
          </ModalActions>
        </div>
      </Modal>

      {/* While the item is in, as the note being written applies only to taking it out from there. */}
      {!item.takeOut && (
        <TakeOutItemModal
          item={item}
          isOpen={isTakeOutModalOpen}
          onClose={() => setIsTakeOutModalOpen(false)}
          takeOutActions={takeOutActions}
        />
      )}

      <ConfirmationModal
        isOpen={isDeleteConfirmOpen}
        onClose={() => setIsDeleteConfirmOpen(false)}
        onConfirm={handleDelete}
        title="Delete Item"
        message={`Are you sure you want to delete "${item.name}"? This action cannot be undone.`}
        confirmText="Delete"
        cancelText="Cancel"
        variant="danger"
        isLoading={isDeleting}
      />
    </div>
  );
}
