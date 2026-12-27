## **Must have**

* Mobile-friendly UI
* Locations as the core concept for organizing items
* Unique, human-readable string ID for a location
* Required name and optional description for locations
* Items with a required name and optional description
* Easy way to add, remove, and move items
* Move a single item between locations
* Items can be stored in a location
* UTC timestamps (Postgres `timestamptz`) on locations and items
* Take an item out of its usual location, to somewhere outside Ordning, with an optional note saying why; give it new notes while it is out, and put it back. It keeps its location the whole time
* Item history: who added each item, recorded when it is created, and every take-out, note, put-back and move between locations, with when and who, shown on the item's page and never edited
* Easy-to-use UI for:
  * managing locations
  * placing items into locations

---

## **Should have**

* Move multiple items at once (bulk move)
* Locations can be both parent and child to one another in a limitless chain
* Optional item properties (key/value stored as strings)
* Protection against duplicate location IDs
* Search item by name
* Search location by name 
* Two roles: `write` to change items and locations, `admin` to manage accounts; a signed-in account without a role can look but not change
* Sign in with a passkey as well as a password
* A photo for an item, kept on ByteShelf

---

## **Could have**

* Filtering by properties
* Export/import (CSV/JSON)
* Preparation for relationships between locations (hierarchy, tags)

---

## **Won’t have (for now)**

* Advanced location hierarchy
* Automations or smart suggestions
* Barcodes / QR codes

---