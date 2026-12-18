import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';

// The dev server proxies /api to the ASP.NET Core backend, so the browser sees a single
// origin and no CORS setup is needed during development.
const apiTarget = process.env.API_URL ?? 'http://localhost:5162';

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: apiTarget, changeOrigin: true },
    },
  },
});
