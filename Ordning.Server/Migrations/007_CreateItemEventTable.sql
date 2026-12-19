-- An item's history: every take-out, note, put-back and move, in the order seq gives. Rows are only ever
-- appended, by Items/Repositories/ItemEventRepository alone; deleting an item deletes its history with it.
CREATE TABLE item_event (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    item_id UUID NOT NULL,
    -- The event's place in its item's history. A write appends at the last seq + 1, so of two writes that
    -- race, the second hits the unique index and is refused.
    seq INT NOT NULL,
    -- One of Items/Models/ItemEventKindNames, the names the API uses too.
    kind VARCHAR(20) NOT NULL,
    -- ItemNote.MaxLength, which refuses a longer note before it gets here.
    note VARCHAR(1000),
    -- The locations as they were named at the time. No foreign key: a deleted location's id can be used
    -- again, and the history shows what happened then, not what the id names now.
    from_location_id VARCHAR(255),
    from_location_name VARCHAR(255),
    to_location_id VARCHAR(255),
    to_location_name VARCHAR(255),
    -- Who did it, and their display name at the time (UserFields.MaxDisplayNameLength).
    user_id UUID NOT NULL,
    user_name VARCHAR(100) NOT NULL,
    occurred_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT fk_item_event_item FOREIGN KEY (item_id) REFERENCES items(id) ON DELETE CASCADE,
    CONSTRAINT fk_item_event_user FOREIGN KEY (user_id) REFERENCES user_account(id) ON DELETE RESTRICT,
    CONSTRAINT uq_item_event_item_seq UNIQUE (item_id, seq),
    CONSTRAINT ck_item_event_kind CHECK (
        (kind = 'taken_out'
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
    )
);

-- For the check ON DELETE RESTRICT makes when an account is deleted.
CREATE INDEX idx_item_event_user_id ON item_event (user_id);

-- What the items read of their histories. Items/Repositories/ItemRepository reads these views, never the
-- table, so every rule that derives something from the history lives here.

-- Whether each item is taken out, and its current note. An item is out when its latest taken_out or
-- put_back event is taken_out; its current note is the newest taken_out or note event since then. That
-- take-out is itself one of those events, so while the item is out the newest of them is always since it,
-- and no bound on seq is needed. Only the items that are out have a row.
CREATE VIEW item_take_out AS
SELECT
    toggle.item_id,
    toggle.occurred_at AS taken_out_at,
    (
        SELECT latest_note.note
        FROM item_event latest_note
        WHERE latest_note.item_id = toggle.item_id
            AND latest_note.kind IN ('taken_out', 'note')
        ORDER BY latest_note.seq DESC
        LIMIT 1
    ) AS note
FROM (
    SELECT DISTINCT ON (item_id) item_id, seq, kind, occurred_at
    FROM item_event
    WHERE kind IN ('taken_out', 'put_back')
    ORDER BY item_id, seq DESC
) toggle
WHERE toggle.kind = 'taken_out';

-- Each item's last seq, which a write to its history appends the next event after, and which the client sends
-- back to say which history it acted on. Only the items with a history have a row.
CREATE VIEW item_last_seq AS
SELECT item_id, MAX(seq) AS last_seq
FROM item_event
GROUP BY item_id;

-- The text of every note in each item's history, which search matches. Only the items with a note have a row.
CREATE VIEW item_history_notes AS
SELECT item_id, string_agg(note, ' ' ORDER BY seq) AS notes
FROM item_event
WHERE note IS NOT NULL
GROUP BY item_id;
