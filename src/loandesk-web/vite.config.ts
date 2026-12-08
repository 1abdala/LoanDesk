import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

// In development the browser talks only to the Vite server; requests to /api are
// forwarded to the ASP.NET Core API, so no CORS setup is needed locally.
const apiTarget = process.env.LOANDESK_API_URL ?? 'http://localhost:5148'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: apiTarget, changeOrigin: true },
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    restoreMocks: true,
    unstubGlobals: true,
  },
})
