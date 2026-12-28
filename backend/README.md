# MediCarePlus Backend

ASP.NET Core 8 Web API + EF Core 8 + Dapper ORM (HRM) + SQL Server + JWT authentication.
Roles: **Admin, Doctor, Patient, FrontDesk**.

## Prerequisites

- [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server 2019+ (local instance, or the docker-compose container below)
- EF CLI: `dotnet tool install --global dotnet-ef`

## 1. Restore & configure

```bash
cd backend
dotnet restore
```

Edit `src/Healthcare.Api/appsettings.Development.json`:

- `ConnectionStrings:DefaultConnection` — point at your SQL Server.
- `Jwt:Key` — any random string of **at least 32 characters** (dev default is provided; replace for anything real).
- `OpenAI:ApiKey` — optional; better, export `OPENAI_API_KEY` in the environment.

## 2. Database — two options

### Option A: EF Core migrations (recommended for development)

```bash
cd backend/src/Healthcare.Api

# create the initial migration (requires a reachable DB only on update, not on add)
dotnet ef migrations add InitialCreate

# apply it (creates MediCarePlusDb)
dotnet ef database update
```

The startup `DbSeeder` runs after `MigrateAsync` and creates the super-admin, a doctor, a
front-desk account, a patient login, 5 sample patients and 3 pre-authorizations when the
`Users` table is empty.

### Option B: raw SQL scripts

Run the scripts in `../database/` in order (`01` → `05`) against a new `MediCarePlusDb`
database (e.g. with SSMS or `sqlcmd`):

```bash
sqlcmd -S localhost -U sa -P 'YourStrong!Passw0rd' -i database/01_create_database.sql
sqlcmd -S localhost -U sa -P 'YourStrong!Passw0rd' -i database/02_tables.sql
sqlcmd -S localhost -U sa -P 'YourStrong!Passw0rd' -i database/03_seed_data.sql
sqlcmd -S localhost -U sa -P 'YourStrong!Passw0rd' -i database/04_stored_procedures.sql
sqlcmd -S localhost -U sa -P 'YourStrong!Passw0rd' -i database/05_hrm_tables.sql
```

If you use the raw scripts, the seeder detects existing users and skips.

### Optional: SQL Server 2022 container

```bash
cd backend
docker compose up -d          # SQL Server on localhost:1433, sa / YourStrong!Passw0rd
```

## 3. Run

```bash
cd backend/src/Healthcare.Api
dotnet run
```

The API listens on **http://localhost:5073** (fixed in `Properties/launchSettings.json`).
Swagger UI: `http://localhost:5073/swagger`. Health: `http://localhost:5073/health`.

CORS allows `http://localhost:5173` (Vite frontend).

## 4. Seeded logins

Log in via `POST /api/auth/login`, paste the returned token into Swagger's Authorize dialog.

## 5. AI registration

- `POST /api/ai-registration/extract-from-text` — always works (OpenAI when a key is set,
  otherwise a deterministic local regex parser).
- `POST /api/ai-registration/extract-from-image` — requires `OPENAI_API_KEY`
  (env var, or `OpenAI:ApiKey` in config). Without a key the endpoint returns a clear
  message and no prefill.

## Project layout

```
backend/
├── docker-compose.yml          # optional SQL Server 2022 dev container
├── MediCarePlus.sln
└── src/Healthcare.Api/
    ├── Program.cs               # DI, JWT, CORS, Swagger, policies, seeder
    ├── appsettings.json / appsettings.Development.json
    ├── Controllers/             # Auth, Patients, PreAuth, Dashboard, AiRegistration, Users, Hrm
    ├── Data/                   # AppDbContext, DbSeeder, DbConnectionFactory (Dapper), HrmDbInitializer
    ├── DTOs/                   # request/response contracts, validation attributes
    ├── Exceptions/              # mapped to HTTP statuses by the middleware
    ├── Middleware/              # global exception handler
    ├── Models/Entities/         # User, Patient, PreAuthorization, Appointment, DoctorProfile
    └── Services/               # business logic: Auth, Patients, PreAuth, Dashboard, Ai, Users, Hrm (Dapper)
```

See `../docs/API_CONTRACT.md` for every endpoint and `../docs/ARCHITECTURE.md` for the design.

## API summary

| Area | Notes |
|---|---|
| `/api/auth` | login, me, change-password |
| `/api/patients` | CRUD + search/paging; writes need FrontDesk/Admin |
| `/api/preauths` | draft → submit → approve/reject; decisions are Admin-only |
| `/api/dashboard/stats` | front-desk KPIs, gender split, 7-day trend |
| `/api/ai-registration` | text and image extraction to prefill registration |
| `/api/users` | admin-only user management |
| `/api/hrm` | Smart Hospital HRMS (Dapper ORM): dashboard, departments, employees, AI onboarding, attendance matrix, leaves, salary setup, payroll, staff self-service (`/me/*`) |
