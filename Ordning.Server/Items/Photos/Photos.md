# Item photos

An item has at most one photo, stored on the server's ByteShelf shelf (`ByteShelf/`, configured by `BYTESHELF_URL`, `BYTESHELF_SHELF` and `BYTESHELF_KEY`).

## Where a photo is stored

- **On the shelf**, at the path `ByteShelfItemPhotoStore.PathOf` builds, the only place that layout is defined. The original is stored as it was uploaded, with the media type its bytes show (`PhotoFormatDetector`): JPEG, PNG, WebP, HEIC or HEIF. The type the upload declares is ignored. ByteShelf makes the thumbnail and preview from the original.
- **`items.photo_file_id`** holds the photo's ByteShelf file id, which stays the same wherever the file is moved. It is the record of which photo an item has.

## Writing

- **Set or replace** (`PUT /api/Item/{id}/photo`, multipart, field `photo`): the photo is uploaded first and the row updated after, so the row never points at a file that was not stored. The row is updated in one statement that locks it and returns the photo it had before (`ItemRepository.SwapPhotoAsync`), so when two replaces run at once, every replaced photo is returned exactly once. That previous photo's file is deleted last. It answers:
  - 200 with the item and its new photo URLs;
  - 400 for a file that is not a JPEG, PNG, WebP or HEIC/HEIF image;
  - 404 for an item that does not exist;
  - 413 for a body larger than Kestrel's request size limit (30 MB), the server's only size limit. A proxy in front must allow at least that much;
  - 502 when ByteShelf does not store the photo. The item is left as it was.
- **Remove** (`DELETE /api/Item/{id}/photo`): the row is cleared, then the file deleted.
- **Deleting an item** deletes its photo's file after the row.
- A deleted file goes to the shelf's trash. When deleting a file fails, the item is still as the caller asked and the file only stays on the shelf, so the failure is logged and the request still succeeds.
- A photo stored for an item that was deleted in the meantime is deleted again. So is one whose row update failed, unless re-reading the row shows the update committed after all. When the row cannot be re-read either, the file stays on the shelf.

## Reading

- Each item the API returns carries `photo: { thumbnailUrl, previewUrl }`, or null. The server issues the URLs (`PhotoUrlSigner`). The client never builds a photo URL itself, and the photo route is left out of the API description, so the generated client types offer no way to.
- A URL is signed with an HMAC-SHA256, keyed by `PHOTO_URL_SIGNING_KEY`, over the item, the file, the size and the expiry. The expiry is the end of the UTC day after the one the URL is issued on, so a URL stays the same all day and the browser's cache keeps serving it.
- `GET /api/Item/{id}/photo/{size}` needs no JWT; the signature authorizes it. The signature is checked first, so a forged URL costs no database read. Then the item's row must still point at the URL's file, so a replaced or removed photo is never served, even when deleting its file failed. It answers:
  - the photo, cached `private, immutable` until the URL expires, since the URL changes when the photo does;
  - 503 with `Retry-After` while ByteShelf is still making that size, as it may be shortly after an upload;
  - 403 for a URL the server did not issue or that has expired;
  - 404 for a size other than `thumbnail` or `preview`, an item that no longer has that photo, or a size ByteShelf could not make.
- The route has its own rate-limit policy, `RateLimitPolicies.Photos`, which the global limiter skips (see `RateLimiting.md`).
- ByteShelf not answering, or refusing the key, raises `ByteShelfUnavailableException`, answered 502.
