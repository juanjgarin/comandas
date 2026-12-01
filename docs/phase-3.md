# Phase 3 — Docker, health checks, Serilog

**Goal:** make the Orders service ready to run in containers: observable (structured logs), probeable (health checks), resilient to its start order, packaged as a small non-root image, and started with one command.

**Result:** 7 steps (one commit each), **336 tests passing** (0 warnings). `docker compose --profile app up -d --build` brings the system up from scratch and the smoke test passes in about 12 seconds.

| Test project | Methods | Change vs phase 2 |
|---|---|---|
| `Comandas.ArchitectureTests` | 7 | — |
| `Comandas.SharedKernel.Tests` | 21 | — |
| `Orders.Domain.Tests` | 122 | — |
| `Orders.Application.Tests` | 45 | — |
| `Orders.API.Tests` | 7 | — |
| `Orders.IntegrationTests` | 49 | +7: structured logging (4), health checks with a database that goes down (1), startup before the database and timeout (2) |

> Theories expand into many cases, so the 251 methods above run as 336 tests.

---

## 1. What was built

```text
docker-compose.yml           sqlserver (healthcheck, volume) · orders-api (profile "app", depends_on healthy, TZ)
.env.example / .env          settings and the sa password (.env is git-ignored)
.dockerignore · .gitattributes
scripts/smoke-test.ps1       happy path against the running system
src/Services/Orders/
├── Orders.API/Dockerfile    multi-stage: SDK build → chiseled-extra runtime, non-root
├── Orders.API/Logging/      Serilog setup: bootstrap logger, request logging, LogFormat (Json | Text)
└── Orders.Infrastructure/
    ├── HealthChecks/        SqlServerReadinessCheck (own connect timeout) · HealthCheckTags
    └── Persistence/         StartupMigration (Polly retry + timeout) · DatabaseStartupOptions
```

What happens on `docker compose --profile app up`:

```text
sqlserver starts ──► healthcheck: sqlcmd "SELECT 1" ──► healthy
                                                          │ depends_on: service_healthy
orders-api starts ──► migrations (Polly retries if SQL Server is still not ready) ──► listening on 8080
                      logs: one JSON event per line, with ServiceName and TraceId
                      /health/live (process) · /health/ready (database)
```

---

## 2. Concepts practiced, and where to find them

| Concept | Where | Key idea |
|---|---|---|
| **Structured logging** | [`LoggingSetup`](../src/Services/Orders/Orders.API/Logging/LoggingSetup.cs) | Every event has named properties (`StatusCode`, `Elapsed`, `OrderId`) that tools can filter, instead of text to grep. JSON (CLEF) in containers, readable text in Development. |
| **Correlation** | W3C TraceId on every event | The same `traceId` the client gets in a ProblemDetails response finds every log line of that request (and, in phase 4, across services). |
| **Bootstrap logger** | [`Program.cs`](../src/Services/Orders/Orders.API/Program.cs) | Logging exists before configuration is read, so startup failures are logged too. |
| **Liveness vs readiness** | `/health/live`, `/health/ready` | Live runs no checks (a database outage must not trigger restarts); ready checks SQL Server (stop sending traffic, don't kill). |
| **Retry with exponential backoff + jitter** | [`StartupMigration`](../src/Services/Orders/Orders.Infrastructure/Persistence/StartupMigration.cs) | Polly: 1 s → 10 s with randomness, bounded by a total timeout; the API waits for its database instead of crashing. |
| **Multi-stage build, layer caching** | [`Dockerfile`](../src/Services/Orders/Orders.API/Dockerfile) | Restore from project files first (cached), publish for the target architecture only; the SDK never reaches the runtime image. Rebuild without changes: 2 s. |
| **Minimal, non-root images** | `aspnet:10.0-noble-chiseled-extra` (D8) | No shell, no package manager, user 1654; ~91 MB compressed. |
| **12-factor configuration** | `docker-compose.yml`, `.env` | Everything comes from environment variables; secrets live in a git-ignored `.env`, the repository only has `.env.example`. |
| **Orchestrated startup** | `depends_on: condition: service_healthy` | The API starts when the database answers a real query, and still protects itself with retries. |
| **Smoke testing** | [`smoke-test.ps1`](../scripts/smoke-test.ps1) | A fast end-to-end check of a deployed system; exit code 1 on failure, so it can gate a pipeline. |

---

## 3. Decisions taken

| # | Decision | Chosen | Why |
|---|---|---|---|
| — | Console log format | Text in Development, JSON elsewhere (`LogFormat`) | Readable locally, machine-processable in containers; set by configuration. |
| — | Correlation id | W3C TraceId | Already created by ASP.NET, matches ProblemDetails, propagates across services by itself. |
| — | Startup retries | Polly v8 | Explicit, logged, bounded by time; the standard .NET resilience library. |
| D8 | Runtime image | `aspnet:10.0-noble-chiseled-extra` | Small and non-root; "-extra" brings ICU (SqlClient) and tzdata (happy hour time zone). |
| D7 | Infra-only startup | Compose profiles | One file; `docker compose up -d` starts only infrastructure, `--profile app` everything. |
| — | Manual SQL container of phase 1 | Replaced by the compose one (same port and password) | `dotnet run` keeps working unchanged; the old container was stopped, not deleted. |

---

## 4. Problems found and lessons learned

1. **A health probe needs its own deadline.** Cancelling a health check does not abort a SQL connection attempt, so with the default 15 s connect timeout `/health/ready` took ~11 s to answer while the database was down. The probe now uses a 5 s connect timeout of its own; a regression test (with a normal connection string) fails at 14.7 s without the fix.
2. **A test can hide the bug it should catch.** The first health test used `ConnectTimeout=3`, which masked the slow probe. Tests should use configuration like production's.
3. **EF Core wraps transient errors.** A "port open, server not ready" connection reset arrives as an `InvalidOperationException` around the `SqlException`; retrying only bare `SqlException` crashed the API in the first real run. The retry predicate now looks through the inner exceptions, and a fake "accept-and-reset" TCP server reproduces the case deterministically.
4. **Serilog's static logger is one per process.** Integration tests host several APIs in one process; reconfiguring the static bootstrap logger twice failed ("The logger is already frozen"). Each app now builds its own logger (`preserveStaticLogger`), and the request-logging middleware is given that logger explicitly — by default it wrote to the static one.
5. **Look inside the image.** 80 % of the published app was native libraries for other platforms and 13 translation folders; publishing for the target architecture with English resources only cut the app layer from 86.5 to 53.2 MB.
6. **Line endings matter for containers.** With `core.autocrlf=true`, a Dockerfile or shell script checked out on Windows gets CRLF; `.gitattributes` keeps them LF.
7. **Verify environment-dependent behavior for real.** Happy hour was proven to follow `TZ`: the same order gets the discount with `Europe/Madrid` and none with UTC.
8. **Mutation checks keep paying off.** Every new resilience test was confirmed to fail without its fix — this time with backups in the scratchpad instead of `git checkout`, the lesson from phase 2.

---

## 5. Known limitations (carried into later phases)

| Limitation | Planned in |
|---|---|
| The API container has no Docker healthcheck (chiseled images have no curl/shell); `depends_on` only waits for SQL Server | 4.11 — compose for all services (a small health probe or the gateway's checks) |
| Startup migrations run inside the API; several replicas would race to migrate | Acceptable here; production systems migrate in the deployment pipeline |
| A wrong password is retried until the startup timeout before failing | By design (startup errors look alike); the last SQL error is in the final message |
| Logs go to the console only | Enough for `docker logs`; a log store (Seq/ELK) would be the next step outside this plan |
| One service in compose | Phase 4 adds RabbitMQ, Redis, Menu.API, Kitchen.API and the gateway |

---

## 6. How to run what exists today

```powershell
# Once: copy .env.example to .env and set SQLSERVER_SA_PASSWORD (same password as your User Secrets)

# Whole system in Docker, then the smoke test
docker compose --profile app up -d --build
./scripts/smoke-test.ps1

# Or only the infrastructure, and the API on the host
docker compose up -d
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project src/Services/Orders/Orders.API

# Tests (Docker must be running)
dotnet test Comandas.slnx
```
