# Warehouse Management

REST API for inventory management, rebuilt from a WPF course project.

ASP.NET Core 10 · EF Core · PostgreSQL · Docker

## Run

Requires Docker.

```bash
cp .env.example .env   # set both passwords
docker compose up --build
```

Swagger UI: http://localhost:8080/swagger (user: `admin`)

`ADMIN_PASSWORD` needs uppercase, lowercase, digit and symbol.

## Features

- [x] Login with lockout, Manager and Staff roles
- [x] Products, suppliers, depots
- [x] Stock receipts with per-depot balances and a movement ledger
- [x] Optimistic concurrency on stock balances
- [ ] Stock issues
- [ ] Tests, CI
- [ ] Blazor UI