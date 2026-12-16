import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// El navegador solo habla con Vite y este reenvía a cada servicio, así que no hace falta CORS.
// scripts/iniciar.ps1 indica las direcciones. Cuando exista el API Gateway, se apuntan a él.
function servicio(prefijo: string, destino: string) {
  return {
    [prefijo]: { target: destino, rewrite: (path: string) => path.slice(prefijo.length) },
  }
}

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5174,
    strictPort: true,
    proxy: {
      ...servicio('/clubes-api', process.env.CLUBES_API_URL ?? 'http://localhost:5081'),
      ...servicio('/miescom-api', process.env.MIESCOM_API_URL ?? 'http://localhost:5080'),
    },
  },
})
