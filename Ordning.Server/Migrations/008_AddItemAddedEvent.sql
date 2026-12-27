-- A new kind of item_event, added: who added an item, when, and the location it was added to as it was named
-- then. ItemService writes it as the first event of every item it creates, at seq 1 in the transaction that
-- inserts the item. Items created before this migration have no added event, and none is backfilled.
--
-- The check below is 007's, with the added branch first.
ALTER TABLE item_event DROP CONSTRAINT ck_item_event_kind;

ALTER TABLE item_event ADD CONSTRAINT ck_item_event_kind CHECK (
    (kind = 'added' AND seq = 1 AND note IS NULL
        AND from_location_id IS NULL AND from_location_name IS NULL
        AND to_location_id IS NOT NULL AND to_location_name IS NOT NULL)
    OR (kind = 'taken_out'
        AND from_location_id IS NULL AND from_location_name IS NULL
        AND to_location_id IS NULL AND to_location_name IS NULL)
    OR (kind = 'note' AND note IS NOT NULL
        AND from_location_id IS NULL AND from_location_name IS NULL
        AND to_location_id IS NULL AND to_location_name IS NULL)
    OR (kind = 'put_back' AND note IS NULL
        AND from_location_id IS NULL AND from_location_name IS NULL
        AND to_location_id IS NULL AND to_location_name IS NULL)
    OR (kind = 'moved' AND note IS NULL
        AND from_location_id IS NOT NULL AND from_location_name IS NOT NULL
        AND to_location_id IS NOT NULL AND to_location_name IS NOT NULL)
);
