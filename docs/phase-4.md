# Phase 4 — Microservices

**Goal:** split the monolith into bounded contexts that own their data and talk only through events: Orders, Menu and Kitchen, plus a gateway as the single entry point. The flow has to stay reliable when messages are late, duplicated or out of order, and when the broker is down.

**Result:** 13 steps (one commit each), **481 tests passing** (0 warnings). `docker compose --profile app up -d --build --wait` brings 7 containers up healthy in about 50 seconds. Through port 5000, a waiter's order reaches the kitchen and the kitchen's progress comes back to the order, with no service calling another.

| Test project | Methods | Change vs phase 3 |
|---|---|---|
| `Comandas.ArchitectureTests` | 17 | +10: contracts rules, no service references another, gateway and hosting boundaries |
| `Comandas.SharedKernel.Tests` | 21 | — |
| `Comandas.Gateway.Tests` | 4 | new: routing to stand-in services, 404s, health |
| `Comandas.ServiceDefaults.Tests` | 4 | new: the container health probe |
| `Orders.Domain.Tests` | 103 | −19: the menu model moved to Menu; + catalog copy, kitchen progress |
| `Orders.Application.Tests` | 49 | +4: catalog sync handlers |
| `Orders.API.Tests` | 7 | — |
| `Orders.IntegrationTests` | 61 | +12: outbox, catalog sync, kitchen progress, consumer translation, retry policy |
| `Menu.Domain.Tests` | 38 | new (the Composite moved here) |
| `Menu.IntegrationTests` | 14 | new: API, events, Redis decorators |
| `Kitchen.Domain.Tests` | 11 | new |
| `Kitchen.IntegrationTests` | 11 | new: tickets from events, cancellation, concurrency, consumer translation |

> Theories expand into many cases, so the 340 methods above run as 481 tests.

---

## 1. What was built

```text
                         ┌──────────────── gateway :5000 (YARP) ────────────────┐
                         │ /api/menu        /api/orders        /api/kitchen      │
                         └──────┬───────────────┬────────────────────┬──────────┘
                                ▼               ▼                    ▼
                          menu-api :5103   orders-api :5102    kitchen-api :5104
                          MenuDb + Redis   OrdersDb            KitchenDb
                                │  ▲            │  ▲                 │  ▲
                                ▼  │            ▼  │                 ▼  │
                         ════════════════ RabbitMQ (publish/subscribe) ════════════════
    MenuItemCreated / PriceChanged / Removed ──► Orders (local catalog)
    OrderConfirmed ──► Kitchen (opens a ticket)        OrderCancelled ──► Kitchen (voids it)
    OrderPreparationStarted / OrderReady ──► Orders (moves the order forward)
```

```text
src/BuildingBlocks/
├── Comandas.Contracts               integration events: sealed records of primitives, no dependencies
├── Comandas.ServiceDefaults         logging, /health endpoints, container health probe (every executable)
└── Comandas.ServiceDefaults.SqlServer  readiness check + resilient startup migration, generic over the DbContext
src/Services/{Orders,Menu,Kitchen}/  four Clean Architecture layers each, own database, own Dockerfile
src/Gateway/Comandas.Gateway         YARP routes from configuration
```

---

## 2. Concepts practiced, and where to find them

| Concept | Where | Key idea |
|---|---|---|
| **Bounded context, database per service** | `src/Services/*`, `ServiceBoundaryTests` | Each service owns its model and its database; an architecture test fails if one references another's code. |
| **Integration vs domain events** | `Comandas.Contracts`, `Publish*Handler` | Domain events stay inside a service; integration events are a public contract (primitives, timestamps, additive changes only), mapped explicitly. |
| **Publish/subscribe** | `MessagingRegistration` (each service) | Queues are prefixed per service (`orders-…`, `kitchen-…`), so every subscriber gets its own copy. |
| **Transactional Outbox** | MassTransit EF outbox (D9), `EfUnitOfWork` | The message is written in the same transaction as the change and delivered later; a rolled-back change never announces anything, a broker outage only delays delivery. |
| **Idempotent consumer / Inbox** | `UseEntityFrameworkOutbox` on every endpoint | Redelivered messages (same id) are skipped; re-published facts are absorbed by the domain (`RecordKitchenReady`, `CreateTicketForOrder`, `Cancel`). |
| **Eventual consistency, data ownership** | `CatalogItem` (Orders) | Orders keeps a read-only copy of the menu, updated by Menu's events, newer-wins by `OccurredAt`. |
| **Choreography** | `OrderPreparationStartedConsumer`, `OrderReadyConsumer` | Nobody orchestrates: each service reacts to facts. "Ready" overtaking "started" catches up through both states. |
| **Compensating action** | `CancelTicketForOrderCommandHandler` | No distributed transaction: the kitchen undoes its own part when an order is cancelled, with only final outcomes (nothing to undo, already done, too late → logged). |
| **Retry policy** | `UseMessageRetry` (Orders, Kitchen) | Transient failures (RowVersion or unique-index collisions) are retried outside the outbox; a broken rule (`DomainException`) is not. |
| **Decorator / OCP** | `CachedMenuReadService`, `CacheInvalidatingUnitOfWork` | Redis cache-aside added around the read model without touching it; invalidated after every save; falls back to the database. |
| **API Gateway** | `Comandas.Gateway` | One address for clients; routes are configuration; the gateway knows no service code. |
| **Distributed tracing (basic)** | W3C `traceparent` | YARP forwards the trace context: the same TraceId appears in the gateway's and the service's logs. |
| **Testing asynchronous systems** | `ConsumerTranslationTests`, `MessageRetryTests`, `*FlowTests` | Three layers: translation alone (in-memory harness, no database), failure policy (attempts counted), end to end with Testcontainers. Wait for a condition, never a fixed sleep. |

---

## 3. Decisions taken

| # | Decision | Chosen | Why |
|---|---|---|---|
| D9 | Outbox implementation | MassTransit EF Core bus outbox | Production-grade and includes the Inbox; the "write before commit" phase stays explicit in our Unit of Work. |
| D10 | Decorator registration | Manual factory registration | The wrapping is visible in one place; Scrutor only if decorators multiply. |
| — | What Menu caches | The read model (DTOs), not the repository | The repository returns tracked domain objects used for writes; they do not belong in a cache. |
| — | Redis version | `redis:7.2-alpine` | The last BSD-licensed line (same reasoning as D1). |
| — | Kitchen progress in Orders | Idempotent domain methods (`RecordKitchenStarted/Ready`) | Facts can arrive twice or out of order; the rule belongs to the order, not to the consumer. |
| — | Cancellation after the food is ready | Keep the ticket, log a warning | The food exists; a person decides. Retrying cannot change that. |
| — | Container health checks on chiseled images | The app probes itself (`--health-probe`) | Keeps D8 (no shell, no curl) without adding tools to the image. |
| — | Duplicated hosting code (the step 4.13 discussion) | Extracted into `Comandas.ServiceDefaults` (+ `.SqlServer`) | It was identical in three APIs. Composed in the API, so Infrastructure keeps only adapters; split in two so the gateway does not carry EF Core. The ProblemDetails handler stays per service: each maps its own exceptions. |

---

## 4. Problems found and lessons learned

1. **A test harness can change what it tests.** Re-applying the whole bus configuration inside MassTransit's harness nested the Inbox filter twice ("connection already in a transaction") and disabled the Outbox for requests. Only the Outbox is re-applied now; the atomicity test caught it.
2. **Outbox-delivered messages are invisible to the harness's publish observers.** Tests prove delivery with a probe consumer instead, which is the end-to-end evidence anyway.
3. **Idempotency needs more than an Inbox.** The Inbox only catches the same message id. A re-published fact has a new id, and two copies processed at the same time both pass an "exists?" check. Domain rules absorb repeats, and a retry policy turns the unique-index collision into a no-op. Kitchen had no retry policy until step 4.12; a test written first showed the fault.
4. **Static state in a generic class exists once per closed type.** The first attempt counter for the retry tests read a different dictionary than the one being written.
5. **Shells rewrite arguments.** Git Bash turned `/health/ready` into a Windows path; the probe crashed with a `UriFormatException`. It now validates its input (regression test), and the probe itself was never the problem inside Docker.
6. **Dockerfiles must list every project they restore.** Adding Contracts, then ServiceDefaults, meant a new `COPY` line in each Dockerfile; the first build without it failed.
7. **Known limit, documented rather than solved:** if `OrderCancelled` overtook `OrderConfirmed` (different queues), the kitchen would still open the ticket. Unlikely (two transactions seconds apart); a fix would need a tombstone per order.

---

## 5. How to run it

```powershell
docker compose --profile app up -d --build --wait   # whole system, ~1 min, every container healthy
./scripts/smoke-test.ps1                            # happy path through the gateway (port 5000)
# RabbitMQ UI: http://localhost:15672 (user and password from .env)
docker compose --profile app down
```

**Next (phase 5):** real time in Kitchen (SignalR), a notifications worker for `OrderReady`, and the React frontend for waiters and the kitchen.
