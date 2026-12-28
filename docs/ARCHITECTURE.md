# MediCarePlus — Architecture

ASP.NET Core 8 Web API, layered, SQL Server via EF Core 8, JWT auth.

## Layers

```
Frontend (Vite, http://localhost:5173)  — not owned by this repo's backend folder
        │  HTTPS/JSON + Bearer token
        ▼
Healthcare.Api (Kestrel, http://localhost:5073)
├── Controllers/        thin: parse, authorize, delegate
├── Services/          all business logic (Auth, Patients, PreAuth, Dashboard, Ai, Users)
├── Data/              AppDbContext (Fluent API), DbSeeder
├── DTOs/              request/response contracts + validation attributes
├── Models/Entities/   User, Patient, PreAuthorization, Appointment, DoctorProfile, enums
├── Middleware/        ExceptionHandlingMiddleware (exception → JSON status)
└── Exceptions/        typed app exceptions mapped to HTTP statuses
        │  EF Core 8 (Microsoft.EntityFrameworkCore.SqlServer)
        ▼
SQL Server — MediCarePlusDb
```

Composition lives entirely in `Program.cs`: DbContext, CORS, JWT, authorization
policies, DI registrations, Swagger-with-bearer, exception middleware, and the startup
seeder (`DbSeeder.SeedAsync`, which first applies migrations and only seeds an empty
database).

## Data model

- **Users** — one account per person; `Role` is one of Admin/Doctor/Patient/FrontDesk
  (check-constrained). Passwords stored as BCrypt hashes (BCrypt.Net-Next, work factor 10+).
- **DoctorProfiles** — 1:1 with Users (doctor accounts); specialty, license, fee.
- **Patients** — identity starts at 1001; unique `MRN` (MRN000101…, sequential);
  `RegisteredBy` FK to Users (SET NULL on delete); Age denormalized for dashboard speed.
- **PreAuthorizations** — N:1 with Patients (cascade); state machine Draft → Pending →
  Approved/Rejected; `EstimatedCost DECIMAL(12,2)`; ICD-10 `DiagnosisCode`.
- **Appointments** — N:1 Patients, N:1 Users (doctor); date + `TimeSlot`.

Indexes on email, role, MRN, name, phone, registration date, pre-auth status/date,
doctor+date. Check constraints guard enums, age, cost, and DOB range.

## Auth flow

1. Client `POST /api/auth/login` with email + password.
2. `AuthService` loads the user, verifies with `BCrypt.Verify`, rejects deactivated accounts.
3. A symmetric-key HS256 JWT is issued (`Jwt:Key` from config/env, ≥ 32 chars enforced
   at startup). Claims: `sub` (user id), `email`, `name`, `jti`, `role` (and the
   ClaimTypes.Role mapping for `[Authorize(Roles=…)]`).
4. Validation: issuer, audience, lifetime, signing key; 30s clock skew.
5. Authorization combines `[Authorize]`, role attributes, and named policies
   (`AdminOnly`, `FrontDeskOnly`, `DoctorOnly`, `PatientWrites` = FrontDesk+Admin,
   `PreAuthDecide` = Admin, `StaffOnly`). Controllers use role attributes directly;
   the policies are available for future granular use.
6. Patient writes require FrontDesk or Admin; pre-auth approve/reject requires Admin;
   user management is Admin-only; reads are open to every authenticated role.

## Request flow

Controller → service (async, EF Core, no tracking for reads) → typed exception on
invalid state (`NotFoundException`, `ConflictException`, …) → `ExceptionHandlingMiddleware`
converts to a JSON error envelope with the right status. Unknown exceptions log at
`Error` level with the trace id and return 500 without leaking internals.

## Pre-authorization state machine

```
Draft ──submit (FrontDesk/Admin)──▶ Pending ──approve (Admin)──▶ Approved
                                        └──reject (Admin)──────▶ Rejected
```
Draft and Pending are the only decisionable states; anything already decided returns
409. Rejection requires a reason, appended to Notes with the deciding admin's email.

## Dashboard flow

`DashboardService` runs grouped count/sum queries against Patients and
PreAuthorizations: totals, active, today/this-week registrations, the four pre-auth
status counts, pending value, gender split with percentages, the 10 most recent
registrations (joined to the registering user), and a gap-filled 7-day registration
trend. The SQL layer mirrors this in `sp_GetFrontDeskDashboardStats` and
`vw_RecentRegistrations` for reporting/BI use.

## AI registration flow

```
Front desk uploads ID image  ──▶  AiRegistrationController (multipart, ≤8 MB)
   or pastes card text
        ▼
AiRegistrationService
   ├─ OPENAI_API_KEY set (env, else config; never hardcoded)?
   │     yes ─▶ POST /v1/chat/completions, model gpt-4o-mini,
   │             JSON-mode prompt with a fixed field schema; image sent as a
   │             base64 data URL (vision). Response parsed into PatientPrefillDto.
   │             On failure: text falls back to the local parser; images return
   │             a readable error (quality / retry / manual entry).
   │     no  ─▶ text: deterministic regex extraction (labels, email, phone,
   │             dates, blood group, zip, insurance) with age computed from DOB.
   │             image: 200 with source "None" and a clear message.
        ▼
Front desk reviews the pre-filled form (AiExtractionResultDto.prefill), corrects
anything, and submits POST /api/patients as a normal PatientCreateDto.
```

The AI never writes to the database — it only prefills the registration form; a human
confirms before the patient record is created.

## HRM & Payroll module (Dapper ORM)

Alongside EF Core 8 (used for Patients, Pre-Authorizations, Appointments, Users), the
**Smart Hospital HRMS** module uses **Dapper ORM** (`IDbConnectionFactory` → `SqlConnection`
in `Data/DbConnectionFactory.cs`) with parameterized SQL and explicit transactions:

- **Schema (`database/05_hrm_tables.sql` & `HrmDbInitializer.cs`):**
  `Departments`, `Employees`, `Attendance` (`P`, `H`, `L`, `A`, `WO`, `HO` + `IsLate`,
  `OvertimeHours`), `LeaveRequests`, `SalarySettings`, `PayrollRuns`, and `Payslips`.
- **Leave → Attendance sync:** Approving a leave in `HrmService.DecideLeaveAsync`
  writes `L` (paid leave) or `A` (unpaid / loss of pay) directly into `Attendance` inside
  a SQL transaction.
- **Payroll pipeline:** `Draft` → `Computed` (`Lock attendance & compute` using
  `SalarySettings` for Basic/HRA/Special, OT, Night Allowance, PF, ESI, PT, TDS, LOP) →
  `Approved` → `Disbursed`, plus Bank CSV export and printable payslips.
- **AI Employee Onboarding:** `POST /api/hrm/employees/ai-extract-text` and
  `ai-extract-image` extract onboarding fields (OpenRouter/OpenAI vision or local regex
  fallback) to pre-fill the Add Employee modal.
- **Staff Self-Service (`/api/hrm/me/*`):** FrontDesk and Doctor roles can view their
  staff profile, punch in/out, apply/cancel leaves, and view approved payslips.

## Database provisioning

Two equivalent paths:

- **EF migrations**: `dotnet ef migrations add InitialCreate` + `dotnet ef database
  update`; the seeder then populates. The Fluent API in `AppDbContext` is the source
  of truth for schema.
- **Raw scripts** in `../database/`: 01 database, 02 tables/FKs/indexes/checks,
  03 idempotent seed (bcrypt hashes), 04 stored procedure + view, 05 HRM tables. Run in order.

`backend/docker-compose.yml` provides an optional local SQL Server 2022 container
(port 1433, sa / YourStrong!Passw0rd, named volume).

## Configuration

`appsettings.json` / `appsettings.Development.json`: connection string
(`MediCarePlusDb`), `Jwt` (key ≥ 32 chars, issuer `MediCarePlus.Api`, audience
`MediCarePlus.Client`, expiry), `OpenAI` (key, model, base URL, timeout), `Cors`
(allow-list, `http://localhost:5173`). Secrets belong in environment variables or a
secrets store, not in committed appsettings.

## Cross-cutting

- CORS restricted to the Vite origin, any header/method.
- Swagger in Development with a JWT bearer security definition (paste the login token).
- Global JSON error envelope with trace ids.
- Passwords: BCrypt (never logged, never returned).
- Data protection: cascade only within the patient's own records; user deletion
  nulls patient registrations (SET NULL) rather than destroying history.
