/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The API runs separately (dotnet run) on port 5203. In development Vite forwards /api calls to it,
// so the browser only ever talks to one origin and the API needs no CORS setup.
const apiUrl = process.env.API_URL ?? 'http://localhost:5203'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': apiUrl,
      '/health': apiUrl,
    },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/test/setup.ts'],
    restoreMocks: true,
  },
})
