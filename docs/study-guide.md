# Comandas — study guide

A detailed tour of what the system is, what each service does, the important classes and methods, and which OOP,
design-pattern, architecture and microservices concepts each part practices. It complements the [README](../README.md)
(overview and run instructions) and the per-phase notes in this folder (what was learned, step by step).

Contents: 1 The system · 2 Foundations (SharedKernel, Contracts, ServiceDefaults) · 3 Orders · 4 Menu · 5 Kitchen ·
6 Notifications · 7 Gateway · 8 Frontend · 9 How a request travels · 10 Concept index · 11 Tests

---

## 1. The system in one page

A restaurant takes orders per table. A waiter builds an order from the menu, the order is confirmed and sent to the
kitchen, the kitchen cooks it, and the floor staff are told when it is ready. It is split into services that each own
one **bounded context** and one database, and never call each other: they publish **facts** (integration events)
through RabbitMQ.

| Service | Owns | Database | Port |
|---|---|---|---|
| **Menu** | the dishes and combos, their prices and availability | MenuDb (+ Redis cache) | 5103 |
| **Orders** | the order lifecycle, lines, discounts, totals; a local read-only copy of the menu | OrdersDb | 5102 |
| **Kitchen** | tickets: what to cook for which table, and how far it is | KitchenDb (+ SignalR hub) | 5104 |
| **Notifications** | telling the floor staff that food is ready | none | 5105 (health only) |
| **Gateway** | one entry point that forwards to the services | none | 5000 |
| **Web** | the waiter and kitchen screens | none | 3000 |

Each business service (Orders, Menu, Kitchen) has four projects: `Domain`, `Application`, `Infrastructure`, `API`.

---

## 2. Foundations (shared building blocks)

### 2.1 `Comandas.SharedKernel` — domain base types

Only what several domains genuinely share. It has no business meaning of its own.

| Type | What it is | Why |
|---|---|---|
| `Entity<TId>` | identity-based equality: two entities are equal if they have the same id and type | an order is "the same order" after a change |
| `AggregateRoot<TId>` | an entity that collects **domain events** (`Raise`, `DomainEvents`, `ClearDomainEvents`) | the root announces what happened; others react |
| `ValueObject` | equality by **value**: subclasses list their `GetEqualityComponents()` | `Money(5, EUR)` equals any other `Money(5, EUR)` |
| `Money` | amount + ISO currency; `Of`, `Zero`, `+`, `-`, `*`; refuses mixing currencies and negative amounts | money is never a bare `decimal` |
| `IDomainEvent`, `IHasDomainEvents` | marker and the "has events" contract | lets infrastructure collect events without knowing the aggregate |
| `DomainException` | a business rule was broken | the API turns it into HTTP 409 |

**Concepts:** encapsulation, immutability, Value Object, Aggregate Root, identity vs value equality.

### 2.2 `Comandas.Contracts` — the public messages

Sealed `record`s of primitives, no behavior, no references. This is the only thing services share.

| Event | Published by | Consumed by | Meaning |
|---|---|---|---|
| `MenuItemCreated` (full snapshot), `MenuItemPriceChanged`, `MenuItemRemoved` | Menu | Orders | keep the local catalog in sync |
| `OrderConfirmed` (+ `OrderConfirmedLine`) | Orders | Kitchen | open a ticket: items and quantities, **no prices** |
| `OrderCancelled` | Orders | Kitchen | void the ticket |
| `OrderPreparationStarted`, `OrderReady` | Kitchen | Orders (`OrderReady` also Notifications) | the kitchen's progress |

Every event carries a timestamp (to ignore stale ones). Naming: integration events have no `DomainEvent` suffix, domain
events do. Changing a contract is changing a public API: add optional members, never rename or remove.

**Concepts:** contract-first messaging, domain event vs integration event, decoupling by a public schema.

### 2.3 `Comandas.ServiceDefaults` (+ `.SqlServer`) — hosting plumbing

Technical code that was identical in every executable, extracted (it knows nothing about the business):

| Piece | What it does |
|---|---|
| `LoggingSetup` | Serilog: a bootstrap logger so startup failures are logged, JSON in containers and text in Development (`LogFormat`), one summary event per request, W3C TraceId on every event |
| `MapDefaultHealthEndpoints` | `/health/live` (process alive, runs no checks) and `/health/ready` (runs readiness checks; anything but Healthy is 503) |
| `HealthProbe` | `dotnet X.dll --health-probe` calls the app's own endpoint and exits 0/1, because the chiseled image has no shell or curl |
| `StartupMigration.MigrateDatabaseAsync<TContext>` | applies EF migrations at startup, retrying with Polly (exponential backoff + jitter, bounded by a timeout) while SQL Server is not ready |
| `SqlServerReadinessCheck<TContext>` | `SELECT 1` with its own 5 s connect timeout |

**Concepts:** liveness vs readiness, resilience (retry, backoff, jitter, timeout), structured logging and correlation,
12-factor configuration.

---

## 3. Orders service

### 3.1 Domain (`Orders.Domain`)

**`Order` (aggregate root)** — the only way to change an order and its lines. Rules live here, in one place.

| Member | Behavior |
|---|---|
| `Create(tableNumber, currency)` | validates table 1–999 and the currency; raises `OrderCreatedDomainEvent` |
| `AddItem(CatalogItem, Quantity)` | only while `Created`; refuses unavailable items and a different currency; **merges** into an existing line only if item, price and 2×1 flag all match; clears any discount |
| `ChangeLineQuantity`, `RemoveLine` | only while `Created`; clear the discount |
| `ApplyDiscount(IDiscountStrategy)` | only while `Created`; stores a **snapshot** (`AppliedDiscount`); refuses a different currency or a discount larger than the subtotal |
| `Confirm()` | needs at least one line; raises `OrderConfirmedDomainEvent` carrying the items |
| `StartPreparation()`, `MarkReady()`, `Deliver()`, `Cancel()` | transitions through the state objects; each raises its domain event |
| `RecordKitchenStarted()`, `RecordKitchenReady()` | the kitchen reports **facts**, so they are **idempotent**: already there or past it, or cancelled → ignored; "ready" before "started" catches up through both transitions; news about a never-confirmed order is a `DomainException` |
| `Subtotal`, `Discount`, `Total` | calculated: total = subtotal − discount |

**State pattern** — `OrderState` (abstract) with one subclass per status (`CreatedState`, `ConfirmedState`,
`InPreparationState`, `ReadyState`, `DeliveredState`, `CancelledState`). Each overrides only the transitions it allows;
everything else throws `DomainException("Cannot … an order that is …")`. `CanEditLines` is true only in `Created`.
`Order` delegates (`State.Confirm()`) instead of having `if/switch` on the status. Adding a status = adding a class (OCP).
The status is persisted as a string; behavior comes from `OrderState.From(status)`.

**`OrderLine`** — entity inside the aggregate; its constructor and mutators are `internal`, so only `Order` can touch
it. It keeps a **snapshot** of name, unit price and the 2×1 flag at the time of ordering, so later menu changes do not
rewrite past orders. `LineTotal = UnitPrice × Quantity`.

**`Quantity`** — value object 1–99, with `+` and `One`.

**`CatalogItem`** — Orders' own **read-only copy** of a menu item (id, name, kind, price, `CanBeOrdered`, 2×1 flag,
`LastChangedAt`). `ApplySnapshot` and `ApplyPriceChange` return `false` when the change is older than what it already
holds ("newer wins" by the event's `OccurredAt`), which makes out-of-order and repeated messages harmless.

**Discounts (Strategy, Factory, Null Object)**
- `IDiscountStrategy` { `Description`, `CalculateDiscount(DiscountContext) : Money` }.
- `PercentageDiscount(p)` — manual percentage (validated 0–100). `HappyHourDiscount` — a percentage during a time
  window, using `TimeProvider` (never `DateTime.Now`), so tests control the clock. `TwoForOneDiscount` — per eligible line,
  `floor(quantity / 2)` units free at that line's unit price (3 sodas → 1 free). `NoDiscount` — Null Object (`Instance`),
  so callers never check for null.
- `DiscountFactory.CreateBestFor(context, request)` builds every candidate (manual, happy hour, 2×1), computes each
  saving, and returns the **best one** (decision D6: discounts do not stack); on a tie the earlier candidate wins
  (manual first). A new discount is one more candidate, with no change to `Order`.
- `DiscountContext` (subtotal + lines), `DiscountRequest` (optional manual %), `DiscountPolicy` (happy-hour settings),
  `AppliedDiscount` (value object: the description and amount actually saved).

**Domain events** (`Orders/Events`): `OrderCreated`, `OrderConfirmed` (with `ConfirmedItem`s), `OrderPreparationStarted`,
`OrderReady`, `OrderDelivered`, `OrderCancelled` — all `DomainEvent` records, raised only after a successful transition.

### 3.2 Application (`Orders.Application`) — CQRS with MediatR

**Commands** (one use case per command and handler, named `VerbNounCommand`):
`CreateOrder`, `AddOrderItem`, `ChangeOrderLineQuantity`, `RemoveOrderLine`, `ApplyOrderDiscount`, `ConfirmOrder`,
`StartOrderPreparation`, `MarkOrderReady`, `DeliverOrder`, `CancelOrder`; kitchen reports `RecordKitchenStarted`,
`RecordKitchenReady`; menu sync `SyncCatalogItem`, `ChangeCatalogItemPrice`, `RemoveCatalogItem`.
**Queries:** `GetOrderById`, `GetOrders` (filter by table and status) — return DTOs (`OrderDto`, `OrderLineDto`), never entities.

- **Template Method** — `OrderCommandHandler<TCommand>` fixes the script (load the order or `NotFoundException` → let the
  domain act in `Execute` → save once); concrete handlers fill only `Execute`. Commands implement `IOrderCommand`.
- **Validation (Decorator over the MediatR pipeline)** — `ValidationBehavior` runs FluentValidation validators before any
  handler (`CreateOrder`, `AddOrderItem`, `ChangeOrderLineQuantity`, `ApplyOrderDiscount`, `GetOrders`); validators use
  the domain's own constants (`Order.MaxTableNumber`, `Quantity.Max`), so the limits exist once.
- **Dependency Inversion / ISP** — handlers depend on small interfaces declared here: `IOrderRepository`, `ICatalogRepository`,
  `IUnitOfWork`, `IOrderReadService` (query side, decision D5), `IIntegrationEventPublisher`, `IDomainEventDispatcher`.
- **Domain events in two phases** — `MediatRDomainEventDispatcher`: **before commit** (`BeforeCommitDomainEventNotification<T>`)
  for work that must be atomic with the change (writing the integration event to the outbox:
  `PublishOrderConfirmedHandler`, `PublishOrderCancelledHandler`), and **after commit** (`DomainEventNotification<T>`)
  for side effects (`LogOrderLifecycleHandler`). That is the Observer pattern inside the process.
- Errors: `NotFoundException` (→ 404), `ConcurrencyConflictException` (→ 409).

### 3.3 Infrastructure (`Orders.Infrastructure`)

- **EF Core** — `OrdersDbContext`; one `IEntityTypeConfiguration` per entity (`OrderConfiguration`, `OrderLineConfiguration`,
  `CatalogItemConfiguration`); value objects (`Money`, `Quantity`, `AppliedDiscount`) as **owned types**; status stored as
  a string; migrations applied at startup.
- **Optimistic concurrency** — a `RowVersion` on the order root covers the **whole aggregate** (a change to lines alone also
  bumps it), so two waiters editing the same order cannot silently overwrite each other; the conflict becomes
  `ConcurrencyConflictException` → HTTP 409.
- **Unit of Work** — `EfUnitOfWork.SaveChangesAsync`: collect domain events → dispatch the before-commit ones → save
  (translating `DbUpdateConcurrencyException`) → clear → dispatch the after-commit ones.
- **Repositories** — `OrderRepository`, `CatalogItemRepository`. **Read side** — `OrderReadService` with `AsNoTracking()`
  and projections straight to DTOs.
- **Messaging** (`MessagingRegistration`) — MassTransit over RabbitMQ: **transactional outbox** (the integration event is
  written in the same transaction as the order and delivered afterwards, retrying if the broker is down), **inbox**
  (a message delivered twice with the same id is processed once), retries outside the outbox (100 ms → 2 s;
  `DomainException` is not retried), queue names prefixed with the service (`orders-…`). Consumers:
  `MenuItemCreated/PriceChanged/RemovedConsumer` (keep the catalog), `OrderPreparationStartedConsumer`,
  `OrderReadyConsumer` (move the order). Each consumer only **translates a message into a command**.

### 3.4 API (`Orders.API`)

Thin controller `OrdersController` (`/api/orders`): `POST` create, `GET` by id and list, `POST {id}/items`,
`PATCH`/`DELETE {id}/items/{lineId}`, `POST {id}/discount`, `/confirm`, `/start-preparation`, `/mark-ready`, `/deliver`,
`/cancel`. `ProblemDetailsExceptionHandler` is the one place that maps exceptions to RFC 9457 responses: validation → 400
(errors by field), not found → 404, `DomainException` → 409, concurrency → 409, anything else → 500 (logged, no internals
in the response). Program.cs is the **composition root**: it wires every layer.

---

## 4. Menu service

**Domain.** `MenuItem` (abstract aggregate root: name, availability, 2×1 flag, `GetPrice()`, `CanBeOrdered`, `Contains`) with
two concrete types:
- `Dish` (leaf) — `Create`, base price, `ChangePrice`.
- `Combo` (composite) — a list of `ComboComponent`s (an item × `Quantity`) and a discount percentage. `GetPrice()` sums
  the components' subtotals — each asking its own item, so a combo can contain **other combos** — and subtracts the
  discount. `AddComponent` guards against cycles (a combo cannot contain itself, directly or through another).
  `CanBeOrdered` is false if any component cannot be ordered.

**Application.** `CreateDish`, `CreateCombo`, `ChangeDishPrice` (also publishes `MenuItemPriceChanged` for **every combo whose
calculated price changed**), `RemoveMenuItem` (refused while the item is part of a combo), `GetMenu`. Each command publishes
its integration event **before** saving, through the outbox.

**Infrastructure.** `MenuDbContext` (inheritance mapping **TPH**: one `MenuItems` table with a `Kind` discriminator),
`MenuSeeder` (sample menu of 12 items, announcing each as `MenuItemCreated` so Orders can fill its catalog).
**Caching (Decorator):** `CachedMenuReadService` wraps the real reader behind `IMenuReadService` (cache-aside on Redis,
key `menu:v1`, TTL 10 min, falls back to the database if Redis fails), and `CacheInvalidatingUnitOfWork` wraps the unit of
work to delete the key after every save. Registered by hand (decision D10) so the wrapping is visible.
**API:** `GET /api/menu`, `POST dishes`, `POST combos`, `PUT {id}/price`, `DELETE {id}`.

**Concepts:** Composite, polymorphism (LSP), recursion, TPH, Decorator, cache-aside, event-carried state transfer.

---

## 5. Kitchen service

**Domain.** `KitchenTicket` (aggregate root): `OrderId` (unique, one ticket per order), table, `TicketItem` value objects
(menu item id, name, quantity) and times. A small explicit state machine, **independent from the order's**: *different
context, different model*.

| Method | Rule |
|---|---|
| `Create(orderId, table, items, receivedAt)` | needs at least one item |
| `StartPreparation(now)` | only from `Pending` |
| `MarkReady(now)` | only from `InPreparation` |
| `Cancel(now)` | from `Pending` or `InPreparation`; cancelling again changes nothing; from `Ready` it throws |

**Application.** `CreateTicketForOrder` (idempotent: skips if the order already has a ticket), `StartTicketPreparation`
(publishes `OrderPreparationStarted`), `MarkTicketReady` (publishes `OrderReady`), `CancelTicketForOrder` (a **compensating
action**: no ticket → nothing to undo; already cancelled → ignored; `Ready` → logged as a warning, ticket kept because the
food exists; otherwise cancelled), `GetTickets` (by status, no tracking). All write handlers call `IKitchenBoardNotifier`
**after** saving.

**Infrastructure.** `KitchenDbContext` with a unique index on `OrderId` (last line of defense of idempotency), outbox/inbox,
retries (so concurrent copies of one `OrderConfirmed` end with one ticket and no fault). Consumers `OrderConfirmedConsumer`,
`OrderCancelledConsumer`.

**API.** `TicketsController` (`GET /api/kitchen/tickets`, `POST {id}/start`, `POST {id}/ready`) and the real-time hub:
`KitchenHub : Hub<IKitchenBoardClient>` at `/hubs/kitchen`; `SignalRKitchenBoardNotifier` implements the Application port
and pushes `TicketChanged(TicketDto)` to every connected screen. A failed push is logged and never fails the change.

**Concepts:** bounded context, idempotent consumer, compensating action, hexagonal port/adapter, Observer over the network.

---

## 6. Notifications worker

One project (no domain, no database, so layers would be empty). `OrderReadyConsumer` builds a `Notification` for the floor
staff and hands it to `INotificationSender`; `LoggingEmailSender` writes it to the log (the "email"). Exponential retries
(1 s doubling up to 16 s, 5 retries) and then the error queue. It is hosted as a minimal web app only so it can expose
`/health/*`; its readiness is the broker connection. Without a database there is no inbox, so a duplicated message sends
the notice twice (acceptable here, documented).

**Concepts:** background worker, Strategy + Dependency Inversion for the sender, retry with backoff, dead-letter queue.

---

## 7. Gateway

YARP reverse proxy. Routes `/api/menu`, `/api/orders`, `/api/kitchen` and `/hubs/kitchen` map to clusters whose addresses
come from configuration (compose overrides them with environment variables). It references no service code (an
architecture test enforces it), forwards WebSockets unchanged, and forwards the trace context so the same TraceId appears
in the gateway's and the service's logs.

**Concepts:** API Gateway, single entry point, configuration over code.

---

## 8. Frontend (`src/Web/comandas-web`)

React + TypeScript + Vite; in containers, nginx serves the bundle and forwards `/api` and `/hubs` to the gateway, so the
browser sees one origin and needs no CORS.

| Piece | Role |
|---|---|
| `api/types.ts` | the services' DTOs as TypeScript types (typed contracts) |
| `api/http.ts` | the one place that talks HTTP; a failure becomes `ApiError` carrying the ProblemDetails |
| `api/client.ts` | one function per endpoint, grouped by owning service |
| `pages/WaiterPage` | **smart** component: opens/resumes a table's order, runs actions, re-reads the order after each one, polls the status while the kitchen works |
| `waiter/MenuList`, `waiter/OrderPanel` | **presentational**: render data and report clicks; totals and discounts are the server's numbers |
| `kitchen/useKitchenBoard` | hook: loads tickets over HTTP, subscribes to the hub, upserts each pushed ticket by id, reloads after a reconnection |
| `pages/KitchenPage` | three columns (To cook / Cooking / Ready), Start and Mark ready through the HTTP API |

---

## 9. How a request travels (the whole journey)

1. The waiter opens table 12 in the browser: `POST /api/orders` → nginx → gateway → **Orders** (`CreateOrderCommand` → `Order.Create`).
2. Adds items: `AddOrderItemCommand` reads Orders' **local catalog** (not Menu), then `Order.AddItem`. "Apply best discount" runs
   `DiscountFactory` and stores a snapshot.
3. Confirm: `Order.Confirm()` → `OrderConfirmedDomainEvent` → (before commit) `PublishOrderConfirmedHandler` writes
   `OrderConfirmed` to the **outbox** → one transaction saves order + message.
4. The outbox delivers it to RabbitMQ; **Kitchen**'s consumer runs `CreateTicketForOrder`; the notifier pushes
   `TicketChanged` over SignalR; the kitchen screen shows the ticket without reloading.
5. The cook presses Start / Mark ready (`POST …/start`, `…/ready`): the ticket changes, `OrderPreparationStarted` / `OrderReady`
   go through Kitchen's outbox, and each change is pushed to the screens.
6. **Orders** consumes them and runs `RecordKitchenStarted/Ready`; the waiter's screen, polling, shows the new status.
   **Notifications** also consumes `OrderReady` and logs the "email".
7. The waiter presses "Delivered to the table": `Order.Deliver()`.

If the order is cancelled instead (`Order.Cancel()`), `OrderCancelled` goes through the outbox and Kitchen **compensates**
by cancelling its ticket.

---

## 10. Concept index

**OOP.** Encapsulation (no public setters, invariants in methods: `Order`, `KitchenTicket`) · abstraction (interfaces for
repositories, strategies, senders) · inheritance and polymorphism (`MenuItem` → `Dish`/`Combo`, `OrderState` subclasses,
`IDiscountStrategy`) · composition (an order has lines; a combo has components) · immutability and value equality
(`Money`, `Quantity`, `AppliedDiscount`, `TicketItem`).

**SOLID.** **S** one handler per use case, one EF configuration per entity, a discount per class · **O** new status, discount
or notification channel without editing existing classes · **L** `Dish`/`Combo` interchangeable as `MenuItem`; every
`OrderState` honors the same contract · **I** small interfaces (`IOrderRepository` vs `IUnitOfWork` vs `IOrderReadService`)
· **D** Application declares interfaces, Infrastructure implements them; `TimeProvider` instead of the system clock.

**Design patterns.** State · Strategy · Factory · Null Object · Composite · Observer (domain events in-process; SignalR over
the network) · Decorator (MediatR validation pipeline, Redis cache, cache-invalidating unit of work) · Template Method
(`OrderCommandHandler`) · Repository and Unit of Work · CQRS · Mediator (MediatR) · Adapter / ports and adapters
(`IKitchenBoardNotifier`, `IIntegrationEventPublisher`) · Gateway.

**Architecture.** Clean Architecture with dependencies pointing inwards, enforced by architecture tests · DDD (aggregate,
aggregate root, value object, domain event, bounded context, ubiquitous language) · composition root.

**Microservices and distributed systems.** Database per service · communication only by events · publish/subscribe ·
**transactional outbox** and **inbox** · idempotent consumers · eventual consistency (the local catalog) · choreography (no
orchestrator) · compensating action (cancelled order → cancelled ticket) · retries with backoff, dead-letter queue ·
out-of-order tolerance (newer-wins timestamps, "ready before started" catch-up) · optimistic concurrency (`RowVersion`) ·
API gateway · health checks (live vs ready) · structured logging and trace correlation · caching (cache-aside, invalidation).

**Persistence (EF Core).** Fluent API, owned types, TPH inheritance mapping, enum-as-string, `RowVersion`, migrations at
startup, `AsNoTracking` + projections for reads.

**DevOps.** Multi-stage Dockerfiles, chiseled non-root images, layer caching, compose profiles and health-gated start order,
configuration through environment variables and secrets kept out of git, smoke test and end-to-end walkthrough scripts.

---

## 11. Tests (506 cases from 347 methods)

| Layer | Projects | What they prove |
|---|---|---|
| Pure domain | `Orders.Domain.Tests`, `Menu.Domain.Tests`, `Kitchen.Domain.Tests`, `Comandas.SharedKernel.Tests` | every business rule, with no I/O and no mocks (the whole state matrix, discounts, combos, tickets) |
| Application | `Orders.Application.Tests` | handlers and the MediatR pipeline with in-memory fakes |
| HTTP adapters | `Orders.API.Tests` | exception → ProblemDetails mapping |
| Integration (Testcontainers) | `Orders/Menu/Kitchen.IntegrationTests` | the real API over HTTP with a real SQL Server: persistence, concurrency, outbox atomicity, consumers, retry policy, SignalR push, caching |
| Messaging | consumer-translation and retry tests, `Notifications.Tests` | each consumer alone on MassTransit's in-memory harness; failure policy by counting attempts |
| Infrastructure | `Comandas.Gateway.Tests`, `Comandas.ServiceDefaults.Tests` | routing to stand-in services; health endpoints and probe |
| Architecture | `Comandas.ArchitectureTests` | layer rules, no service references another, contracts are sealed records, hosting boundaries |
| End to end | `scripts/smoke-test.ps1`, `scripts/walkthrough.ps1` | the deployed system, waiter to delivered |

The frontend is verified in the browser and by the walkthrough; it has no automated component tests yet.
