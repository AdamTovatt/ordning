-- The ByteShelf file id of the item's photo, set only once the photo is stored.
ALTER TABLE items ADD COLUMN IF NOT EXISTS photo_file_id UUID NULL;
