# Locations

The places items live in ([Items](../Items/Items.md)): what a location is, how locations form a tree, and
what may be done to one that has something in it.

## Locations (`locations`)

A location has an **id**, a name, an optional description and an optional parent.

- **The id is a person's to choose**: readable text, unique, given when the location is made. It is what is
  written on the shelf, so nothing changes it afterwards. An id is free again once its location is deleted.
- **The parent** is another location. Chains go as deep as they are made; a location without a parent is a
  root. A location may never be its own ancestor: `LocationService` walks up from the new parent before every
  create and update, and refuses if it meets the location itself. The database does not check this.

**A location that holds items can still get a child.** Its items stay where they are, but it takes no more: which
locations take items is Items' rule ([Items](../Items/Items.md#items-items)).

**A location in use cannot be deleted.** The foreign keys of its child locations and its items refuse it
(`ON DELETE RESTRICT`), and `LocationRepository` says which of the two it was.

## Reading them

- **The tree** is built by `LocationService` from one read of every location, siblings ordered by name.
- **The path** from the root down to a location is one recursive query.
- **Search** is PostgreSQL's full-text search over id, name and description, matching the start of each word.
  A match in the id or name ranks above one in the description, and matching every word above matching some.

## Endpoints

| Method and route | Who | What it does |
|---|---|---|
| `GET /api/Location`, `GET /api/Location/tree` | signed in | Every location; every location as a tree. |
| `GET /api/Location/{id}` | signed in | One location; 404 for no such location. |
| `GET /api/Location/{id}/children`, `GET /api/Location/{id}/path` | signed in | Its child locations; the locations from the root down to it. Both are empty for no such location. |
| `GET /api/Location/search?q=&offset=&limit=` | signed in | Locations that match, best first; every location when `q` is empty. 400 for a page out of range (`limit` is 1 to 100). |
| `POST /api/Location` | write, admin | `{ id, name, description?, parentLocationId? }`: makes a location (201). 400 for an id in use or a parent that does not exist. |
| `PUT /api/Location/{id}` | write, admin | `{ name, description?, parentLocationId? }`: sets its name, description and parent, all three: one left out is cleared, and the name is required. 400 for no such location, a parent that does not exist, or one that would make a circle. |
| `DELETE /api/Location/{id}` | write, admin | Deletes it (204). 404 for no such location, 400 while it has child locations or items. |

Unlike the other domains, Locations refuses with `ArgumentException`, `InvalidOperationException` and
`DatabaseConstraintViolationException`, not a `RefusalException` (`Refusals/`). `ExceptionHandlingMiddleware`
answers all three 400, so updating a location that does not exist is a 400 and not a 404.

## The client

- **Pages**: `LocationsPage` (the tree and search), `LocationDetailPage` (one location, its parent and its items),
  `AddLocationPage` and `EditLocationPage`.
- **A suggested id**: once a new location has a parent and a name, `AddLocationPage` suggests the parent's id,
  the name's first letter and a number (`garageS1`). It can be changed before saving.
- **Choosing a location**, for an item or as a parent, goes through `components/LocationPicker`, which shows
  `components/LocationTree`.
