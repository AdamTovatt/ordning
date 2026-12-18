# Items

What is stored and where: items, each in its usual location, and each item's history of take-outs, notes,
put-backs and moves. Locations, the places items live in, are their own domain (`Locations/`).

## Items (`items`)

An item has a name, an optional description, optional properties (string keys and values), at most one
photo ([Photos.md](Photos/Photos.md)) and the id of its **usual location**. Items go only in a location
with no child locations. The location's id never changes, and a location with items in it cannot be deleted.

`ItemRepository` reads every item through one column list, which takes in the item's take-out state, so
every read (an item, a list, search, an insert's `RETURNING`) answers the same shape.

## History (`item_event`)

Each item's history is a list of events, ordered by `seq`, never by time:

| Kind | What happened | What it carries |
|---|---|---|
| `taken_out` | Taken out of its usual location, to somewhere outside Ordning | An optional note: why |
| `note` | A new note while it is out, which becomes the current one | The note |
| `put_back` | Put back in its usual location | Nothing more |
| `moved` | Moved to another location, which becomes its usual one | Both locations' ids and names, as they were then |

Every event also records who did it (the account, and its display name then) and when, by the database's
clock. A check per kind pins which columns are set.

- **Append only.** `ItemEventRepository` alone writes the table, one method per kind, and nothing updates or
  deletes an event. Deleting an item deletes its history with it, the one exception.
- **State comes from the history.** An item is out while its latest `taken_out` or `put_back` is a
  `taken_out`, and its current note is the newest `taken_out` or `note` since. No state is copied onto
  `items`. The rules that derive from the history live in views, which the item reads go through:
  `item_take_out` (the take-out state), `item_last_seq` (what a write appends after) and `item_history_notes`
  (what search matches). `ItemRepository` never reads the table itself.
- **A taken-out item keeps its location.** It stays listed there, and moving it changes its usual location
  while it stays out. Putting it back always means back to its usual location.
- **Moved locations are not linked.** A location's id can be used again once its location is deleted, so a
  `moved` event keeps the names, and shows what happened then, not what the id names now.
- **Accounts with history stay.** `item_event.user_id` holds its account (`ON DELETE RESTRICT`).

## Writes

`ItemService` runs each write command in one transaction of its own, except setting a photo, which stores
the photo on ByteShelf first ([Photos.md](Photos/Photos.md#writing)). A write to an item's history reads the
item, its take-out state and its last `seq` in one statement (`ItemRepository.GetForWriteAsync`), then
appends at the next `seq`. When two writes race, the second hits the unique index on `(item_id, seq)` and
is refused as a conflict (409), so a history never holds two take-outs in a row. The read takes no lock, so
the item can also be deleted before the append; the event's foreign key to the item then refuses it, as the
same conflict. A move reads its items in id order, so two moves of the same items wait on each other
instead of deadlocking.

Notes follow `ItemNote`: trimmed, and no longer than its `MaxLength`, the width of `item_event.note`. A
take-out's note may be left out; a new note's may not.

## Endpoints

| Method and route | Who | What it does |
|---|---|---|
| `GET /api/Item`, `GET /api/Item/location/{locationId}` | signed in | Every item; the items whose usual location it is, taken-out ones included. |
| `GET /api/Item/{id}` | signed in | One item, with `takeOut: { takenOutAt, note }` while it is out and `null` otherwise; 404 for no such item. |
| `GET /api/Item/search?q=&offset=&limit=` | signed in | Items whose name, description, properties or any note in their history match, best first; every item when `q` is empty. 400 for a page out of range. |
| `GET /api/Item/{id}/history` | signed in | The item's events, newest first; 404 for no such item. |
| `POST /api/Item` | write, admin | Creates an item (201). 400 for a location that does not exist or has child locations. |
| `PUT /api/Item/{id}` | write, admin | Changes an item's name, description and properties; 404 for no such item. |
| `DELETE /api/Item/{id}` | write, admin | Deletes an item and its history (204); 404 for no such item. |
| `PUT`, `DELETE /api/Item/{id}/photo`; `GET /api/Item/{id}/photo/{size}` | write, admin; a signed URL | Sets or removes an item's photo, and serves it ([Photos.md](Photos/Photos.md)). |
| `POST /api/Item/move` | write, admin | Moves items to a location and records a `moved` event for each; answers how many moved. An item already there is left as it is. 400 for no items or a location that does not take items, 404 for an item that does not exist, 409 for a lost race. |
| `POST /api/Item/{id}/take-out` | write, admin | Takes an item out, with an optional `note` (the body may be left out); answers the item. 409 when it is out already. |
| `POST /api/Item/{id}/notes` | write, admin | Gives a taken-out item a new `note`; answers the item. 400 for a missing or blank note, 409 when it is not out. |
| `POST /api/Item/{id}/put-back` | write, admin | Puts a taken-out item back; answers the item. 409 when it is not out. |

The writes to a history also answer 404 for an item that does not exist when the write reads it, 409 when
another write to the item got there first (deleting it included, between the read and the append), and 400
for a note longer than `ItemNote` allows.

What is refused is refused with the refusals in `Items/Exceptions`, each a `RefusalException`
(`Refusals/`) whose `Kind` sets the status (`ExceptionHandlingMiddleware`). The services throw them, except
the lost race, which the database catches (the unique index on `(item_id, seq)`, or the foreign key to the
item): `ItemEventRepository`'s appends throw that one.

## The client

- **The item's page** (`pages/ItemDetailPage`) shows a taken-out item's banner (`components/TakenOutBanner`:
  since when, the current note, New note and Put back) and its history (`components/ItemHistorySection`).
  Taking an item out (`components/TakeOutItemModal`) asks why, and asks once more before taking it out
  without a note. Every write to a history answers the item; the page puts the answer in place of its item,
  and the history reads itself again whenever it is given the item anew. A write refused because the item
  changed or is gone (409, 404) has the page read the item again instead (`isOutdatedRefusal`), since
  sending it again would be refused again.
- **Lists** show an item through `components/ItemListEntry`, with its photo's thumbnail (`components/ItemThumbnail`)
  and `components/TakenOutBadge` while it is out.
