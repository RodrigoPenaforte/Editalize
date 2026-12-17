import vue from '@vitejs/plugin-vue'
import vuetify from 'vite-plugin-vuetify'
import { defineConfig } from 'vite'

export default defineConfig({
  plugins: [vue(), vuetify({ autoImport: true })],
  server: {
    port: 5173,
    proxy: {
      '/health': { target: 'http://localhost:5080', changeOrigin: false },
      '/api': { target: 'http://localhost:5080', changeOrigin: false },
    },
  },
})
