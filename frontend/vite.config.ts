import path from 'node:path';
import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

// The Admin API key is read here, inside the Node process of the dev server.
// It is NOT prefixed with VITE_, so Vite never bundles it into browser code.
// Set it in `frontend/.env.local` (git-ignored) as ADMIN_API_KEY=...
export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '');
  const apiTarget = env.API_PROXY_TARGET || 'http://localhost:5281';
  const adminKey = env.ADMIN_API_KEY;
  const adminHeader = env.ADMIN_API_KEY_HEADER || 'X-Admin-Api-Key';
  const readOnlyMethods = new Set(['GET', 'HEAD', 'OPTIONS']);

  return {
    plugins: [react(), tailwindcss()],
    resolve: { alias: { '@': path.resolve(__dirname, 'src') } },
    server: {
      port: 5173,
      proxy: {
        '/api': {
          target: apiTarget,
          changeOrigin: true,
          configure: (proxy) => {
            proxy.on('proxyReq', (proxyReq, req) => {
              // Never forward a key supplied by the browser.
              proxyReq.removeHeader(adminHeader);
              // Server-side injection, only for state-changing calls.
              if (adminKey && !readOnlyMethods.has(req.method ?? 'GET')) {
                proxyReq.setHeader(adminHeader, adminKey);
              }
            });
          },
        },
      },
    },
  };
});
