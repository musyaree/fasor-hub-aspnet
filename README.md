# Fasor Hub

Book campus sports facilities without chasing anyone for a schedule.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![ASP.NET Core MVC](https://img.shields.io/badge/ASP.NET_Core-MVC-512BD4)
![MySQL 8](https://img.shields.io/badge/MySQL-8-blue)

## Overview

Fasor Hub is a web application for requesting and managing court sessions at a campus sports complex. Borrowers pick a facility and a date, request up to four sessions, and follow the decision. Facility managers verify each request, keep the schedule accurate, and handle cancellations.

## Getting started

### With Docker (no .NET SDK needed)

```bash
docker compose up --build
```

This starts MySQL and the app, creates the schema, and fills the empty database with demo data. Open http://localhost:8080.

### With the .NET SDK

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) and a MySQL 8 server. Start only the database from the compose file, then run the app:

```bash
docker compose up -d db
SEED_ON_START=true dotnet run --project src/FasorHub
```

The app listens on the URL printed at startup. By default it connects to `127.0.0.1:3308`, database `fasor_hub`, user `fasor`, password `fasor`, which is what the compose database uses.

### Tests

The xUnit tests in `src/FasorHub.Tests` run against a real MySQL database named `fasor_hub_test`, which they create and empty by themselves. Start the compose database, then run:

```bash
docker compose up -d db
dotnet test src/FasorHub.Tests
```

By default they connect as `root` (password `fasor`) to `127.0.0.1:3308`; set `TEST_DB_CONNECTION` to use another server. They cover the services (including concurrent approvals, registrations, and deletes), the database constraints, the hourly job, and the pages through the whole app in memory.

### Demo accounts

All demo accounts use the password `password`.

| Email | Role |
|---|---|
| `alice@example.com` | Borrower |
| `bob@example.com` | Borrower |
| `carol@example.com` | Borrower |
| `manager@example.com` | Manager |

> [!WARNING]
> Demo data uses a known password. For any deployment with real users, leave `SEED_ON_START` unset.

## Configuration

Settings come from environment variables. Copy `.env.example` as a starting point and never commit real values.

| Variable | Default | Purpose |
|---|---|---|
| `ConnectionStrings__Default` | unset | Full connection string, takes precedence when set |
| `DB_HOST` | `127.0.0.1` | Database host |
| `DB_PORT` | `3308` | Database port |
| `DB_NAME` | `fasor_hub` | Database name |
| `DB_USER` | `fasor` | Database user |
| `DB_PASSWORD` | `fasor` | Database password |
| `MYSQLHOST`, `MYSQLPORT`, `MYSQLDATABASE`, `MYSQLUSER`, `MYSQLPASSWORD` | unset | Used when the matching `DB_*` value is not set, so Railway works without extra setup |
| `DB_POOL` | `8` | Maximum pooled connections |
| `SEED_ON_START` | unset | Set to `true` to seed an empty database |
| `PORT` | unset | Port to listen on, set by hosts such as Railway |

## Tech stack

| Layer | Technology |
|---|---|
| Language | C# on .NET 10 |
| Web | ASP.NET Core MVC, Razor views |
| Data access | Entity Framework Core 9 with Pomelo MySQL |
| Database | MySQL 8 |
| Security | Cookie authentication, role authorization, antiforgery tokens, BCrypt password hashing |

## Project structure

```text
src/FasorHub/
  Program.cs        Services, authentication, antiforgery, session, startup
  Controllers/      One controller per page; Manage/ holds the manager pages
  Data/             DbContext, connection and schema setup, demo seeder
  Infrastructure/   Claims helpers, manager menu counts, hourly background job
  Models/           Entities and status enums
  Services/         Business rules, transactions, and row locks
  ViewModels/       What the views display
  Views/            Razor views; Shared/ holds the layouts and partials
  Resources/        schema.sql and messages_en.properties
  wwwroot/          CSS, JavaScript, and self-hosted fonts
src/FasorHub.Tests/ xUnit tests
Dockerfile          Builds and runs the app
compose.yaml        MySQL plus the app for local development
```

## Design notes

- `Resources/schema.sql` is the single definition of the schema and runs at every start; every statement is `CREATE TABLE IF NOT EXISTS`. EF Core maps onto those tables, so a database created by the JSP version works unchanged.
- Every booking change runs in one transaction. The booking row is locked first, then its sessions in ascending id order (`Services/Locks.cs`), so concurrent actions cannot deadlock.
- "Today" always means the Asia/Jakarta time zone (`Clock`).
- User-facing text lives only in `Resources/messages_en.properties`, never in code.
