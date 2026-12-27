# Items

What is stored and where: items, each in its usual location, and each item's history: who added it, and its
take-outs, notes, put-backs and moves. Locations, the places items live in, are their own domain (`Locations/`).

## Items (`items`)

An item has a name, an optional description, optional properties (string keys and values), at most one
photo ([Photos.md](Photos/Photos.md)) and the id of its **usual location**. Items go only in a location
with no child locations. The location's id never changes, and a location with items in it cannot be deleted.

`ItemRepository` reads every item through one column list, which takes in the item's take-out state and
last `seq`, so every read (an item, a list, search, an insert's `RETURNING`) answers the same shape.

## History (`item_event`)

Each item's history is a list of events, ordered by `seq`, never by time:

| Kind | What happened | What it carries |
|---|---|---|
| `added` | Added to Ordning: always the first event, at `seq` 1 | The location it was added to: its id and name, as they were then |
| `taken_out` | Taken out of its usual location, to somewhere outside Ordning | An optional note: why |
| `note` | A new note while it is out, which becomes the current one | The note |
| `put_back` | Put back in its usual location | Nothing more |
| `moved` | Moved to another location, which becomes its usual one | Both locations' ids and names, as they were then |

Every event also records who did it (the account, and its display name then) and when, by the database's
clock. A check per kind pins which columns are set.

- **One type per kind.** `ItemEvent` holds what every event records (its id, `seq`, who and when) and is the
  base of `ItemAddedEvent`, `ItemTakenOutEvent`, `ItemNoteEvent`, `ItemPutBackEvent` and `ItemMovedEvent`, each
  adding only what its kind carries. The JSON names the kind as `kind`, by the same name `item_event.kind`
  stores (`ItemEventKindNames`), and the API document makes `ItemEvent` a `oneOf` of the five keyed on it, so
  the client's generated `ItemEvent` is a union it narrows by kind.
- **Append only.** `ItemEventRepository` alone writes the table, one method per kind, and nothing updates or
  deletes an event. Deleting an item deletes its history with it, the one exception.
- **Who added an item.** Creating an item appends its `added` event in the transaction that inserts it, so a
  new item answers `lastSeq` 1, and if either write fails neither is kept. The check pins `added` to `seq` 1,
  so an item has at most one. Items created before the `added` kind existed have none, and nothing backfills
  them: their history starts with whatever happened to them next, and `created_at` still says when they were
  made.
- **State comes from the history.** An item is out while its latest `taken_out` or `put_back` is a
  `taken_out`, and its current note is the newest `taken_out` or `note` since. No state is copied onto
  `items`. The rules that derive from the history live in views, which the item reads go through:
  `item_take_out` (the take-out state), `item_last_seq` (what a write appends after, and every item carries
  as `lastSeq`) and `item_history_notes` (what search matches). `ItemRepository` never reads the table itself.
- **A taken-out item keeps its location.** It stays listed there, and moving it changes its usual location
  while it stays out. Putting it back always means back to its usual location.
- **Recorded locations are not linked.** A location's id can be used again once its location is deleted, so a
  `moved` or `added` event keeps the names, and shows what happened then, not what the id names now.
- **Accounts with history stay.** `item_event.user_id` holds its account (`ON DELETE RESTRICT`).

## Writes

`ItemService` (reads, create, edit, delete, search, photos) and `ItemHistoryService` (take-outs, notes,
put-backs, moves, the history) run each write command in one transaction of its own, except setting a photo,
which stores the photo on ByteShelf first ([Photos.md](Photos/Photos.md#writing)). Both build the items they
answer with through `ItemMapper`, check where items may go through `ItemPlacement`, and append to histories
through an `ItemHistoryWriter`, one per write from `ItemHistoryWriterFactory`. Making it reads the account that
does the write, so an account that no longer exists is refused (401) before anything is written; each append
takes the item and the locations as the write read them, and works out the seq and the recorded names itself.
`ItemPlacement` holds the location items go into until the write commits (`FOR SHARE`), so it can be neither
renamed nor deleted under the write: deleted, its id could be used again for a location other than the one the
`added` or `moved` event names.

A write to an existing item's history reads the item, its take-out state and its last `seq` in one statement
(`ItemRepository.GetForWriteAsync`), then appends at the next `seq`. Creating an item is not one: it appends the
`added` event at `seq` 1 to the item it has just inserted.

- **A caller that saw an older history is refused.** A take-out, note or put-back sends the item's `lastSeq`
  as it last saw it (`expectedSeq`), and is refused as a conflict (409) unless it is still the item's last
  `seq`. The state alone could not refuse it: a page left open on "taken out" could put the item back after
  someone else had taken it out again. It is checked before the state, so such a caller is told the item
  changed, not refused over a state its page never showed. A move sends none: "move these here" means the
  same whatever happened to the items since.
- **Of two writes that race, the second loses.** It hits the unique index on `(item_id, seq)`, so a history
  never holds two take-outs in a row. The read takes no lock, so the item can also be deleted before the
  append; the event's foreign key to the item then stops it the same way. A take-out, note or put-back that
  loses is refused as the same conflict. A move that loses tries once more in a fresh transaction, reading
  its items again, since what it asks for does not depend on what it read; losing a second time is refused
  as the conflict, and an item deleted meanwhile is then not found. A move appends to its items in id order,
  so two moves of the same items wait on each other instead of deadlocking.

Notes follow `ItemNote`: trimmed, and no longer than its `MaxLength`, the width of `item_event.note`. A
take-out's note may be left out; a new note's may not.

## Endpoints

| Method and route | Who | What it does |
|---|---|---|
| `GET /api/Item`, `GET /api/Item/location/{locationId}` | signed in | Every item; the items whose usual location it is, taken-out ones included. |
| `GET /api/Item/{id}` | signed in | One item, with `takeOut: { takenOutAt, note }` while it is out and `null` otherwise, and its `lastSeq`; 404 for no such item. |
| `GET /api/Item/search?q=&offset=&limit=` | signed in | Items whose name, description, properties or any note in their history match, best first; every item when `q` is empty. 400 for a page out of range. |
| `GET /api/Item/{id}/history` | signed in | The item's events, newest first. Each has its `kind`, `id`, `seq`, `userName` and `occurredAt`, and what its kind carries besides: `to` for `added`, `from` and `to` for `moved`, each `{ id, name }`; `note` for `note`, and for `taken_out`, where it may be `null`; 404 for no such item. |
| `POST /api/Item` | write, admin | Creates an item (201) and records its `added` event, so it answers `lastSeq` 1. 400 for a location that does not exist or has child locations. |
| `PUT /api/Item/{id}` | write, admin | Changes an item's name, description and properties; 404 for no such item. |
| `DELETE /api/Item/{id}` | write, admin | Deletes an item and its history (204); 404 for no such item. |
| `PUT`, `DELETE /api/Item/{id}/photo`; `GET /api/Item/{id}/photo/{size}` | write, admin; a signed URL | Sets or removes an item's photo, and serves it ([Photos.md](Photos/Photos.md)). |
| `POST /api/Item/move` | write, admin | Moves items to a location and records a `moved` event for each; answers how many moved. An item already there is left as it is. 400 for no items or a location that does not take items, 404 for an item that does not exist, 409 for a race lost twice. |
| `POST /api/Item/{id}/take-out` | write, admin | `{ note?, expectedSeq }`: takes an item out, with an optional note; answers the item. 409 when it is out already. |
| `POST /api/Item/{id}/notes` | write, admin | `{ note, expectedSeq }`: gives a taken-out item a new note; answers the item. 400 for a missing or blank note, 409 when it is not out. |
| `POST /api/Item/{id}/put-back` | write, admin | `{ expectedSeq }`: puts a taken-out item back; answers the item. 409 when it is not out. |

The take-out, note and put-back also answer 400 without `expectedSeq`, 404 for an item that does not exist
when the write reads it, 409 when the item's history has gone on since `expectedSeq` or another write to the
item got there first (deleting it included, between the read and the append), and 400 for a note longer than
`ItemNote` allows.

What is refused is refused with the refusals in `Items/Exceptions`, each a `RefusalException`
(`Refusals/`) whose `Kind` sets the status (`ExceptionHandlingMiddleware`). The services throw them, except
what only the database catches. A lost race (the unique index on `(item_id, seq)`, or the foreign key to the
item) `ItemEventRepository`'s appends throw; a location deleted from under the placement check (the foreign
key to the location) `ItemRepository`'s create and move throw.

## The client

- **The item's page** (`pages/ItemDetailPage`) shows a taken-out item's banner (`components/TakenOutBanner`:
  since when, the current note, New note and Put back) and its history (`components/ItemHistorySection`).
  Taking an item out (`components/TakeOutItemModal`) asks why, and asks once more before taking it out
  without a note.
- **The requests** for the history, reading it and each write to it, are in `services/itemHistory.ts`; a
  take-out, note or put-back sends the item's `lastSeq` as `expectedSeq`, and a move sends none.
- **Take-outs, notes and put-backs** go through `hooks/useItemTakeOut`; the banner and the modals only show
  them, as the photo's section does with `hooks/useItemPhoto`. Every write answers the item, which the hook
  hands the page in place of its own. A write refused because the item changed or is gone (409, 404) has the
  page read the item again instead (`isOutdatedRefusal`), since sending it again would be refused again; its
  modal closes but keeps what was written (`hooks/useNoteDraft`), for as long as it still applies: the
  take-out's while the item is in, a new note's while it is out. While a note saves its modal does not close.
- **A move** (`components/MoveItemModal`) answers how many moved, not the item, so the page reads the item again
  after it, and after a move refused because the item changed or is gone.
- **The history** reads itself again whenever the item's `lastSeq` changes, so a photo's write, which leaves
  the history as it is, reads nothing. It lists the events newest first, so an item's "Added" row, with the
  location it was added to, is its last.
- **Lists** show an item through `components/ItemListEntry`, with its photo's thumbnail (`components/ItemThumbnail`)
  and `components/TakenOutBadge` while it is out.
