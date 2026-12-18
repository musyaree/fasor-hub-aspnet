# Fasor Hub: project guide

A campus sports facility booking system (ASP.NET Core MVC on .NET 10, EF Core 9 with Pomelo MySQL, MySQL 8). Ported from the JSP version (https://github.com/musyaree/fasor-hub-jsp) because the final exam requires ASP.NET. The JSP version stays the reference for behavior, messages, and layout.

## Working in parallel

Two people work at the same time, on two lanes. Each issue lists the files it may change; change only those.

| Lane | Owner | Issues | Files |
|---|---|---|---|
| Foundation | musyaree | #1 | `Program.cs`, `Data/`, `Models/`, `Services/Core.cs`, `Services/Locks.cs`, `Services/ScheduleService.cs`, `ViewModels/ViewModels.cs`, `Views/Shared/`, `Resources/`, `wwwroot/` |
| A | salsa-hanaa | #2 to #8 | `AccountController` (register), `ScheduleController`, `BookingStatusController`, `CancellationsController`, `HistoryController`, `Manage/ReportsController`, their views, `BorrowerBookingService`, `ReportService` |
| B | musyaree | #9 to #13 | `Manage/FacilitiesController`, `Manage/VerificationController`, `Manage/ManageScheduleController`, `Manage/CancellationRequestsController`, their views, `FacilityService`, `FacilityTypeService`, `BookingReviewService`, `ManageScheduleService`, `Infrastructure/ManagerNavCounts.cs`, `Infrastructure/ScheduledJobs.cs` |

- Foundation files belong to #1. A change there is agreed in the issue first, then made in its own small pull request.
- Every service is already registered in `Program.cs` and every page already has a controller and a view. An issue fills in its own class; it does not register anything.
- New view models for one page go in their own file, such as `ViewModels/ReportView.cs`, not in `ViewModels.cs`.
- Test data comes from the seeder, so no lane waits for the other.

## Git workflow

- One branch per issue, named after it, such as `s2.2-schedule`. Branch from `main`, keep it short-lived.
- Open a pull request that says `Closes #<issue>`; the other person reviews it.
- Never commit `.env` or real passwords. Do not add NuGet packages without agreeing first.

## Rules in the code

- All user-facing text lives in `src/FasorHub/Resources/messages_en.properties` (keys `p01`-`p46` and `ui_*`). Read it with `Messages.Get("p02")` in C# and `Msg.Get("p02")` in views. Never hard-code text. A new key is added by #1's owner.
- Flash messages: `FlashSuccess("p02")`, `FlashError(...)`, `FlashWarning(...)` from `AppController`; they take a catalog key.
- Every POST form contains `@Html.AntiForgeryToken()`; the field is named `_csrf`.
- Status badges: `<partial name="_Badge" model="Badge.Of(item.Status)" />`. Empty states: `<partial name="_Empty" model='new EmptyState(Msg.Get("p05"), "event_available")' />`. Use only icons the JSP version used; the icon font is a subset.
- Booking changes run in one transaction (`db.InTransactionAsync`). Lock the booking first, then its sessions in id order, using `Services/Locks.cs`.
- "Today" is `Clock.Today()` (Asia/Jakarta), never `DateTime.Now`.
- Load lists with `Include` in one query; avoid one query per row.

## Running

- `docker compose up --build` runs MySQL and the app with demo data at http://localhost:8080.
- With the .NET 10 SDK: `docker compose up -d db`, then `SEED_ON_START=true dotnet run --project src/FasorHub`.
- Tests: `docker compose up -d db`, then `dotnet test src/FasorHub.Tests` (they use their own database, `fasor_hub_test`). A change to a service comes with a test.
