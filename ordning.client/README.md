# ordning.client

Ordning's web app: React, TypeScript, Vite and Tailwind CSS. The server starts it in development and serves its
build in production ([running Ordning](../README.md#running-it)).

```bash
npm ci
npm run dev        # Vite on port 44903, forwarding /api and /swagger to the server (ASPNETCORE_URLS, else :5196)
npm run lint
npm test           # Vitest
npm run build      # type-check, then build into dist/
npm run codegen    # src/types/api.ts, from a server running in Development on :5196
```

- `src/pages` holds the pages, `src/components` what they are built of, and `src/components/ui` the generic pieces:
  every button, field, image and dialog comes from there.
- `src/services` talks to the server. `session.ts` alone owns the tokens, and `authFetch.ts` renews them.
- `src/types/api.ts` is generated, never edited by hand.
- Colors are CSS variables in `src/styles`.

Renewing a session needs the browser's Web Locks, and passkeys need `APP_BASE_URL`'s own host. Browsers give a page
either one only over https or on `localhost`, so at a plain `http://<address>` a sign-in lasts until its
access token runs out.

What each part does is in the server's domain docs, under "The client":
[Items](../Ordning.Server/Items/Items.md#the-client), [Locations](../Ordning.Server/Locations/Locations.md#the-client).
