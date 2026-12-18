-- The ByteShelf file id of the item's photo, set only once the photo is stored.
ALTER TABLE items ADD COLUMN IF NOT EXISTS photo_file_id UUID NULL;

-- The database's own id, made once, here. The items' photos are stored on the shelf under it, so databases sharing a
-- shelf never see each other's photos. What a restored backup or a copy of the database does with it is in
-- Items/Photos/Photos.md.
CREATE TABLE IF NOT EXISTS database_identity (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid()
);

-- The table holds one row: the index on a constant admits no second.
CREATE UNIQUE INDEX IF NOT EXISTS idx_database_identity_one_row ON database_identity ((TRUE));

INSERT INTO database_identity DEFAULT VALUES ON CONFLICT DO NOTHING;
