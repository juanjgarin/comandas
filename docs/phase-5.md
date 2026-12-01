# Phase 5 — Real time, notifications, frontend

**Goal:** close the loop with people: a kitchen screen that updates by itself, a notification when food is ready, and a web app for waiters and the kitchen, all running in containers behind one address.

**Result:** 9 steps (one commit each), **506 tests passing** (0 warnings; the frontend builds and lints clean). `docker compose --profile app up -d --build --wait` brings 9 containers up healthy, and both `scripts/smoke-test.ps1` and `scripts/walkthrough.ps1` pass against them. The app is at http://localhost:3000.

| Test project | Methods | Change vs phase 4 |
|---|---|---|
| `Kitchen.IntegrationTests` | 13 | +2: ticket changes pushed through SignalR |
| `Comandas.Gateway.Tests` | 4 | the hub's negotiate request is routed (a case of an existing theory) |
| `Comandas.ServiceDefaults.Tests` | 6 | +2 methods (3 cases each): `/health/ready` for Healthy, Degraded and Unhealthy; live ignores readiness |
| `Notifications.Tests` | 3 | new: notice content, retry then delivery, give up with a Fault |
| `Comandas.ArchitectureTests` | 17 | the new service joins the boundary rules |
| everything else | — | unchanged |

The frontend has no automated tests: it was verified in the browser (steps 5.3–5.7) and by the walkthrough script. That is the honest gap of this phase; a component test layer (Vitest + Testing Library) would be the next addition.

> Theories expand into many cases, so the 347 methods run as 506 tests.

---

## 1. What was built

```text
Kitchen.API/RealTime/        KitchenHub (strongly typed) · IKitchenBoardClient · SignalRKitchenBoardNotifier (adapter)
Kitchen.Application/         IKitchenBoardNotifier (port), called after every saved ticket change
Notifications.Worker/        OrderReadyConsumer · INotificationSender · LoggingEmailSender (one project, no layers)
src/Web/comandas-web/
├── src/api/                 types.ts (typed contracts) · http.ts (ApiError with ProblemDetails) · client.ts (one function per endpoint)
├── src/pages/               HomePage · WaiterPage · KitchenPage
├── src/waiter/              MenuList · OrderPanel (presentational)
├── src/kitchen/             useKitchenBoard (hook: HTTP list + hub push + reload on reconnect)
├── Dockerfile · nginx.conf.template   Node build → unprivileged nginx
scripts/walkthrough.ps1      waiter → kitchen → ready → notification → delivered, with waits instead of sleeps
```

```text
browser ──► nginx :3000 ──► /api/*  ──► gateway ──► Menu · Orders · Kitchen
   ▲            │           /hubs/* ──► gateway ──► Kitchen (WebSocket)
   └── TicketChanged push ◄──────────────────────────────┘
```

---

## 2. Concepts practiced, and where to find them

| Concept | Where | Key idea |
|---|---|---|
| **Observer over the network** | `KitchenHub`, `useKitchenBoard` | The server pushes each changed ticket; screens never poll the kitchen. Clients only listen and act through the HTTP API, so every change still passes the same validated use cases. |
| **Port and adapter for push** | `IKitchenBoardNotifier` → `SignalRKitchenBoardNotifier` | Use cases do not know SignalR exists. Called after the commit and never throws: a failed push is logged, not a failed request. |
| **Strongly typed hub** | `IKitchenBoardClient` | The message name is a method name the compiler checks, not a string repeated on both sides. |
| **Background worker, Strategy + DIP** | `Notifications.Worker`, `INotificationSender` | The consumer decides what to say, an implementation how it travels. Exponential backoff, then the error queue. |
| **Readiness is a yes/no question** | `HealthEndpoints.MapDefaultHealthEndpoints` | Degraded is "not ready" (503). MassTransit reports Degraded when the broker is down, and ASP.NET answers that with 200 by default. |
| **Typed contracts** | `api/types.ts` | The services' DTOs written once, checked by the compiler everywhere they are used. |
| **One error shape end to end** | `api/http.ts` | A failed call becomes an `ApiError` carrying the ProblemDetails, so a screen shows the business reason ("Cannot confirm an order without lines.") and not "Error 409". |
| **Smart and presentational components** | `WaiterPage` vs `MenuList` / `OrderPanel` | One component owns state and API calls; the others render and report clicks. |
| **The server owns the rules** | `OrderPanel` | Totals and discounts are the server's numbers; the UI offers only the actions valid for the status. |
| **Same origin, no CORS** | `vite.config.ts`, `nginx.conf.template` | Relative URLs everywhere; a dev proxy and nginx forward `/api` and `/hubs` (WebSocket upgrade) to the gateway. |
| **Multi-stage build for a SPA** | `comandas-web/Dockerfile` | Node and `node_modules` stay in the build stage; a non-root nginx with the static files is what runs (82 MB). |
| **End-to-end verification** | `scripts/walkthrough.ps1` | Waits for each event (eventual consistency) instead of sleeping; reads the worker's log for the last hop. |

---

## 3. Decisions taken

| # | Decision | Chosen | Why |
|---|---|---|---|
| — | Notifications structure | One project, no layers | No business rules and no database: four layers would be empty (YAGNI). |
| — | Duplicate notices | Accepted (no Inbox) | "Your dish is ready" twice is harmless; a payment receipt would need deduplication. Documented in the consumer. |
| — | Frontend contracts | Hand-written types | A handful of DTOs; generating them from OpenAPI is the next step if they grow. |
| — | How the waiter follows an order | Polling every 3 s while it can still change | The order moves through events the waiter does not trigger and has no hub of its own; the kitchen, which needs immediacy, uses SignalR. |
| — | Scale-out of the hub | Not done, noted | One Kitchen instance needs no backplane; several would need Redis so a push reaches every connected screen. |
| — | Frontend image | `nginx-unprivileged` | Non-root and on 8080, the same rule as the .NET images (D8). |

---

## 4. Problems found and lessons learned

1. **A health status can be ignored by the framework.** With RabbitMQ down the notifications worker still answered `/health/ready` with 200, because MassTransit reports Degraded and ASP.NET treats Degraded as healthy. The first fix (a MassTransit option) changed nothing; reading the worker's own log showed the real status. Now covered by tests and by stopping the broker for real.
2. **Verify a "fix" that should change behaviour, not just that it compiles.** The probe exit code stayed 0 after the first attempt; only running it against the stopped broker showed it.
3. **A client must recover missed pushes.** SignalR does not replay messages sent while a client was disconnected, so the board reloads its list after every reconnection and subscribes before loading (a push that races the load wins by id).
4. **React StrictMode mounts twice in development**, so the first hub connection is stopped while negotiating and logs an error. Noise only in dev; the production bundle connects once.
5. **A template can quietly weaken a project.** The Vite template left TypeScript's `strict` off; it is on now.
6. **Build context matters.** The .NET images build from the repository root, so a new `node_modules` folder under it would have been sent to Docker on every build: `.dockerignore` skips it.
7. **A scratch script is not a test.** The walkthrough started as throwaway commands; once it worked it became `scripts/walkthrough.ps1`, so the proof can be repeated.

---

## 5. How to run it

```powershell
docker compose --profile app up -d --build --wait   # 9 containers, about a minute
./scripts/walkthrough.ps1                           # the whole journey, 13 checks
# open http://localhost:3000 in two windows: /waiter and /kitchen
docker compose --profile app down
```

**What the project covers now:** an object-oriented domain, Clean Architecture per service, EF Core, CQRS, messaging with an outbox, a gateway, a real-time UI, containers with health checks, and tests at every level. See the [README](../README.md) for the map from each pattern to its file.
