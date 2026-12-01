# Comandas

A restaurant order-management system, built as a **practice and portfolio project** to learn OOP, SOLID, design
patterns, Clean Architecture, EF Core, microservices and Docker. Clarity and teaching value come before cleverness:
every step of the build is one commit, written down in [PLAN.md](PLAN.md), and every phase ends with a write-up of
what was learned ([phase 1–5 notes](docs/); a detailed tour of every service, class and concept is in the [study guide](docs/study-guide.md)).

A waiter takes a table's order, the kitchen sees it appear live, cooks it, and the waiter is told when it is ready.
Behind that screen there are four services that never call each other: they announce facts through a message broker.

## How it fits together

```mermaid
flowchart LR
    Browser["Browser<br/>React SPA"] -->|":3000 nginx<br/>/api · /hubs (WebSocket)"| GW["Gateway<br/>YARP"]
    GW --> Menu["Menu.API<br/>MenuDb + Redis cache"]
    GW --> Orders["Orders.API<br/>OrdersDb"]
    GW --> Kitchen["Kitchen.API<br/>KitchenDb · SignalR hub"]
    Menu -. "MenuItemCreated / PriceChanged / Removed" .-> MQ{{"RabbitMQ"}}
    MQ -. "catalog copy" .-> Orders
    Orders -. "OrderConfirmed / OrderCancelled" .-> MQ
    MQ -. "opens / voids a ticket" .-> Kitchen
    Kitchen -. "OrderPreparationStarted / OrderReady" .-> MQ
    MQ -. "moves the order forward" .-> Orders
    MQ -. "OrderReady" .-> Notif["Notifications.Worker<br/>logs an email"]
    Kitchen == "TicketChanged push" ==> Browser
```

Solid arrows are HTTP, dotted arrows are integration events (`src/BuildingBlocks/Comandas.Contracts`). Each service owns
its database (one SQL Server, three databases) and publishes through a **transactional outbox**, so a change and the
message announcing it are saved together.

Inside each service, Clean Architecture; dependencies point inwards and **architecture tests enforce it**:

```mermaid
flowchart LR
    API --> Application
    API --> Infrastructure
    Infrastructure --> Application
    Application --> Domain
    Domain --> SharedKernel
```

The order's life, as a State pattern (any other transition throws `DomainException`):

```mermaid
stateDiagram-v2
    [*] --> Created
    Created --> Confirmed : Confirm
    Created --> Cancelled : Cancel
    Confirmed --> InPreparation : kitchen starts
    Confirmed --> Cancelled : Cancel
    InPreparation --> Ready : kitchen finishes
    Ready --> Delivered : Deliver
```

## Run it

Needs Docker (and .NET 10 SDK + Node 22 only to build or test outside containers).

```powershell
copy .env.example .env        # then set SQLSERVER_SA_PASSWORD and RABBITMQ_PASSWORD (.env is git-ignored)
docker compose --profile app up -d --build --wait   # the whole system, about a minute
```

| What | Where |
|---|---|
| The app (waiter and kitchen views) | http://localhost:3000 |
| API gateway (single entry point) | http://localhost:5000 |
| RabbitMQ management | http://localhost:15672 |

```powershell
./scripts/smoke-test.ps1       # happy path of an order through the gateway
./scripts/walkthrough.ps1      # waiter -> kitchen -> ready -> notification -> delivered, through the app's address
dotnet test Comandas.slnx      # unit, integration (Testcontainers: Docker must be running) and architecture tests
docker compose --profile app down
```

Developing a single piece (APIs with `dotnet run`, the frontend with `npm run dev`, user secrets, migrations): see the
Commands section of [CLAUDE.md](CLAUDE.md).

## Where each pattern and principle lives

| Concept | Where to look |
|---|---|
| Encapsulation: no public setters, rules enforced in methods | [`Order`](src/Services/Orders/Orders.Domain/Orders/Order.cs), [`AggregateRoot`](src/BuildingBlocks/Comandas.SharedKernel/Domain/AggregateRoot.cs) |
| Value Objects | [`Money`](src/BuildingBlocks/Comandas.SharedKernel/ValueObjects/Money.cs), [`Quantity`](src/Services/Orders/Orders.Domain/Orders/Quantity.cs), [`ValueObject`](src/BuildingBlocks/Comandas.SharedKernel/Domain/ValueObject.cs) |
| Inheritance and polymorphism (LSP), Composite | [`MenuItem`](src/Services/Menu/Menu.Domain/MenuItems/MenuItem.cs) → `Dish` / [`Combo`](src/Services/Menu/Menu.Domain/MenuItems/Combo.cs) |
| **State** (OCP: a new status is a new class) | [`OrderState`](src/Services/Orders/Orders.Domain/Orders/States/OrderState.cs) and its subclasses |
| **Strategy**, **Factory**, Null Object | [`IDiscountStrategy`](src/Services/Orders/Orders.Domain/Discounts/IDiscountStrategy.cs), [`DiscountFactory`](src/Services/Orders/Orders.Domain/Discounts/DiscountFactory.cs), [`NoDiscount`](src/Services/Orders/Orders.Domain/Discounts/NoDiscount.cs) |
| Strategy over the network (DIP for senders) | [`INotificationSender`](src/Services/Notifications/Notifications.Worker/Sending/INotificationSender.cs) |
| Domain events, Observer | [`MediatRDomainEventDispatcher`](src/Services/Orders/Orders.Application/Common/Events/MediatRDomainEventDispatcher.cs) |
| Observer over the network (SignalR) | [`KitchenHub`](src/Services/Kitchen/Kitchen.API/RealTime/KitchenHub.cs), [`useKitchenBoard`](src/Web/comandas-web/src/kitchen/useKitchenBoard.ts) |
| DIP, ISP: Application declares, Infrastructure implements | [`IOrderRepository`](src/Services/Orders/Orders.Application/Abstractions/IOrderRepository.cs), [`IUnitOfWork`](src/Services/Orders/Orders.Application/Abstractions/IUnitOfWork.cs) |
| Repository and Unit of Work | [`EfUnitOfWork`](src/Services/Orders/Orders.Infrastructure/Persistence/EfUnitOfWork.cs) |
| CQRS, SRP (one handler per use case), Template Method | [`OrderCommandHandler`](src/Services/Orders/Orders.Application/Orders/Commands/OrderCommandHandler.cs) and the commands beside it |
| Decorator: pipeline and cache (OCP) | [`ValidationBehavior`](src/Services/Orders/Orders.Application/Common/Behaviors/ValidationBehavior.cs), [`CachedMenuReadService`](src/Services/Menu/Menu.Infrastructure/Caching/CachedMenuReadService.cs) |
| EF Core: Fluent API, owned types, RowVersion, migrations | [`OrderConfiguration`](src/Services/Orders/Orders.Infrastructure/Persistence/Configurations/OrderConfiguration.cs), [`OrdersDbContext`](src/Services/Orders/Orders.Infrastructure/Persistence/OrdersDbContext.cs) |
| RFC 9457 ProblemDetails, one error shape | [`ProblemDetailsExceptionHandler`](src/Services/Orders/Orders.API/ErrorHandling/ProblemDetailsExceptionHandler.cs), [`http.ts`](src/Web/comandas-web/src/api/http.ts) |
| Transactional Outbox, Inbox, retries, publish/subscribe | [`MessagingRegistration`](src/Services/Orders/Orders.Infrastructure/Messaging/MessagingRegistration.cs) |
| Choreography, idempotent consumer | [`Order.RecordKitchenReady`](src/Services/Orders/Orders.Domain/Orders/Order.cs), [`KitchenTicket`](src/Services/Kitchen/Kitchen.Domain/Tickets/KitchenTicket.cs) |
| Compensating action | [`CancelTicketForOrderCommandHandler`](src/Services/Kitchen/Kitchen.Application/Tickets/Commands/CancelTicketForOrderCommandHandler.cs) |
| API Gateway | [`Comandas.Gateway`](src/Gateway/Comandas.Gateway/Program.cs) (routes in its `appsettings.json`) |
| Resilience: retry with backoff and jitter | [`StartupMigration`](src/BuildingBlocks/Comandas.ServiceDefaults.SqlServer/StartupMigration.cs) |
| Health checks, container probe on a shell-less image | [`HealthProbe`](src/BuildingBlocks/Comandas.ServiceDefaults/HealthProbe.cs) |
| Architecture tests: layers and service boundaries | [`ServiceBoundaryTests`](tests/Comandas.ArchitectureTests/ServiceBoundaryTests.cs) |

## Decisions

The design decisions that had real alternatives (package licences, mapping strategy, outbox implementation, base
images, ...) are listed with the option chosen and why in [PLAN.md §5](PLAN.md). Notable ones: MediatR 12.5.0 and
MassTransit 8.x are pinned on purpose (Apache 2.0 versions); the runtime images are chiseled and non-root; the
notifications "email" is a log line, so the project runs with no external accounts.

## Layout

```text
src/BuildingBlocks/   SharedKernel (domain base types) · Contracts (integration events) · ServiceDefaults (hosting)
src/Services/         Orders · Menu · Kitchen (Domain, Application, Infrastructure, API each) · Notifications.Worker
src/Gateway/          YARP
src/Web/comandas-web  React + TypeScript + Vite, served by nginx in compose
tests/                unit · integration (Testcontainers) · architecture, per project
docs/                 what each phase taught
```
