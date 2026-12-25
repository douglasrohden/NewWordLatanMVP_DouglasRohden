import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 3000,
    // In development Vite forwards /api to the API, the same job nginx does in Docker.
    proxy: { '/api': 'http://localhost:8080' },
  },
})
