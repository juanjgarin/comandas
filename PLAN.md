# Comandas — Implementation Plan

A practice/portfolio order-management system for a restaurant. The goal is **learning**: every step names the concept it practices, and clarity wins over cleverness.

> Status legend: `- [ ]` pending · `- [x]` done. Each step is small enough to build, test and commit on its own.

---

## 1. Target solution structure

```text
mini-restaurant/
├── Comandas.slnx                      # solution (XML .slnx format, .NET 10 default)
├── Directory.Build.props              # shared MSBuild settings (net10.0, nullable, warnings as errors)
├── Directory.Packages.props           # central package management (one version per package)
├── global.json                        # pins the .NET SDK (10.0.x) and opts dotnet test into Microsoft.Testing.Platform
├── .editorconfig / .gitignore / .dockerignore
├── dotnet-tools.json                  # local tools (dotnet-ef 10.0.x, pinned to match EF Core 10)
├── docker-compose.yml                 # infra + services
├── .env.example                       # sample secrets (the real .env is git-ignored)
├── PLAN.md / CLAUDE.md / README.md
├── docs/
│   └── phase-N.md                     # what was learned in each phase
├── src/
│   ├── BuildingBlocks/
│   │   ├── Comandas.SharedKernel/     # Entity, AggregateRoot, ValueObject, IDomainEvent, DomainException
│   │   └── Comandas.Contracts/        # integration events shared between services (phase 4)
│   ├── Services/
│   │   ├── Orders/
│   │   │   ├── Orders.Domain/         # entities, value objects, states, discounts, domain events
│   │   │   ├── Orders.Application/    # commands, queries, handlers, validators, abstractions (interfaces)
│   │   │   ├── Orders.Infrastructure/ # EF Core, repositories, UoW, messaging, outbox
│   │   │   └── Orders.API/            # endpoints, DI composition root, error handling
│   │   ├── Menu/      (Menu.Domain / .Application / .Infrastructure / .API)        # phase 4
│   │   ├── Kitchen/   (Kitchen.Domain / .Application / .Infrastructure / .API)  # phase 4–5
│   │   └── Notifications/Notifications.Worker/                                    # phase 5
│   ├── Gateway/Comandas.Gateway/      # YARP reverse proxy (phase 4)
│   └── Web/comandas-web/              # React + Vite + TypeScript (phase 5)
└── tests/
    ├── Orders.Domain.Tests/           # pure unit tests, no I/O
    ├── Orders.Application.Tests/      # handlers/validators with fakes
    ├── Orders.IntegrationTests/       # Testcontainers (SQL Server) + WebApplicationFactory
    ├── Comandas.ArchitectureTests/    # enforces layer dependency rules
    ├── Menu.*Tests / Kitchen.*Tests   # phase 4+
    └── ...
```

Tentative ports (local dev): Gateway `5000` · Menu.API `5101` · Orders.API `5102` · Kitchen.API `5103` · SQL Server `1433` · RabbitMQ `5672` / UI `15672` · Redis `6379` · Web `5173`.

---

## 2. Architecture

### 2.1 Final system (end of phase 5)

```mermaid
flowchart LR
    subgraph Client
        WEB["React SPA<br/>(waiter view + kitchen view)"]
    end

    WEB -- "HTTP / WebSocket" --> GW["Gateway<br/>(YARP)"]

    GW -- "/api/menu" --> MENU["Menu.API"]
    GW -- "/api/orders" --> ORD["Orders.API"]
    GW -- "/api/kitchen + /hubs/kitchen" --> KIT["Kitchen.API<br/>(SignalR hub)"]

    MENU --> MENUDB[("MenuDb")]
    MENU -. "cache (Decorator)" .-> REDIS[("Redis")]
    ORD --> ORDDB[("OrdersDb")]
    KIT --> KITDB[("KitchenDb")]

    subgraph SQL["SQL Server (single instance)"]
        MENUDB
        ORDDB
        KITDB
    end

    MQ{{"RabbitMQ<br/>(MassTransit)"}}

    MENU -- "MenuItemCreated / PriceChanged<br/>(outbox)" --> MQ
    ORD  -- "OrderConfirmed / OrderCancelled<br/>(outbox)" --> MQ
    KIT  -- "OrderPreparationStarted / OrderReady<br/>(outbox)" --> MQ

    MQ -- "menu events" --> ORD
    MQ -- "OrderConfirmed / OrderCancelled" --> KIT
    MQ -- "kitchen events" --> ORD
    MQ -- "OrderReady" --> NOTIF["Notifications.Worker<br/>(simulated email)"]
```

Rules: services never call each other over HTTP and never share a database. The only shared code between services is `Comandas.Contracts` (event shapes) and `Comandas.SharedKernel` (base building blocks — see decision D2).

### 2.2 Clean Architecture inside each API

```mermaid
flowchart TB
    API["API<br/>endpoints, DI composition root,<br/>ProblemDetails"] --> APP
    API --> INFRA
    INFRA["Infrastructure<br/>EF Core, repositories, UoW,<br/>MassTransit, Redis"] --> APP
    APP["Application<br/>commands, queries, handlers,<br/>validators, interfaces"] --> DOM
    DOM["Domain<br/>entities, value objects,<br/>states, strategies, events"]
```

Arrows are compile-time references. Dependencies point **inwards**: the Domain references nothing but the SharedKernel. Infrastructure *implements* interfaces that Application *declares* (Dependency Inversion).

### 2.3 Order lifecycle (State pattern)

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Confirmed : Confirm()
    Created --> Cancelled : Cancel()
    Confirmed --> InPreparation : StartPreparation()
    Confirmed --> Cancelled : Cancel()
    InPreparation --> Ready : MarkReady()
    Ready --> Delivered : Deliver()
    Delivered --> [*]
    Cancelled --> [*]
```

Any other transition throws `DomainException`.

---

## 3. Concept map (where each requirement is practiced)

| Concept | Step(s) |
|---|---|
| Encapsulation (no public setters, rule-enforcing methods) | 1.4–1.9 |
| Inheritance / polymorphism (`MenuItem` → `Dish`, `Combo`) | 1.6, 1.7 |
| Value Objects (`Money`, `Quantity`) | 1.4, 1.5, 1.12 |
| **S**RP — one handler per use case, one configuration per entity | 1.12, 2.6 |
| **O**CP — new discount/state without editing `Order` | 1.9, 2.1–2.4, 4.6 |
| **L**SP — `Dish`/`Combo` interchangeable as `MenuItem`; every `OrderState` honors the same contract | 1.7, 1.9 |
| **I**SP — small interfaces (`IOrderRepository` vs `IUnitOfWork`, read vs write) | 1.11 |
| **D**IP — Application declares interfaces, Infrastructure implements; `TimeProvider` | 1.11, 2.2 |
| State | 1.9 |
| Strategy | 2.1–2.3, 5.2 |
| Factory | 2.4 |
| Composite | 1.7 |
| Observer / Domain Events | 1.10, 2.10, 5.1 |
| Decorator | 2.9 (pipeline), 4.6 (Redis cache) |
| Repository + Unit of Work | 1.11, 1.13 |
| CQRS (MediatR) | 2.6–2.8 |
| Outbox | 4.3, 4.5, 4.7 |
| API Gateway (YARP) | 4.10 |
| EF Core: Fluent API, owned types, inheritance mapping, RowVersion, migrations, AsNoTracking | 1.12–1.14, 2.8 |
| Validation + ProblemDetails | 2.9, 2.11 |
| Docker multi-stage + compose + health checks + Serilog | 3.1–3.6 |
| Messaging (RabbitMQ + MassTransit), eventual consistency | 4.1–4.9 |
| Caching (Redis) | 4.6 |
| Real time (SignalR) | 5.1, 5.5 |
| Tests: unit + Testcontainers integration + architecture | 1.3, 1.4–1.9, 1.15, 2.13, 4.12 |

---

## 4. Phases

### Phase 1 — Orders.API as a well-built monolith

Goal: one service with a complete, well-tested domain and EF Core persistence. In this phase the menu (`MenuItem`, `Dish`, `Combo`) lives inside Orders; it moves to Menu.API in phase 4.

- [x] **1.1 Repository & solution skeleton** — `git init`, `.gitignore`, `.editorconfig`, `Comandas.slnx`, `Directory.Build.props` (net10.0, nullable, implicit usings, warnings as errors), `Directory.Packages.props` (central package management), local `dotnet-ef` tool. Resolve decision D1 (packages/licenses).
  *Concept:* project hygiene, reproducible builds. *Verify:* `dotnet build` succeeds on an empty solution.
- [x] **1.2 Orders projects and references** — create `Orders.Domain`, `Orders.Application`, `Orders.Infrastructure`, `Orders.API`, `Comandas.SharedKernel` and wire references following the dependency rule.
  *Concept:* Clean Architecture, Dependency Rule. *Verify:* `dotnet build`.
- [x] **1.3 Architecture tests** — a test project that fails if, e.g., Domain references EF Core or Application references Infrastructure.
  *Concept:* making architecture rules executable. *Verify:* `dotnet test` green; temporarily adding a forbidden reference turns it red.
- [x] **1.4 SharedKernel + `Money` value object** — `Entity`, `AggregateRoot`, `ValueObject`, `DomainException`, `IDomainEvent`; `Money` (amount + currency, immutable, arithmetic, no negatives, currency mismatch throws) with unit tests.
  *Concept:* Value Object, immutability, value equality, encapsulation. *Verify:* `Money` tests green.
- [x] **1.5 `Quantity` value object** — positive integer with bounds, tests.
  *Concept:* Value Object, primitive obsession avoided. *Verify:* tests green.
- [x] **1.6 `MenuItem` (abstract) and `Dish`** — name, base price, availability, `IsTwoForOneEligible` flag; abstract `GetPrice()`; tests.
  *Concept:* inheritance, polymorphism, encapsulation. *Verify:* tests green.
- [x] **1.7 `Combo` (Composite)** — contains other `MenuItem`s with a quantity (including nested combos); price = sum of component subtotals minus the combo discount % (decided at the step, over fixed or hybrid pricing); `CanBeOrdered` is recursive; guards against cycles, mixed currencies and fewer than 2 units; tests.
  *Concept:* Composite, LSP. *Verify:* tests including a nested-combo case.
- [x] **1.8 `Order` aggregate + `OrderLine`** — create for a table with a fixed currency, add/remove/change quantity of lines (snapshot of item name and unit price; same item at same price merges), subtotal; tests. ("Only editable while `Created`" moved to 1.9, where states exist.)
  *Concept:* aggregate root, invariants, encapsulation (`IReadOnlyCollection`, private setters). *Verify:* tests green.
- [x] **1.9 Order states (State pattern)** — `OrderState` abstract + one internal singleton class per state, each returning the next state (variant chosen over the GoF back-reference one); `Order` persists an `OrderStatus` enum; `Order` delegates `Confirm/StartPreparation/MarkReady/Deliver/Cancel`; invalid transitions throw `DomainException`; lines can only be changed while `Created`; full transition-matrix tests (theory-based).
  *Concept:* State, OCP, LSP. *Verify:* every valid and invalid transition covered.
- [x] **1.10 Domain events** — `Order` raises `OrderCreatedDomainEvent`, `OrderConfirmedDomainEvent`, `OrderPreparationStartedDomainEvent`, `OrderReadyDomainEvent`, `OrderDeliveredDomainEvent`, `OrderCancelledDomainEvent` after each successful transition (collected, not yet dispatched); tests assert they are raised, in order, and never on rejected transitions.
  *Concept:* Observer / Domain Events. *Verify:* tests green.
- [x] **1.11 Application abstractions + use-case services** — `IOrderRepository`, `IMenuItemRepository`, `IUnitOfWork`; simple application services for create order / add item / change state (replaced by CQRS in phase 2).
  *Concept:* DIP, ISP, Repository + Unit of Work (abstraction side). *Verify:* `dotnet build`, architecture tests still green.
- [x] **1.12 EF Core mapping** — `OrdersDbContext`, one `IEntityTypeConfiguration<T>` per entity, `Money` as owned type, state stored as a string, `MenuItem` hierarchy mapping (decision D4), combo children relationship, `RowVersion` on `Order` (shadow property), required shadow foreign keys, backing fields for collections.
  *Concept:* Fluent API, owned types, inheritance mapping, optimistic concurrency, SRP. *Verify:* `dotnet build`.
- [x] **1.13 Repositories + Unit of Work** — implementations; orders loaded tracked with their lines; the read-only menu loaded whole with `AsNoTrackingWithIdentityResolution` so nested combos form a complete tree (real-database tests in 1.16).
  *Concept:* Repository + UoW (implementation side). *Verify:* `dotnet build`.
- [x] **1.14 Migrations, startup migration, seed** — initial migration, apply on startup, seed a sample menu (9 dishes, 3 combos incl. a nested one) through domain factories with EF Core `UseSeeding`/`UseAsyncSeeding` (idempotent). Local SQL Server via `docker run` (compose arrives in phase 3); connection string in User Secrets.
  *Concept:* EF migrations, data seeding. *Verify:* API starts, database and tables exist.
- [x] **1.15 Basic endpoints** — `GET /api/menu`, `POST /api/orders`, `POST /api/orders/{id}/items`, `POST /api/orders/{id}/confirm|cancel|…`, `GET /api/orders/{id}`; Controllers (D3), OpenAPI document generated by .NET + Swagger UI, and a `.http` file with chained requests for manual testing.
  *Concept:* thin API layer, composition root. *Verify:* `.http` requests work end to end.
- [x] **1.16 Persistence integration tests** — Testcontainers SQL Server: round-trip an order with owned `Money`, a combo hierarchy, and a concurrency conflict via `RowVersion`. One assembly-wide container (xUnit assembly fixture), real migrations, write-with-one-context/read-with-another; Ryuk disabled (no extra image), containers labelled `comandas.tests`.
  *Concept:* integration testing, verifying EF mappings against a real database. *Verify:* `dotnet test` green (Docker running).
- [x] **1.17 Phase 1 wrap-up** — full `dotnet test`, write `docs/phase-1.md`.

### Phase 2 — Discounts, CQRS, validation, error handling

- [x] **2.1 Discount Strategy: fixed percentage** — `IDiscountStrategy` (`Description` + `CalculateDiscount(DiscountContext)`; strategies get a read-only context, not the Order), `PercentageDiscount` in (0, 100]; tests.
  *Concept:* Strategy, OCP. *Verify:* tests green.
- [x] **2.2 Happy hour strategy** — daily window [start, end) incl. windows crossing midnight, evaluated in the server's local time when the discount is calculated; uses `TimeProvider` (tested with `FakeTimeProvider`) and composes a `PercentageDiscount`; tests at window edges.
  *Concept:* Strategy, DIP (time as a dependency). *Verify:* tests green.
- [x] **2.3 2-for-1 strategy** — counted per line (floor(quantity / 2) free at the line's price); `OrderLine` snapshots the item's 2-for-1 flag (migration `AddTwoForOneFlagToOrderLines`; line merging now also requires the same flag); tests (odd/even quantities, combos, flag changed after ordering).
  *Concept:* Strategy, polymorphism. *Verify:* tests green.
- [x] **2.4 Discount Factory** — `IDiscountFactory.CreateBestFor(context, request)` builds the candidates (manual percentage, happy hour, 2-for-1) and returns the one that saves the most (D6), or the `NoDiscount` Null Object; settings come in as a plain `DiscountPolicy` record; tests.
  *Concept:* Factory, SRP (selection separated from calculation). *Verify:* tests green.
- [x] **2.5 Discounts in the `Order` aggregate** — `order.ApplyDiscount(strategy)` stores an `AppliedDiscount` snapshot (description + amount; the order guards currency and amount ≤ subtotal); total = subtotal − discount; allowed only while lines are editable (Created); any line change clears the discount, which must be applied again; persisted as an optional nested owned type (migration `AddDiscountToOrders`).
  *Concept:* aggregate consistency, owned types. *Verify:* domain + integration tests green.
- [x] **2.6 MediatR + first command** — MediatR 12.5.0 registered by assembly scan; `CreateOrderCommand` + `CreateOrderCommandHandler` (feature folder `Orders/Commands/CreateOrder`) replace `OrderApplicationService.CreateOrderAsync`; the controller sends it through `ISender` (HTTP request and command stay separate types).
  *Concept:* CQRS (command side), SRP, Mediator. *Verify:* endpoint still works; handler unit test.
- [x] **2.7 Remaining commands** — one command + handler per intention: `AddOrderItem`, `ChangeOrderLineQuantity`, `RemoveOrderLine`, `ApplyOrderDiscount` (Factory + aggregate; new endpoint `POST /api/orders/{id}/discount`) and one per transition (`ConfirmOrder`, `StartOrderPreparation`, `MarkOrderReady`, `DeliverOrder`, `CancelOrder`). Shared "load or not found, act, save" script in an `OrderCommandHandler<TCommand>` base (Template Method). `DiscountOptions` ("Discounts" section) validated at startup with `ValidateOnStart`, reusing the domain rules.
  *Concept:* CQRS, Template Method, Options validation (fail fast). *Verify:* handler tests green.
- [x] **2.8 Queries** — `GetOrderByIdQuery`, `GetOrdersQuery` (optional filters by table and status, `GET /api/orders?tableNumber=&status=`), `GetMenuQuery`; `OrderReadService` reads with `AsNoTracking` and projects to DTOs in SQL (D5); the application services are gone, every endpoint goes through MediatR.
  *Concept:* CQRS (query side), EF read performance. *Verify:* tests green.
- [x] **2.9 Validation pipeline** — FluentValidation 12.2.0 validators for the commands and queries that carry input (`CreateOrder`, `AddOrderItem`, `ChangeOrderLineQuantity`, `ApplyOrderDiscount`, `GetOrders`); limits taken from the domain constants (the domain still enforces them); `ValidationBehavior<TRequest,TResponse>` runs every validator and throws one `ValidationException` with all errors before the handler runs.
  *Concept:* pipeline behaviors as Decorator, SRP. *Verify:* invalid command rejected before reaching handler.
- [x] **2.10 Domain event dispatching** — `EfUnitOfWork` saves, then collects the events of every tracked `IHasDomainEvents` aggregate, clears them and dispatches them (only after a successful save; nothing on failure). Domain stays MediatR-free: `MediatRDomainEventDispatcher` wraps each event in a generic `DomainEventNotification<TEvent>`. Sample handler `LogOrderLifecycleHandler` (LoggerMessage source generator). Known limit until the phase 4 Outbox: a crash between save and dispatch loses the reaction.
  *Concept:* Observer, decoupled side effects. *Verify:* test asserts the handler runs.
- [x] **2.11 Global error handling** — `ProblemDetailsExceptionHandler` (`IExceptionHandler`) → RFC 9457 ProblemDetails: validation → 400 with errors by camelCase field, not found → 404, `DomainException` → **409** (decided 2026-12-01: the remaining domain errors conflict with the order's current state), concurrency → 409 (Infrastructure translates EF's exception into `ConcurrencyConflictException`), anything else → 500 logged, without internals. `UseStatusCodePages` gives empty 404s a ProblemDetails body too. New `tests/Orders.API.Tests` (handler unit tests).
  *Concept:* cross-cutting concerns, consistent API contract. *Verify:* integration tests per error type.
- [x] **2.12 API integration tests** — `WebApplicationFactory<Program>` (environment "Testing", pointed at the Testcontainers SQL Server, one app per test class): happy path Created → Delivered with discount, filtered list, invalid transition (409), validation (400 with every field), unknown order (404), concurrency conflict (409, made deterministic with an interfering repository). Gap from 1.16 closed: `OrdersDbContext` marks an `Order` as modified when only its lines change, so the root's RowVersion checks and versions the whole aggregate (tests written red first; mutation-checked).
  *Concept:* end-to-end testing at the HTTP boundary. *Verify:* `dotnet test` green.
- [x] **2.13 Phase 2 wrap-up** — `dotnet test` (329 passing, 0 warnings), `docs/phase-2.md`.

### Phase 3 — Docker, health checks, Serilog

- [x] **3.1 Serilog** — Serilog.AspNetCore 10.0.0: text bootstrap logger for startup failures; the app builds its own logger from the "Serilog" section (`preserveStaticLogger`, so several API hosts can share one test process); one request-log event per request (final status code); `ServiceName` property from configuration; correlation via the W3C TraceId (same as ProblemDetails `traceId`); console format from `LogFormat`: `Json` (rendered CLEF) by default, `Text` in Development.
  *Concept:* structured logging, observability. *Verify:* logs show structured properties.
- [x] **3.2 Health checks** — `/health/live` runs no checks (a DB outage must not trigger restarts); `/health/ready` runs the readiness-tagged `SqlServerReadinessCheck` (`SELECT 1` with its own 5 s connect timeout: cancelling a health check does not abort a SQL connect, found live). Healthy probes are kept out of the request log (Verbose), unhealthy ones logged as warnings. Test stops a dedicated SQL Server container: ready 200 → 503 within the deadline, live stays 200 (mutation-checked).
  *Concept:* liveness vs readiness. *Verify:* endpoints respond; ready fails when DB is down.
- [x] **3.3 Resilient startup migration** — Polly.Core 8.9.1 pipeline around `MigrateAsync`: timeout (`Database:StartupTimeout`, 90 s) wrapping an exponential retry with jitter (1 s → 10 s), one warning per attempt with the SQL Server reason, a clear error when time runs out. Retries any failure CAUSED by a `SqlException`: EF wraps transient ones in `InvalidOperationException`, which crashed the API in the first live run (regression test simulates Docker's "port open, server not ready" reset). Tests: API started before its database, database that never appears (both mutation-checked).
  *Concept:* resilience in distributed startup. *Verify:* API survives starting before the DB.
- [x] **3.4 Multi-stage Dockerfile for Orders.API** — `src/Services/Orders/Orders.API/Dockerfile` (context: repo root): SDK stage restores from the project files first (cached layer), publishes for `$TARGETARCH` only and English resources only (app layer 86.5 → 53.2 MB); final stage `aspnet:10.0-noble-chiseled-extra` (D8), user 1654, port 8080. Image ≈ 91 MB compressed. `.dockerignore` keeps tests, docs, build output and local secrets out of the context. Verified: container migrates, serves the API and logs JSON against the local SQL Server.
  *Concept:* multi-stage builds, layer caching, small images. *Verify:* `docker build` succeeds; image size noted.
- [x] **3.5 docker-compose** — `docker-compose.yml`: `sqlserver` (healthcheck with a real `SELECT 1` via sqlcmd, named volume, port from `.env`) and `orders-api` (profile `app`, `depends_on: service_healthy`, connection string and `TZ` from `.env`, `restart: unless-stopped`). `.env.example` committed, `.env` git-ignored. `.gitattributes` keeps Dockerfile/compose/sh files LF. Verified: infra-only start (healthy in 13 s), `dotnet run` on the host against it, whole system ready, and TZ proven (same order gets happy hour with `Europe/Madrid`, none with UTC). The phase-1 manual SQL container is replaced (stopped, not deleted).
  *Concept:* container orchestration, 12-factor config. *Verify:* `docker compose up` → API healthy; infra-only command starts only infra.
- [x] **3.6 Smoke test in containers** — `scripts/smoke-test.ps1`: waits for `/health/ready`, then menu → create (201) → add item → discount (totals consistent) → confirm → start → ready → deliver, plus an invalid transition (409 ProblemDetails); exit code 1 on the first failure (also checked). Passed against `docker compose --profile app up`.
  *Verify:* order created and confirmed through Docker.
- [x] **3.7 Phase 3 wrap-up** — `dotnet test` (336 passing, 0 warnings), `docker compose --profile app up -d --build` from scratch + smoke test (12 s), `docs/phase-3.md`.

### Phase 4 — Microservices

- [x] **4.1 `Comandas.Contracts`** — dependency-free project with sealed records of primitives: `OrderConfirmed` (+ `OrderConfirmedLine`: what the kitchen needs), `OrderCancelled`, `OrderPreparationStarted`, `OrderReady`, `MenuItemCreated` (full snapshot), `MenuItemPriceChanged` (also for affected combos), `MenuItemRemoved`; each carries a timestamp (out-of-order handling). Architecture tests: no references but the runtime, all sealed records, no `DomainEvent` suffix.
  *Concept:* domain events vs integration events, contract-first messaging. *Verify:* `dotnet build`.
- [x] **4.2 RabbitMQ + MassTransit in Orders** — MassTransit.RabbitMQ 8.5.12 (D1). Application port `IIntegrationEventPublisher` (adapter over `IPublishEndpoint` in Infrastructure); `PublishOrderConfirmedHandler` maps the domain event to `OrderConfirmed` (lines read after the save). Bus health check kept out of readiness. Compose: `rabbitmq:4-management` (own user, password in `.env` / User Secrets). Tests use the MassTransit test harness. Verified: the message lands in a queue bound to the `OrderConfirmed` exchange.
  *Concept:* asynchronous messaging, publish/subscribe. *Verify:* message visible in RabbitMQ UI.
- [x] **4.3 Outbox in Orders** — MassTransit EF Core bus outbox (D9): `OutboxMessage`/`OutboxState`/`InboxState` tables (migration `AddMassTransitOutbox`), delivery service polling every second. Domain events are now dispatched in two phases: BEFORE commit (`BeforeCommitDomainEventNotification`: writing integration events to the Outbox, atomic with the change) and AFTER commit (side effects). `OrderConfirmedDomainEvent` carries the confirmed items (the order is not in the database yet before the commit). Tests: rolled-back confirmation never delivers its message; delivered message reaches a probe subscriber. Verified live: broker stopped → message waits in the Outbox → delivered when RabbitMQ is back.
  *Concept:* Outbox, atomicity without distributed transactions. *Verify:* test: broker down → message delivered once it is back.
- [x] **4.4 Menu.API service** — four layers under `src/Services/Menu`: `Menu.Domain` (Composite moved from Orders, with its own `Quantity`), CQRS commands `CreateDish`, `CreateCombo`, `ChangeDishPrice` (combos follow, rejected for combos), `RemoveMenuItem` (rejected while part of a combo) + `GetMenu`, validators; own `MenuDb` (migration `InitialCreate`, seeded), same hosting setup as Orders (Serilog, ProblemDetails, health, resilient migration — copied, see note in step 4.13); Dockerfile and compose service `menu-api` (port 5103). Tests: `Menu.Domain.Tests` (47), `Menu.IntegrationTests` (7, HTTP + Testcontainers), architecture rules incl. "no service references another".
  *Concept:* bounded contexts, database per service. *Verify:* Menu tests green; service runs in compose.
- [x] **4.5 Menu events → Orders local catalog** — Menu publishes `MenuItemCreated` / `MenuItemPriceChanged` (the dish AND every combo whose calculated price changed) / `MenuItemRemoved` through its own Outbox (migration `AddMassTransitOutbox`, handlers publish before the save); the sample menu is seeded as a startup step that also announces every item. Orders drops its menu model: `CatalogItem` (local, read-only copy; newer-wins by `OccurredAt`), `ICatalogRepository`, migration `ReplaceMenuWithCatalog`, `GET /api/menu` removed. Consumers (Infrastructure) translate messages into Application commands (`SyncCatalogItem` upsert, `ChangeCatalogItemPrice`, `RemoveCatalogItem`), with the EF Inbox discarding redelivered messages and per-service queue names (`orders-…`). Smoke test retries while the catalog catches up (eventual consistency). Verified in compose: 12 seeded items synced; a dish created in Menu was orderable in Orders ~0.2 s later.
  *Concept:* data ownership, eventual consistency, idempotent consumers. *Verify:* creating a dish in Menu makes it orderable in Orders.
- [x] **4.6 Redis cache Decorator** — in Menu: `CachedMenuReadService` decorates the EF reader behind the new `IMenuReadService` (cache-aside over `IDistributedCache`, key `menu:v1`, TTL 10 min, JSON DTOs) and `CacheInvalidatingUnitOfWork` decorates the Unit of Work (removes the key after every save). Deviation from the original wording: the READ MODEL (DTOs) is cached, not the repository — the repository returns tracked domain objects used for writes, which do not belong in a cache. Cache failures fall back to the database. Registered by hand (D10). Compose: `redis:7.2-alpine` (last BSD line). Verified: miss → hit, TTL 599 s, key removed on a price change and the new price served.
  *Concept:* Decorator, OCP, caching. *Verify:* second read served from Redis (log/test).
- [x] **4.7 Kitchen.API service** — four layers under `src/Services/Kitchen`: `KitchenTicket` aggregate (Pending → InPreparation → Ready, with times; `TicketItem` value objects), one ticket per order (unique index on `OrderId`). `OrderConfirmedConsumer` (queue `kitchen-order-confirmed`, EF Inbox) → `CreateTicketForOrder` (idempotent); `POST /api/kitchen/tickets/{id}/start` and `/ready` publish `OrderPreparationStarted` / `OrderReady` through the Outbox; `GET /api/kitchen/tickets?status=` (no tracking, projected). Own `KitchenDb`, Dockerfile, compose `kitchen-api` (port 5104). Tests: domain (7), integration (5: ticket opened, duplicates → one ticket, events announced, 409, 404); architecture rules now cover the three services. Verified in compose: ticket created ~0.7 s after confirming in Orders.
  *Concept:* bounded context, consumer, outbox. *Verify:* confirming an order creates a ticket.
- [x] **4.8 Orders reacts to kitchen events** — `OrderPreparationStartedConsumer` / `OrderReadyConsumer` (queues `orders-order-…`) → `RecordKitchenStarted` / `RecordKitchenReady` commands (Template Method base) → `Order.RecordKitchenStarted()` / `RecordKitchenReady()`: the kitchen reports FACTS, so recording them is idempotent in the domain (already there or past it, or cancelled → ignored, no event) and a "ready" that overtakes its "started" catches up through both transitions; news about a never-confirmed order is a `DomainException`. The Inbox only catches same-MessageId duplicates; this rule covers re-publishes and out-of-order delivery. Consumer endpoints now retry (100 ms → 2 s, outside the outbox, `DomainException` not retried) so two reports colliding on the RowVersion succeed on retry. The manual HTTP endpoints stay. Tests: domain (13), integration (2: full flow, ready-before-started + repeats). Verified in compose: kitchen start/ready moved a real order to InPreparation / Ready.
  *Concept:* choreography, eventual consistency. *Verify:* full flow updates order state.
- [x] **4.9 Cancellation flow** — Orders publishes `OrderCancelled` through the Outbox (`PublishOrderCancelledHandler`, before commit, for every cancellation: Orders does not track who cares). Kitchen's `OrderCancelledConsumer` (queue `kitchen-order-cancelled`) → `CancelTicketForOrder`, a compensating action with only final outcomes: no ticket → nothing to undo; already cancelled → ignored (idempotent); Ready → warning logged, ticket kept (the food exists; people decide); Pending / InPreparation → `KitchenTicket.Cancel()` → new status `Cancelled` + `CancelledAt` (migration `AddTicketCancellation`); a cancelled ticket cannot be started (409). Known limit: if `OrderCancelled` overtook `OrderConfirmed` (separate queues) the ticket would still be created; unlikely (two transactions apart) and left documented, not solved. Tests: domain (5), Kitchen integration (3), Orders publishes `OrderCancelled` (1). Verified in compose: cancelling a confirmed order turned its Pending ticket into Cancelled.
  *Concept:* compensating behavior. *Verify:* test.
- [x] **4.10 YARP Gateway** — `src/Gateway/Comandas.Gateway` (Yarp.ReverseProxy 2.3.0, MIT): routes `/api/menu/{**rest}`, `/api/orders/{**rest}`, `/api/kitchen/{**rest}` and their clusters are configuration (`ReverseProxy` in appsettings.json; compose overrides only the addresses with `ReverseProxy__Clusters__…`); `/health/live` and `/health/ready` (no dependencies of its own). No reference to any `Comandas.*`/service assembly (architecture test). Dockerfile (same base image as the services), compose service `gateway` on port 5000. WebSockets need no extra configuration in YARP (step 5.1 will route the hub). Tests: `Comandas.Gateway.Tests` (10) — the real gateway forwarding to stand-in Kestrel services: each prefix to its owner with path, query and method intact; unknown paths (incl. `/api/menus`) → 404. Verified in compose: the whole smoke test passes through port 5000.
  *Concept:* API Gateway, single entry point. *Verify:* all endpoints reachable through port 5000.
- [x] **4.11 Compose for all services** — every container now has a health check. The runtime image has no shell or curl (D8), so the app's own executable is the probe: `dotnet X.API.dll --health-probe /health/ready` (new `Comandas.ServiceDefaults` building block, `HealthProbe`: answers before any host is built, exits 0/1; architecture rule: it knows nothing about the business). APIs report READY (their database answers), the gateway LIVE; the gateway starts only when the three APIs are healthy (`depends_on: service_healthy`), so its first request never hits a 502. One SQL Server, one database per service (OrdersDb, MenuDb, KitchenDb). The smoke test now goes through the gateway by default. Note: plain compose does not restart an unhealthy container; the status gates startup order and shows in `docker compose ps`. Found while verifying: a probe path without a leading `/` (Git Bash rewrites `/health/ready` into a Windows path) crashed with a `UriFormatException` → validated, regression test. Tests: `Comandas.ServiceDefaults.Tests` (8). Verified: `docker compose --profile app up -d --build --wait` → 7/7 healthy in ~50 s; SQL Server stopped → ready probe 1, live probe 0, APIs unhealthy after the retries; SQL back → healthy; smoke test passes.
  *Verify:* `docker compose up` → everything healthy.
- [x] **4.12 Messaging tests** — messaging is now tested in three layers. (1) Translation: each consumer alone on the in-memory harness with MediatR replaced by a `RecordingSender` — no database, "this message becomes this command" (Orders 5, Kitchen 2). (2) Failure policy (Orders, `MessageRetryTests`, attempts counted by a test-only MediatR behavior): a `DomainException` is tried once and faults; other failures are tried 5 times (1 + 4 retries) and then fault; a mutation (removing `Ignore<DomainException>`) makes it fail. (3) End to end with Testcontainers persistence (already there: Orders, Menu, Kitchen). Gap found and fixed: Kitchen had no retry policy, so the same order confirmed concurrently through re-published copies hit the unique index and FAULTED although its ticket existed (test written first, seen failing) → same retry policy as Orders.
  *Concept:* testing asynchronous systems. *Verify:* `dotnet test` green.
- [x] **4.13 Phase 4 wrap-up** — the hosting setup that was copied in three APIs is extracted (decision taken: extract, the recommended option): `Comandas.ServiceDefaults` (Serilog setup, `MapDefaultHealthEndpoints`, `HealthCheckTags`, the probe) and `Comandas.ServiceDefaults.SqlServer` (`AddSqlServerReadinessCheck<TContext>`, `MigrateDatabaseAsync<TContext>` with Polly, `DatabaseStartupOptions`), generic over the DbContext and composed in each API (the composition root), so Infrastructure keeps only adapters and drops Polly; split in two so the gateway, which now logs the same way, does not carry EF Core. The ProblemDetails handler stays per service (each maps its own exceptions). Architecture rules: ServiceDefaults knows no business code; only the APIs use it. `dotnet test`: 481 passing, 0 warnings. `docker compose --profile app up -d --build --wait`: 7/7 healthy; smoke test and kitchen flow pass through the gateway; the same W3C TraceId appears in the gateway's and Orders' logs. [docs/phase-4.md](docs/phase-4.md).

### Phase 5 — Real time, notifications, frontend

- [x] **5.1 SignalR in Kitchen** — strongly typed `KitchenHub : Hub<IKitchenBoardClient>` at `/hubs/kitchen` (clients only listen; they act through the HTTP API). Application port `IKitchenBoardNotifier`, called by the four ticket handlers AFTER the commit; the API adapter `SignalRKitchenBoardNotifier` reads the ticket (`GetTicketAsync`, same projection as the list) and pushes `TicketChanged(TicketDto)` to every screen; a failed push is logged, never fails the change. Gateway route `/hubs/kitchen/{**rest}` (YARP forwards WebSockets as is). One instance needs no backplane (Redis backplane noted for scale-out). Tests: SignalR .NET client against the in-memory server (long polling): created → InPreparation → Ready pushed, cancellation pushed (2); gateway forwards the negotiate request (1). Verified in compose: a raw WebSocket client through port 5000 received `TicketChanged` (table 55, Pending) ~1 s after an order was confirmed in Orders.
  *Concept:* Observer over the network, real-time push. *Verify:* a test client receives a message on order confirmation.
- [x] **5.2 Notifications.Worker** — `src/Services/Notifications/Notifications.Worker`, ONE project (no business rules and no database: four layers would be empty — the recommended option). `OrderReadyConsumer` (queue `notifications-order-ready`) builds a `Notification` for the floor staff; `INotificationSender` (Strategy + DIP) with `LoggingEmailSender` (the "email" is a structured log line). Exponential retries (1 s … 16 s, 5 retries) then the error queue; no Inbox (no database), so a duplicate sends the notice twice — acceptable here, documented. Hosted as a minimal web app only for `/health/*` and the probe; its readiness is the bus connection. Dockerfile, compose `notifications-worker` (no published port). Found running it for real: with RabbitMQ down MassTransit reports Degraded, which ASP.NET answers with 200, so the worker looked ready → `/health/ready` (ServiceDefaults) now returns 503 for anything short of Healthy (regression tests). Tests: `Notifications.Tests` (3: notice content, two failures then delivered once, always failing → 6 attempts and a Fault), health endpoints (4), architecture rules include the new service. Verified in compose: kitchen "ready" → log `Email to floor@…: Table 44: order ready`; broker stopped → worker not ready (exit 1), Orders still ready; broker back → ready.
  *Concept:* background workers, Strategy/DIP for senders. *Verify:* log line appears when an order is Ready.
- [x] **5.3 React app scaffold** — `src/Web/comandas-web`: Vite 8 + React 19 + TypeScript (`strict` turned on: the template left it off), react-router 7 (`/`, `/waiter`, `/kitchen`, 404), oxlint. Typed contracts written by hand in `api/types.ts` (mirroring the C# DTOs; generating them from OpenAPI is the next step if they grow); `api/http.ts` is the one place that talks HTTP and turns failures into an `ApiError` carrying the ProblemDetails; `api/client.ts` has one function per endpoint, grouped by service. Relative URLs only: Vite proxies `/api` and `/hubs` (WebSockets) to the gateway, so one origin and no CORS. `.dockerignore` now skips `node_modules` and `dist` (the .NET images build from the repository root). Verified: `npm run build` and `npm run lint` clean; in the browser the home page reports "Connected: 13 items on the menu" through proxy → gateway → Menu; routes and 404 work, no console errors.
  *Concept:* SPA structure, typed contracts. *Verify:* `npm run build`, app loads.
- [x] **5.4 Waiter view** — `pages/WaiterPage` (smart: state, API calls, re-reads the order after every action so the screen shows the server's truth) with presentational `waiter/MenuList` and `waiter/OrderPanel`. Pick a table (resumes its open order, else creates one), add items, ± quantity (removes at 0), manual % + "apply best discount" (the server's numbers, nothing recalculated in the UI), confirm, deliver, cancel; only the actions valid for the status are offered; rejected actions show the ProblemDetails reason; the status is polled every 3 s while the kitchen works (the waiter has no hub; the kitchen board uses SignalR in 5.5). Verified in the browser against compose: table 31, 2× Soda + Brownie → server applied "2-for-1" (−2.50, total 8.00) → confirmed → kitchen start/ready via the gateway moved the pill to "In preparation" then "Ready at the pass" with no reload → delivered.
  *Verify:* full order created from the UI.
- [x] **5.5 Kitchen view** — `useKitchenBoard` (hook): loads the tickets over HTTP, subscribes to the hub (`@microsoft/signalr` 11, automatic reconnect) and inserts or replaces each pushed `TicketChanged` by id; after a reconnection it reloads the list (pushes sent while disconnected are not replayed). `KitchenPage`: three columns (To cook, Cooking, Ready; cancelled tickets are not shown), a connection indicator, Start / Mark ready through the HTTP API with no local update (the push comes back, like for every screen). Verified in the browser against compose: a ticket for an order confirmed through the API appeared without reload, moved to Cooking and Ready with the buttons, and the order ended `Ready` in Orders. Dev-only noise: React StrictMode mounts twice, so the first hub connection logs "stopped during negotiation".
  *Verify:* ticket appears without refresh; state changes reach the waiter view.
- [x] **5.6 Dockerize the frontend** — `src/Web/comandas-web/Dockerfile`: Node 22 builds (`npm ci` cached on the lock file), `nginxinc/nginx-unprivileged:1.29-alpine` serves (non-root uid 101, port 8080, 82 MB). `nginx.conf.template` (filled with `GATEWAY_URL` at start-up): static files with the SPA fallback for React Router paths, `/api/` and `/hubs/` forwarded to the gateway (WebSocket upgrade, 1 h read timeout), hashed assets cached for a year, `/healthz`. Compose service `web` (profile app, port 3000, healthy gateway first, wget healthcheck). Verified: `/`, `/kitchen`, `/api/menu`, the hub negotiate and `/healthz` all 200 on port 3000; `docker compose --profile app up -d --build --wait` brings everything up healthy.
  *Verify:* whole system runs with one `docker compose up`.
- [x] **5.7 End-to-end walkthrough** — done twice, all in containers and through the frontend's own address (nginx, port 3000). By hand in the browser with two tabs: the kitchen tab was "Live" over the nginx WebSocket; the waiter took table 88 (burger + 2 beers, server-applied 2-for-1, total 12.70) and confirmed; the ticket appeared in the kitchen tab by itself and moved To cook → Cooking → Ready with the buttons; the waiter tab went to "Ready at the pass" without reload and was delivered; the worker logged `Email to floor@comandas.example: Table 88: order ready`. Repeatable: `scripts/walkthrough.ps1` (13 checks, waits for each event instead of sleeping, reads the worker's log; exit 1 on failure) passes.
- [x] **5.8 Final README** — `README.md` (there was none): what the system does, three Mermaid diagrams (services and events, Clean Architecture layers, the order state machine), how to run it (compose, the app on port 3000, smoke test, walkthrough, tests), a table linking each pattern and principle to the file where it lives (every link checked to exist), the decisions pointer and the layout.
- [x] **5.9 Phase 5 wrap-up** — `dotnet test`: 506 passing, 0 warnings; frontend `npm run build` and `npm run lint` clean; `docker compose --profile app up -d --build --wait` from scratch: 9/9 healthy, `smoke-test.ps1` and `walkthrough.ps1` pass. [docs/phase-5.md](docs/phase-5.md) (notes the honest gap: the frontend has no automated tests, only browser and walkthrough verification).

---

## 5. Design decisions to settle along the way

At each step below I will present the options with pros and cons and you choose. The "lean" column is only my initial inclination.

| # | Decision | When | Options | Lean |
|---|---|---|---|---|
| D1 | Package licensing. MediatR (v13+), FluentAssertions (v8+) and MassTransit (v9+) moved to commercial licenses with free tiers/conditions. | 1.1 | Latest versions under their free/non-commercial terms · last open-source versions · hand-rolled mediator | ✅ **Decided (2026-11-26):** AwesomeAssertions (Apache 2.0 fork, same API as FluentAssertions) · MediatR 12.5.0 (last Apache 2.0) · MassTransit 8.x (Apache 2.0; official maintenance ends after 2026 — revisit at 4.2) |
| D2 | Shared base classes | 1.4 | `Comandas.SharedKernel` project · copy small base classes into each service | ✅ **Decided:** SharedKernel. Value Objects use an explicit `ValueObject` base class (`GetEqualityComponents`), not C# records. `Money` lives in the SharedKernel because Menu and Orders both need it. |
| D3 | API style | 1.15 | Minimal APIs (endpoint groups) · Controllers | ✅ **Decided:** Controllers (`[ApiController]`, one per resource). API docs UI: Swagger UI over the .NET-generated OpenAPI document |
| D4 | `MenuItem` inheritance mapping | 1.12 | TPH · TPT · TPC | ✅ **Decided:** TPH (one `MenuItems` table, `Kind` discriminator; dish/combo-only columns are NULL for the other type) |
| D5 | Query side data access | 2.8 | Queries use `DbContext` directly (via a read interface) · go through repositories | ✅ **Decided (2026-12-01):** read interface declared in Application (`IOrderReadService` → DTOs), implemented in Infrastructure with `AsNoTracking` + projections; Application stays free of EF Core. Exception: the menu query reads through `IMenuItemRepository` (already no-tracking) because combo prices are calculated by the domain (Composite) |
| D6 | Discount stacking | 2.4 | One discount per order (best wins) · stack in a defined order | ✅ **Decided:** best single discount wins (not combinable); ties go to the manual request |
| D7 | Infra-only startup | 3.5 | `docker compose up sqlserver rabbitmq redis` · compose profiles · separate infra file | ✅ **Decided (2026-12-01):** profiles — .NET services carry `profiles: [app]`; `docker compose up -d` starts only infrastructure, `docker compose --profile app up -d --build` the whole system |
| D8 | Runtime base image | 3.4 | `aspnet` (Debian) · `aspnet` chiseled/noble | ✅ **Decided (2026-12-01):** `aspnet:10.0-noble-chiseled-extra` — no shell or package manager, non-root by default; "-extra" adds ICU (SqlClient) and tzdata (TZ for happy hour). Cost: no `docker exec` shell and no curl for container healthchecks |
| D9 | Outbox implementation | 4.3 | MassTransit EF Core transactional outbox · hand-rolled outbox table + background publisher | ✅ **Decided (2026-12-01):** MassTransit EF Core bus outbox (production-grade, includes the Inbox for idempotent consumers); the "write before commit" phase is explicit in our Unit of Work so the mechanism stays visible |
| D10 | Decorator registration | 4.6 | Manual factory registration · Scrutor `Decorate<>()` | ✅ **Decided (2026-12-01):** manual factory registration (`AddScoped<IMenuReadService>(provider => new CachedMenuReadService(inner, ...))`), so the wrapping is explicit; Scrutor stays an option if decorators multiply |
| D11 | Entity identifiers | 1.6 | `Guid` v7 generated by the domain · strongly-typed IDs (`MenuItemId`…) · database `int IDENTITY` | ✅ **Decided:** plain `Guid` created in the domain with `Guid.CreateVersion7()` (the Id exists before saving, so events can carry it) |
