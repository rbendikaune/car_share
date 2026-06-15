import { defineConfig } from 'vite'

// Bundles the dev dashboard into the orchestrator's wwwroot (served by Kestrel).
export default defineConfig({
  build: {
    outDir: '../wwwroot',
    emptyOutDir: true,
  },
  server: {
    port: 5173,
    proxy: {
      '/api': 'http://localhost:5100',
      '/hub': { target: 'http://localhost:5100', ws: true },
    },
  },
})
