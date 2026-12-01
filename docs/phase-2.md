# Phase 2 — Discounts, CQRS, validation and error handling

**Goal:** add real business behavior (discounts) and turn the Orders service into a production-shaped API: one handler per use case, a validation pipeline, domain events that are actually dispatched, a consistent error contract and end-to-end HTTP tests.

**Result:** 12 steps (one commit each), **329 tests passing** (0 warnings, warnings treated as errors). Every endpoint goes through MediatR; every error is an RFC 9457 ProblemDetails response.

| Test project | Methods | What it covers | Change vs phase 1 |
|---|---|---|---|
| `Comandas.ArchitectureTests` | 7 | Clean Architecture dependency rules | — (still green: Domain has no MediatR, Application has no EF Core) |
| `Comandas.SharedKernel.Tests` | 21 | `Money`, `Entity`, `AggregateRoot` | — |
| `Orders.Domain.Tests` | 122 | + discount strategies, Factory, `AppliedDiscount`, discounts in `Order` | +49 |
| `Orders.Application.Tests` | 45 | Command/query handlers, validators, validation pipeline, event dispatching | +32 |
| `Orders.API.Tests` | 7 | Exception → ProblemDetails mapping (new project) | new |
| `Orders.IntegrationTests` | 42 | + discount persistence, read-side projections, event dispatch after save, line-only concurrency, **HTTP end to end** | +25 |

> Theories expand into many cases, so the 244 methods above run as 329 tests.

---

## 1. What was built

```text
Orders.Domain
├── Discounts/       IDiscountStrategy · PercentageDiscount · HappyHourDiscount · TwoForOneDiscount · NoDiscount
│                    IDiscountFactory / DiscountFactory · DiscountContext · DiscountPolicy · DiscountRequest · AppliedDiscount
└── Orders/Order     ApplyDiscount(strategy) · Discount · Total = Subtotal − Discount

Orders.Application
├── Orders/Commands/  CreateOrder · AddOrderItem · ChangeOrderLineQuantity · RemoveOrderLine · ApplyOrderDiscount
│                     ConfirmOrder · StartOrderPreparation · MarkOrderReady · DeliverOrder · CancelOrder
│                     (command + handler + validator per folder; OrderCommandHandler<T> base)
├── Orders/Queries/   GetOrderById · GetOrders (filters)          Menu/Queries/  GetMenu
├── Orders/EventHandlers/  LogOrderLifecycleHandler
└── Common/           ValidationBehavior · DomainEventNotification<T> · MediatRDomainEventDispatcher
                      DiscountOptions (+ validator) · NotFoundException · ConcurrencyConflictException

Orders.Infrastructure
└── Persistence/      OrderReadService (no-tracking projections) · EfUnitOfWork (save → dispatch events)
                      OrdersDbContext (versions the whole aggregate) · migrations AddTwoForOneFlagToOrderLines, AddDiscountToOrders

Orders.API
└── ErrorHandling/    ProblemDetailsExceptionHandler · new endpoints: POST /discount, GET /api/orders?tableNumber=&status=
```

The request path now:

```text
HTTP → Controller → ISender ─► ValidationBehavior ─► Handler ─► Order (domain) ─► IUnitOfWork
                                  (400 if invalid)                                    │ SaveChanges (RowVersion check)
                                                                                      └► dispatch domain events → handlers
any exception ─► ProblemDetailsExceptionHandler ─► 400 / 404 / 409 / 500
```

---

## 2. Concepts practiced, and where to find them

### Design patterns

| Pattern | Where | Key idea |
|---|---|---|
| **Strategy** | [`Discounts/`](../src/Services/Orders/Orders.Domain/Discounts) | One class per discount algorithm behind `IDiscountStrategy`. A new discount is a new class; `Order` never changes (Open/Closed). |
| **Composition over inheritance** | `HappyHourDiscount` | Adds only the "when" and delegates the calculation to a `PercentageDiscount` it owns. |
| **Factory** | [`DiscountFactory`](../src/Services/Orders/Orders.Domain/Discounts/DiscountFactory.cs) | Builds every candidate and returns the one that saves the most (D6). Strategies calculate, the factory selects (SRP). |
| **Null Object** | [`NoDiscount`](../src/Services/Orders/Orders.Domain/Discounts/NoDiscount.cs) | "No discount" is a usable strategy, so nobody writes `if (discount is null)`. |
| **Snapshot (value object)** | [`AppliedDiscount`](../src/Services/Orders/Orders.Domain/Discounts/AppliedDiscount.cs) | The bill stores what was granted (description + amount), not the strategy: a happy hour applied at 19:00 still holds at 21:00. |
| **CQRS** | `Orders/Commands`, `Orders/Queries` | Commands load the aggregate tracked and return at most an id; queries never touch aggregates and return DTOs. |
| **Mediator** | MediatR `ISender` in the controllers | Controllers do not know which class handles a request. |
| **Template Method** | [`OrderCommandHandler<TCommand>`](../src/Services/Orders/Orders.Application/Orders/Commands/OrderCommandHandler.cs) | The fixed script (load or 404, act, save once) lives in the base; each transition handler is one line. `AddOrderItem` deliberately does not use it. |
| **Decorator / pipeline** | [`ValidationBehavior`](../src/Services/Orders/Orders.Application/Common/Behaviors/ValidationBehavior.cs) | Wraps every handler without any handler knowing; a new use case only adds its validator. |
| **Observer** | [`EfUnitOfWork`](../src/Services/Orders/Orders.Infrastructure/Persistence/EfUnitOfWork.cs) → [`LogOrderLifecycleHandler`](../src/Services/Orders/Orders.Application/Orders/EventHandlers/LogOrderLifecycleHandler.cs) | After a successful save, events become MediatR notifications; reactions are added as handlers. |
| **Adapter** | [`DomainEventNotification<T>`](../src/Services/Orders/Orders.Application/Common/Events/DomainEventNotification.cs) | Wraps framework-free domain events so Domain and SharedKernel never reference MediatR. |

### SOLID, seen on real code

| Principle | Example in this phase |
|---|---|
| **S** | The phase-1 `OrderApplicationService` (10 use cases, every dependency) became 13 handlers, each with only what it needs. Selection (factory) vs calculation (strategies). |
| **O** | New discount = new strategy + one candidate line. New use case = command + handler (+ validator), found by assembly scan. |
| **L** | Every `IDiscountStrategy`, including `NoDiscount`, is safe wherever a strategy is expected. |
| **I** | Strategies receive a read-only `DiscountContext`, not the `Order` itself. The read side has its own `IOrderReadService`. |
| **D** | Time is injected (`TimeProvider`, `FakeTimeProvider` in tests). Application declares `IOrderReadService` and `IDomainEventDispatcher`; Infrastructure implements them. |

### Cross-cutting concerns

| Concern | How |
|---|---|
| Input validation | FluentValidation validators whose limits come from the domain's own constants (`Order.MaxTableNumber`, `Quantity.Max`, `PercentageDiscount.MaxPercentage`); the domain still enforces them (defense in depth). |
| Error contract | One `IExceptionHandler`: validation → 400 (errors by camelCase field), not found → 404, `DomainException` → 409, concurrency → 409, anything else → 500 logged without internals. `UseStatusCodePages` gives empty 404s a body too. |
| Configuration | `DiscountOptions` validated with `ValidateOnStart`, reusing the domain rules: a wrong happy-hour setting stops the service at startup. |
| Logging | `[LoggerMessage]` source generator (templates parsed at compile time). |

### EF Core

| Feature | Where |
|---|---|
| Optional owned type with a nested owned type (`AppliedDiscount` → `Money`) | `OrderConfiguration` · migration `AddDiscountToOrders` |
| `AsNoTracking` + projection to DTOs, filters composed only when given | [`OrderReadService`](../src/Services/Orders/Orders.Infrastructure/Persistence/Queries/OrderReadService.cs) — the logged SQL reads only the DTO's columns |
| `ChangeTracker` to collect domain events after `SaveChanges` | `EfUnitOfWork` |
| Versioning a whole aggregate through its root | [`OrdersDbContext.TouchOrdersWithChangedLines`](../src/Services/Orders/Orders.Infrastructure/Persistence/OrdersDbContext.cs) |
| Translating provider exceptions at the boundary | `DbUpdateConcurrencyException` → `ConcurrencyConflictException` |

### Testing

- **Fakes over mocks:** in-memory repositories, a recording dispatcher, `FakeTimeProvider`, `FakeLogger`.
- **The real wiring in unit tests:** `ApplicationTestHost` builds `AddApplication()` exactly as the API does, with `ValidateOnBuild`.
- **End to end over HTTP:** `WebApplicationFactory<Program>` against the Testcontainers SQL Server, environment `Testing`.
- **Deterministic concurrency:** an interfering repository saves "another waiter's" change between the request's read and its save, instead of racing two real requests.
- **Red first, then mutation-checked:** the line-only concurrency tests were written failing, then the fix was disabled on purpose to see all five fail again.

---

## 3. Decisions taken

| # | Decision | Chosen | Why |
|---|---|---|---|
| — | Happy hour clock | Server local time, evaluated when the discount is applied | Matches how a restaurant thinks about "18:00–20:00"; containers need `TZ` (phase 3). |
| — | 2-for-1 counting | Per line: floor(quantity / 2) free | Simple and predictable on the bill; the line snapshots the item's flag. |
| D6 | Discount stacking | Best single discount wins; ties go to the manual request | Not combinable is the common restaurant rule and keeps totals easy to explain. |
| — | Applied discount when lines change | Cleared; must be applied again | The stored amount can never disagree with the lines. Discounts follow the lines' rule: editable only while `Created`. |
| — | Order state transitions as commands | One command + handler each, shared Template Method base | Explicit intentions without repeated plumbing. |
| D5 | Read-side data access | Read interface in Application, EF projections in Infrastructure | Application stays free of EF Core. Exception: the menu query, because combo prices need the domain (Composite). |
| — | What validators check | Input shape and ranges, using the domain's constants | One source for each number; state-dependent rules stay in the domain only. |
| — | Domain events ↔ MediatR | Generic wrapper `DomainEventNotification<T>` | Domain and SharedKernel stay framework-free (architecture tests unchanged). |
| — | When events are dispatched | After a successful save | Only what really happened is announced. |
| — | HTTP status for `DomainException` | 409 Conflict | After validation, the remaining domain errors are conflicts with the order's current state. |

---

## 4. Problems found and lessons learned

1. **A shared `ValidationContext` duplicates errors.** The first `ValidationBehavior` reused one context for every validator; FluentValidation accumulates failures in it, so the second validator re-reported the first one's errors. A test with two validators caught it; it stays as a regression test.
2. **Aggregate versioning must cover the children.** `RowVersion` lives on the `Orders` row, so a save that only touched `OrderLines` was never checked: one waiter could add a dish to an order another had just confirmed. Four tests were written red first; the fix marks the root as modified when its lines change.
3. **Undoing an experiment with `git checkout` restores the last commit, not your last edit.** During the mutation check it silently removed the uncommitted fix; a copy taken beforehand saved it. Use `git stash` or a backup for temporary changes.
4. **Verify assumptions against the running system.** I assumed lines were editable while `Confirmed` (they are not — a domain test failed) and that ASP.NET accepts any number for an enum query parameter (it rejects `?status=42` — the live check proved my code comment wrong). Both were corrected.
5. **`ValidateOnBuild` is a cheap safety net.** Adding a handler that needs `ILogger` broke a test container that had no logging: exactly the missing registration the real host would have needed.
6. **Scoped services need a scope.** FluentValidation registers validators as scoped; resolving `ISender` from the root provider failed until the test created a scope, as ASP.NET does per request.
7. **.NET 10 no longer logs exceptions handled by an `IExceptionHandler`.** The handler logs unexpected errors itself.
8. **`HasDefaultValue(false)` on a `bool` is a trap:** EF cannot tell "set to false" from "not set". Removed; the migration still fills existing rows.
9. **SQL cannot do arithmetic on value objects stored with converters.** Line totals on the read side are computed in memory from projected columns, and an integration test compares them with what the domain calculates.
10. **Guid v7 is time-ordered in .NET, not in SQL Server's `uniqueidentifier` sort order.** Order lists are sorted by table, not by id.

---

## 5. Known limitations (carried into later phases)

| Limitation | Planned in |
|---|---|
| If the process dies between saving and dispatching, the event's reaction is lost | 4.3 — Outbox for the events that leave the service |
| Optimistic concurrency covers one request's read–save window; a client editing an order it read minutes ago is not checked (no `ETag` / `If-Match`) | Not planned — candidate for phase 5 together with the frontend |
| Happy hour uses the server's local time; containers default to UTC | 3.5 — `TZ` on the orders-api container |
| No structured logging configuration, no health checks | 3.1 – 3.2 (Serilog, `/health/live` and `/health/ready`) |
| The API and SQL Server are started by hand | 3.4 – 3.5 — Dockerfile and docker-compose |
| `GetMenuQuery` loads the whole menu on every call | 4.4 — Menu.API, then 4.6 — Redis caching Decorator |
| ASP.NET's own model-binding 400 is sent as `application/json` (because of `[Produces]`), ours as `application/problem+json` | Minor: same body; revisit if a client depends on the media type |

---

## 6. How to run what exists today

```powershell
# Once: SQL Server + connection string (see CLAUDE.md → Commands)
docker start comandas-sqlserver

# All tests (Docker must be running for the integration tests)
dotnet test Comandas.slnx

# The API, then open http://localhost:5102/swagger or run src/Services/Orders/Orders.API/Orders.API.http
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src/Services/Orders/Orders.API
```

New in this phase, worth trying from the `.http` file: `POST /api/orders/{id}/discount`, `GET /api/orders?status=Confirmed`, and any invalid request to see its ProblemDetails response.
