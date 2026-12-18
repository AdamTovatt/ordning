import { fileURLToPath, URL } from 'node:url';
import { defineConfig } from 'vitest/config';

// Apart from vite.config.ts, which makes the dev server's HTTPS certificate as it loads: a test run needs none.
export default defineConfig({
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  test: {
    environment: 'node',
    include: ['src/**/*.test.ts', 'src/**/*.test.tsx'],
    // A .only left behind fails the run instead of quietly running one test.
    allowOnly: false,
  },
});
