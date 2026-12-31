# eSIM platform: backend

Backend of an app that sells eSIMs to travellers. You pick a country and a data package, pay, and get an eSIM on your phone. Companies use it for their employees too.

The full product is private, so these are only selected parts, with names changed. They are here to be read and don't build on their own.

**Stack:** .NET 9, FastEndpoints, EF Core, FluentMigrator, PostgreSQL, Hangfire, Polly, ASP.NET Core Identity, Serilog, Mollie, Stripe

| | |
|---|---|
| [Payments](01-payments) | One payment, one eSIM, even when something fails in the middle |
| [Provider resilience](02-provider-resilience) | What we do when the eSIM provider is slow or down |
| [Catalog sync](03-catalog-sync) | Prices change and packages disappear, old orders stay correct |
| [PIN lockout](04-pin-lockout) | A four-digit PIN that can't be guessed |
| [Company accounts](05-company-accounts) | One person in several companies, with a different role in each |
| [Three databases](06-three-databases) | A query that needs two of them |
| [Two-factor login](07-two-factor-login) | A code that works only once |
| [Diagnostics](08-diagnostics) | Finding one request in the logs, and slow queries |

## Architecture

```mermaid
flowchart TB
    Clients[Mobile and web apps] --> API
    Hooks[Payment gateways] --> API

    API[API<br/>endpoints and background jobs] --> Pay[Mollie and Stripe]
    API --> Infra
    Pay --> Infra[Infrastructure<br/>EF Core, identity, caching]
    Infra --> Esim[eSIM provider]
    Infra --> App
    Esim --> App[Application<br/>requests, validation, interfaces]
    Esim --> Mail[Notifications]
    Infra --> Mail
    App --> Domain[Domain<br/>entities]
    Mail --> Domain

    Infra --> Main[(Main database)]
    Infra --> Identity[(Identity database)]
    Infra --> Audit[(Audit database)]
```

Clean Architecture in one application. The eSIM provider and the payment gateways have their own projects, because those are the parts that change without asking us.

**Why not microservices.** The catalog sync changes countries, operators and packages in one transaction. Split into services, I would lose that and have to clean up half-finished work by hand. If something needs to scale alone, the background jobs go first.

**Why FastEndpoints.** There are more than a hundred endpoints, and controllers of that size get messy. Here each endpoint is one small class. I can change or delete it without touching the others, and who may call it is written at the top.

**Tests** start the whole API and call it over HTTP. Only the eSIM provider is faked, with WireMock, so nothing gets bought.

**If traffic grows,** the locks, used codes and request limits move from memory to Redis. That has to happen before there is a second server. After that, the jobs get their own process.
