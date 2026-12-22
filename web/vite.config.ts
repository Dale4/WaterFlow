import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The browser calls /api on this dev server. Vite forwards that to the API
// and keeps the original Host, so newave.localhost selects that tenant.
export default defineConfig({
  plugins: [react()],
  server: {
    host: true,
    port: 5173,
    allowedHosts: true,
    proxy: {
      '/api': {
        target: 'http://localhost:5080',
        changeOrigin: false,
        rewrite: (path) => path.replace(/^\/api/, ''),
      },
    },
  },
})
