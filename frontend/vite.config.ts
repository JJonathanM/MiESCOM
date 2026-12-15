import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    strictPort: true,
    // El navegador solo habla con Vite, así que el token viaja al mismo origen y no hace falta
    // configurar CORS en el backend. scripts/iniciar.ps1 indica el puerto del backend con
    // MIESCOM_API_URL (por defecto, 5080).
    proxy: {
      '/api': process.env.MIESCOM_API_URL ?? 'http://localhost:5080',
      '/clubes-api': {
        target: process.env.CLUBES_API_URL ?? 'http://localhost:5081',
        rewrite: (path) => path.replace(/^\/clubes-api/, ''),
      },
    },
  },
})
