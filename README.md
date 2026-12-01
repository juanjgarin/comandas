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

## How an order travels

The whole trip of one order, step by step, in plain words:

1. **The waiter opens a table.** Orders creates the order (`Order.Create`).
2. **They add items.** Orders looks at its own local copy of the menu, it does not ask the Menu service. Then I apply
   the best discount: the system tries every discount that could apply and keeps the one that saves the most.
3. **They confirm.** The order changes state, and the `OrderConfirmed` message is saved in the outbox table in the same
   transaction as the order. Either both are saved or neither is.
4. **The message goes out.** The outbox sends it to RabbitMQ. Kitchen receives it, creates a ticket, and SignalR pushes
   the ticket to the kitchen screen, so it shows up without reloading.
5. **The cook presses Start, then Ready.** Kitchen publishes `OrderPreparationStarted` and `OrderReady`.
6. **Orders and Notifications react.** Orders receives both and moves the order forward. Notifications receives
   `OrderReady` and "sends the email", which here is just a line in the log.
7. **The waiter presses "Delivered".** The order is finished.

If the order is cancelled instead, Orders announces it and Kitchen cancels its own ticket. There is no global undo
between services, so each one undoes its own part.

More detail, with the classes and methods involved, is in the [study guide](docs/study-guide.md#9-how-a-request-travels-the-whole-journey).

## The tech I used, and what for

Versions are the ones pinned in the repo (`Directory.Packages.props`, `package.json`, `docker-compose.yml`).
Two of them are pinned on purpose to older major versions because the newer ones changed license: MediatR 12.5.0 and
MassTransit 8.x.

**Backend**

| Tech | Version | What I use it for |
|---|---|---|
| **.NET / C#** | 10 | all the services. Nullable types on and warnings as errors, so the compiler catches a lot |
| **ASP.NET Core** (controllers) | 10 | the HTTP APIs. Controllers are thin: they only turn HTTP into a command or a query |
| **MediatR** | 12.5.0 | sends each command and query to its own handler, and lets me add steps around them (validation) |
| **FluentValidation** | 12.2 | checks the input before a handler runs, using the limits defined in the domain |
| **Entity Framework Core** | 10.0.15 | talks to SQL Server: mappings, migrations, optimistic concurrency (`RowVersion`) |
| **MassTransit** | 8.5.12 | sends and receives messages over RabbitMQ, and gives me the outbox, the inbox and retries |
| **Polly** | 8.9 | retries with backoff when SQL Server is not ready yet while the service starts |
| **Serilog** | 10.0 | structured logs: JSON in containers, plain text when I develop |
| **SignalR** | 10 (server) | pushes ticket changes to the kitchen screen in real time |
| **YARP** | 2.3 | the gateway: one address that forwards to the services |
| **Swagger UI** | 11 | to try the APIs in the browser while developing |

**Infrastructure**

| Tech | Version | What I use it for |
|---|---|---|
| **SQL Server** | 2022 | the database. One server, but each service has its own database (OrdersDb, MenuDb, KitchenDb) |
| **RabbitMQ** | 4 | the message broker: how the services tell each other what happened |
| **Redis** | 7.2 | cache for the menu |
| **Docker + Docker Compose** | 29.4 | run everything with one command. The .NET images are multi-stage and run as a non-root user |
| **nginx** (unprivileged) | 1.29 | serves the frontend and forwards `/api` and `/hubs` to the gateway |

**Frontend**

| Tech | Version | What I use it for |
|---|---|---|
| **React** | 19 | the screens |
| **TypeScript** | 7 (strict on) | types for everything the services return |
| **Vite** | 8 | dev server and build; its proxy sends `/api` and `/hubs` to the gateway |
| **React Router** | 7 | moving between the waiter and kitchen views |
| **@microsoft/signalr** | 11 | the kitchen board listens to the hub with this |
| **oxlint** | 1.94 | linting |

**Tests**

| Tech | Version | What I use it for |
|---|---|---|
| **xUnit v3** | 4.0.3 | the test framework |
| **AwesomeAssertions** | 9.6 | readable assertions (`.Should()`); it is the open-source fork of FluentAssertions |
| **Testcontainers** | 4.17 | starts a real SQL Server in Docker for the integration tests |
| **ArchUnitNET** | 0.13.5 | tests that fail if a layer or a service depends on something it should not |
| **MassTransit test harness** | 8.5.12 | tests consumers with an in-memory bus, no RabbitMQ needed |

## Run it

### What you need installed

| You need | Version I use | Only needed for |
|---|---|---|
| **Docker Desktop** (with Compose) | 29.4 | running the whole system, and the integration tests |
| **.NET SDK** | 10.0 (`global.json` asks for 10.0.204 or newer) | building and testing the backend outside Docker |
| **Node.js** | 22 | running the frontend outside Docker |
| **Git** | any recent | cloning the repo |

If you only want to see it working, Docker is enough: the images build the .NET and Node parts themselves.

### Step by step

**1. Clone the repo**

```powershell
git clone https://github.com/juanjgarin/comandas.git
cd comandas
```

**2. Create your `.env` file.** It holds the passwords and is never committed (it is in `.gitignore`).

```powershell
copy .env.example .env
```

Open `.env` and fill in two values:
- `SQLSERVER_SA_PASSWORD`: at least 8 characters with upper case, lower case and numbers (SQL Server refuses weaker ones).
- `RABBITMQ_PASSWORD`: anything you like.

The rest of the file (ports, time zone) can stay as it is. If one of those ports is already used on your machine
(1433, 5672, 5000, 3000...), change it there.

**3. Start everything.** The first time it downloads the base images and builds all the services, so it can take
several minutes. After that it is about a minute.

```powershell
docker compose --profile app up -d --build --wait
```

`--wait` makes the command return only when every container reports healthy. When it finishes, check with
`docker compose --profile app ps`: you should see 9 containers, all `healthy`.

**4. Open it.** Go to http://localhost:3000, then open `/waiter` in one window and `/kitchen` in another.

**5. Try the whole trip yourself:**
1. In the waiter view, type a table number and press Open.
2. Add a few items (2 sodas triggers the 2-for-1), press "Apply best discount", then "Confirm and send to the kitchen".
3. In the kitchen window the ticket appears by itself. Press Start, then Mark ready.
4. Back in the waiter window the status changes to "Ready at the pass" without reloading. Press "Delivered to the table".
5. The notification is just a log line: `docker compose logs notifications-worker`.

**6. Check it automatically (optional)**

```powershell
./scripts/smoke-test.ps1       # one order from Created to Delivered, through the gateway
./scripts/walkthrough.ps1      # waiter -> kitchen -> ready -> notification -> delivered, through the app's address
dotnet test Comandas.slnx      # all tests (needs the .NET SDK, and Docker running for the integration tests)
```

**7. Stop it**

```powershell
docker compose --profile app down        # add -v to also delete the databases
```

`docker compose up -d` (without `--profile app`) starts only the infrastructure (SQL Server, RabbitMQ, Redis), which is
what you want when you run the services yourself from the IDE.

### Where things end up

| What | Where |
|---|---|
| The app (waiter and kitchen views) | http://localhost:3000 |
| API gateway (single entry point) | http://localhost:5000 |
| RabbitMQ management | http://localhost:15672 |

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

---

This is a small project I built to practice. It is not a real product: the restaurant is just an excuse to put into practice
OOP concepts, design patterns, clean architecture, microservices ideas and a set of technologies, all working together.
I kept it small on purpose, so each idea is easy to find and to follow in the code.
