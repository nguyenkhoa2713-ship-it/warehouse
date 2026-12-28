# Warehouse Management

ASP.NET Core 10 · EF Core · PostgreSQL · Docker

## Run

Requires Docker and the .NET 10 SDK.

```bash
cp .env.example .env        # then change both passwords
# first time only: create the database migration
dotnet tool install --global dotnet-ef --version "10.*"
dotnet ef migrations add Init --project src/Warehouse.Api
docker compose up --build
```

Check: http://localhost:8080/health

## Features

- [x] Login with lockout, Manager and Staff roles
- [x] Manager-only account creation
- [ ] Products, suppliers, stock receipts and issues
- [ ] Blazor UI, tests, CI
