# comandas-web

The restaurant's frontend (phase 5): React + TypeScript, built with Vite.

- `src/api/types.ts` — the services' DTOs as TypeScript types (typed contracts).
- `src/api/http.ts` — the one place that talks HTTP; failures carry the service's ProblemDetails.
- `src/api/client.ts` — one function per endpoint, grouped by owning service.
- `src/pages/` — one view per role (waiter, kitchen).

All calls use relative URLs (`/api/...`, `/hubs/...`). In development Vite's proxy forwards them to the gateway
(`http://localhost:5000`, override with `GATEWAY_URL`), so the browser sees one origin and needs no CORS.

```powershell
docker compose --profile app up -d --build --wait   # the backend, from the repository root
npm install
npm run dev     # http://localhost:5173
npm run build   # type-check (tsc) + production bundle in dist/
npm run lint
```
