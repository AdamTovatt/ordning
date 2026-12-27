import { fileURLToPath, URL } from 'node:url';
import { env } from 'node:process';
import plugin from '@vitejs/plugin-react';
import { defineConfig } from 'vitest/config';

// The backend's own address: SpaProxy starts Vite with the backend's environment.
const target = env.ASPNETCORE_URLS
  ? env.ASPNETCORE_URLS.split(';')[0].replace('localhost', '127.0.0.1')
  : 'http://127.0.0.1:5196';

const toServer = { target, secure: false };

export default defineConfig({
  plugins: [plugin()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  // Listens on localhost only; `npm run dev -- --host <address>` serves it elsewhere.
  server: {
    proxy: {
      '^/api/*': toServer,
      // The API explorer, so the dev port serves it as the server's own port does.
      '/swagger': toServer,
    },
    // SpaProxyServerUrl in Ordning.Server.csproj and APP_BASE_URL in launchSettings_git.json name this port. It is
    // the house dev port, the one a dev subdomain's reverse proxy forwards to, so another app's dev server on it
    // must stop first.
    port: 44903,
    strictPort: true,
    open: false,
    // Requests arrive through that proxy under its own host name. `true` turns off Vite's DNS-rebinding check,
    // because the proxied name differs per developer and nothing tells this file what it is.
    allowedHosts: true,
  },
  test: {
    environment: 'node',
    include: ['src/**/*.test.ts', 'src/**/*.test.tsx'],
    // A .only left behind fails the run instead of quietly running one test.
    allowOnly: false,
  },
});
