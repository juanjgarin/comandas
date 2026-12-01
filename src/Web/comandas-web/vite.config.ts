import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// The dev server forwards API calls and the SignalR hub to the gateway (step 4.10), so the browser sees ONE origin:
// no CORS, and the same relative URLs work in the container behind nginx (step 5.6).
// Another gateway address: GATEWAY_URL=http://localhost:5050 npm run dev
const gateway = process.env.GATEWAY_URL ?? 'http://localhost:5000'

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': gateway,
      '/hubs': { target: gateway, ws: true }, // WebSockets for the kitchen board (step 5.5)
    },
  },
})
