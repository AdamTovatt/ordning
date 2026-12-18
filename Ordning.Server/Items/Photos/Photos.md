# Item photos

An item has at most one photo, stored on the server's ByteShelf shelf (`ByteShelf/`, configured by `BYTESHELF_URL`, `BYTESHELF_SHELF` and `BYTESHELF_KEY`).

## Where a photo is stored

- **On the shelf**, at the path `ByteShelfItemPhotoStore.PathOf` builds, the only place that layout is defined: in a directory of the database's own, named by its id, with no directory per item. The original is stored as it was uploaded, with the media type its bytes show (`PhotoFormatDetector`): JPEG, PNG, WebP, HEIC or HEIF. The type the upload declares is ignored. ByteShelf makes the thumbnail and preview from the original.
- **`items.photo_file_id`** holds the photo's ByteShelf file id, which stays the same wherever the file is moved. It is the record of which photo an item has.
- **`database_identity`** holds the database's id in its one row, made once by the migrations. A database made anew gets an id of its own, so it never reads or collects another's photos, even on the same shelf, as the dev databases share `ordning-dev`. Nothing collects the directory of a database that was dropped; trash it by hand.
- **A restored backup** keeps the id, and the photos whose files are still on the shelf. A photo replaced or removed since the backup was taken was moved to the shelf's trash by the sweep, which ByteShelf empties for good after its retention period (30 days by default). An item whose photo file is gone still names it, so it shows the broken-photo mark; setting or removing its photo works as for any other item.
- **A copy of a database**, made by a dump and restore or `CREATE DATABASE … TEMPLATE`, keeps the id too. Before it shares a shelf with the original, give it its own with `UPDATE database_identity SET id = gen_random_uuid()`; otherwise each one's sweep trashes the photos the other has stored since. The copy's existing photos stay in the original's directory, so it shows each one until the original replaces or removes it.

## Writing

- **Set or replace** (`PUT /api/Item/{id}/photo`, multipart, field `photo`; the write or admin role; the `Strict` rate limit, a window shared with every other `Strict` endpoint, see `RateLimiting.md`): the photo is uploaded first and the row updated after, so the row never points at a file that was not stored. It answers:
  - 200 with the item and its new photo URLs;
  - 400 for a file that is not a JPEG, PNG, WebP or HEIC/HEIF image, or a body that is cut off or breaks the multipart format;
  - 401 when signed out, and 403 without the write or admin role;
  - 404 for an item that does not exist;
  - 408 for a body sent slower than Kestrel's minimum data rate;
  - 413 for a body larger than Kestrel's request size limit (30 MB), the server's only size limit. A proxy in front must allow at least that much;
  - 429 past the rate limit;
  - 502 when ByteShelf does not store the photo. The item is left as it was.
- **Adding an item with a photo** takes two requests: the client's `AddItemPage` creates the item, then sets its photo. When the photo's request fails, the item stays, and its page says the photo did not upload and offers to send it again (`useItemPhoto`).
- **Remove** (`DELETE /api/Item/{id}/photo`; the write or admin role): the row is cleared.
- **Deleting an item** deletes its row.
- None of these deletes a file. Each leaves the files no row names any more for the sweep.

## Collecting files no item has

- `ItemPhotoSweepScheduler`, an EasyReasy.Auth `StoreSweep` as the refresh token sweep is, runs `ItemPhotoSweep` once every `ItemPhotoSweepScheduler.SweepInterval`, the first time one interval after the server starts, so starting the server never calls ByteShelf. The sweep is the only thing that deletes photo files.
- A sweep lists every file in the database's own photo directory, then reads which files the items' rows name, and moves to the shelf's trash each file no row names that was stored at least `ItemPhotoSweep.MinimumAge` ago. Listing before reading means a row that names a listed file by the time of the read is seen naming it; the minimum age spares a file whose row update is still under way.
- That covers every way a file is left behind: a replaced or removed photo, a deleted item's photo, a photo stored for an item deleted in the meantime, and one whose row update failed or never ran because the server stopped.
- A file the sweep fails to delete is tried again by the next sweep, and a failed sweep by the next one. Neither stops the scheduler.

## Reading

- Each item the API returns carries `photo: { thumbnailUrl, previewUrl }`, or null. The server issues the URLs (`PhotoUrlSigner`). The client never builds a photo URL itself, and the photo route is left out of the API description, so the generated client types offer no way to.
- A URL is signed with an HMAC-SHA256, keyed by `PHOTO_URL_SIGNING_KEY`, over the item, the file, the size and the expiry. The expiry is the end of the UTC day after the one the URL is issued on, so a URL stays the same all day and the browser's cache keeps serving it.
- `GET /api/Item/{id}/photo/{size}` needs no JWT; the signature authorizes it. The signature is checked first, so a forged URL costs no database read. Then the item's row must still point at the URL's file, so a replaced or removed photo is never served, though its file stays on the shelf until the sweep collects it. It answers:
  - the photo, cached `private, immutable` until the URL expires, since the URL changes when the photo does;
  - 503 with `Retry-After` while ByteShelf is still making that size, as it may be shortly after an upload;
  - 403 for a URL the server did not issue or that has expired;
  - 404 for a size other than `thumbnail` or `preview`, an item that no longer has that photo, or a size ByteShelf could not make.
- The client's `Photo` component shows a placeholder until the photo loads. An image cannot see why it failed, so after each failed load the component asks the URL for its status. On a 503 it tries again after `Retry-After`, and gives up on a photo still not made after `giveUpAfterMs`. On a 200 the photo was made between the two requests, and it tries again at once, only once. Any other answer, such as an expired URL's 403 or a replaced photo's 404, shows the photo as broken at once.
- A photo picked but not yet uploaded is shown from the device by the client's `PhotoPreview` component, which asks no server and shows a placeholder for a file the browser cannot draw.
- The route has its own rate-limit policy, `RateLimitPolicies.Photos`, and is marked `[SkipGlobalRateLimit]`, so the global limiter leaves it alone (see `RateLimiting.md`).
- Any failure of ByteShelf's, from not answering or refusing the key to a full shelf or a server error, raises `ByteShelfUnavailableException`, answered 502.
