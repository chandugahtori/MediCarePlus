# MediCarePlus — API Contract

Base URL (dev): `http://localhost:5073`. All endpoints are JSON unless noted.
Authentication: `Authorization: Bearer <token>` obtained from `POST /api/auth/login`.

Roles: `Admin`, `Doctor`, `Patient`, `FrontDesk`.
"Any authenticated" = any of the four roles with a valid token.

Error envelope (all non-2xx):

```json
{ "status": 400, "error": "human-readable message", "traceId": "0HN7..." }
```

Common statuses: 400 validation/bad input, 401 bad/missing token, 403 role or deactivated,
404 not found, 409 invalid state transition, 502 external AI failure.

Paged list envelope:

```json
{ "items": [ ... ], "page": 1, "pageSize": 10, "totalCount": 57,
  "totalPages": 6, "hasNext": true, "hasPrevious": false }
```

Enums as strings in payloads: patient status `Active|Inactive|Deceased`; gender
`Unknown|Male|Female|Other`; pre-auth status `Draft|Pending|Approved|Rejected`.
Money is decimal with 2 places. Dates are ISO-8601; `DOB` is `YYYY-MM-DD`.

---

## 1. Auth

### POST /api/auth/login — public
Login and receive a JWT carrying `sub` (user id), `email`, `name` and `role` claims.
Expires per config (`Jwt:ExpiryMinutes`, default 120).

Request:

```json
{ "email": "frontdesk@medicareplus.com", "password": "FrontDesk@123" }
```

Response 200:

```json
{
  "token": "eyJhbGciOiJIUzI1NiIs...",
  "expiresAt": "2026-12-09T22:32:11Z",
  "user": {
    "id": 3, "fullName": "Ravi Kumar", "email": "frontdesk@medicareplus.com",
    "role": "FrontDesk", "phone": "+1-555-0122", "isActive": true,
    "createdAt": "2026-12-01T10:00:00", "doctorProfile": null
  }
}
```

Errors: 401 `Invalid email or password.`, 403 `This account is deactivated...`

### GET /api/auth/me — any authenticated
Response 200: the `user` object shown above.

### PUT /api/auth/change-password — any authenticated
Request: `{ "currentPassword": "FrontDesk@123", "newPassword": "NewP@ss456" }`
Response 200: `{ "message": "Password changed successfully." }`
Errors: 401 wrong current password, 400 same password.

---

## 2. Patients

### GET /api/patients — any authenticated
Query params: `page` (default 1), `pageSize` (1–100, default 10), `search`
(matches name, MRN, phone, email), `status` (`Active|Inactive|Deceased`), `city`,
`sortBy` (`Name|MRN|RegistrationDate`, default newest first), `descending`.

Response 200 (paged `PatientResponseDto`):

```json
{
  "items": [
    {
      "patientId": 1005, "mrn": "MRN000105",
      "firstName": "Robert", "lastName": "Osei", "dob": "1965-09-18", "age": 60,
      "gender": "Male", "bloodGroup": "O-", "phone": "+1-555-0209", "email": null,
      "address": "301 Elm Court", "city": "Springfield", "state": "IL", "zip": "62704",
      "emergencyContactName": "Grace Osei", "emergencyContactPhone": "+1-555-0210",
      "insuranceProvider": "BlueCross BlueShield", "insuranceNumber": "BCBS-443017",
      "registeredByName": "Ravi Kumar", "registrationDate": "2026-12-08T14:12:00",
      "status": "Active", "preAuthCount": 1
    }
  ],
  "page": 1, "pageSize": 10, "totalCount": 5
}
```

### GET /api/patients/{id} — any authenticated
Response 200: single `PatientResponseDto` as above. 404 if unknown id.

### GET /api/patients/mrn/{mrn} — any authenticated
Lookup by exact MRN (case-insensitive). Response: `PatientResponseDto`; 404 if absent.

### POST /api/patients — FrontDesk, Admin
Registers a patient; MRN and `registeredBy` are assigned server-side.

Request (`PatientCreateDto`):

```json
{
  "firstName": "Ananya", "lastName": "Iyer", "dob": "1990-04-12", "gender": "Female",
  "bloodGroup": "B+", "phone": "+1-555-0301", "email": "ananya.iyer@example.com",
  "address": "5 Cedar Close", "city": "Springfield", "state": "IL", "zip": "62711",
  "emergencyContactName": "Vikram Iyer", "emergencyContactPhone": "+1-555-0302",
  "insuranceProvider": "Aetna", "insuranceNumber": "AET-772010",
  "status": "Active"
}
```

Required: `firstName`, `lastName`, `dob`, `gender`, `phone`, `city`. Optional: `age`
(computed from DOB when omitted), everything else. 400 if DOB is in the future or before 1900.
Response 201: the created `PatientResponseDto` (with new MRN, e.g. `MRN000106`).

### PUT /api/patients/{id} — FrontDesk, Admin
Request: `PatientUpdateDto` — same fields as create. Response 200: updated patient.

### DELETE /api/patients/{id} — Admin
Deletes the patient (pre-auths cascade). Response 204. 404 if unknown.

---

## 3. Pre-authorizations

### POST /api/preauths — FrontDesk, Admin
Initiate a DRAFT. `policyNumber` falls back to the patient's insurance number when omitted.

Request:

```json
{
  "patientId": 1005,
  "insuranceProvider": "BlueCross BlueShield",
  "policyNumber": "BCBS-443017",
  "requestedProcedure": "Coronary Angiogram",
  "diagnosisCode": "I25.10",
  "estimatedCost": 4200.00,
  "doctorName": "Dr. Sarah Chen",
  "notes": "Cardiology consult attached.",
  "documentRefs": "ecg.pdf;referral.pdf"
}
```

Response 201 (`PreAuthResponseDto`):

```json
{
  "id": 4, "patientId": 1005, "patientName": "Robert Osei", "mrn": "MRN000105",
  "insuranceProvider": "BlueCross BlueShield", "policyNumber": "BCBS-443017",
  "requestedProcedure": "Coronary Angiogram", "diagnosisCode": "I25.10",
  "estimatedCost": 4200.00, "doctorName": "Dr. Sarah Chen",
  "requestDate": "2026-12-09T20:40:00", "status": "Draft",
  "notes": "Cardiology consult attached.", "documentRefs": "ecg.pdf;referral.pdf",
  "decidedBy": null, "decidedAt": null, "createdAt": "2026-12-09T20:40:00"
}
```

404 if `patientId` unknown.

### POST /api/preauths/{id}/submit — FrontDesk, Admin
Draft → Pending. Response 200: updated `PreAuthResponseDto`.
409 when not in Draft (e.g. `Only Draft pre-authorizations can be submitted; this one is Approved.`).

### POST /api/preauths/{id}/approve — Admin
Optional body: `{ "reason": "Insurer confirmed." }` (appended to notes).
Response 200: `PreAuthResponseDto` with `status: "Approved"`, `decidedBy`, `decidedAt`.
409 when already decided.

### POST /api/preauths/{id}/reject — Admin
Body (reason REQUIRED): `{ "reason": "Insufficient documentation." }`
Response 200: `PreAuthResponseDto` with `status: "Rejected"`. 400 when reason is missing.

### GET /api/preauths — any authenticated
Query: `page`, `pageSize`, `status` (`Draft|Pending|Approved|Rejected`), `patientId`,
`search` (MRN, patient name, procedure, insurer, ICD-10). Response 200: paged
`PreAuthResponseDto`.

### GET /api/preauths/{id} — any authenticated
Response 200: single `PreAuthResponseDto`.

---

## 4. Dashboard

### GET /api/dashboard/stats — any authenticated
Front-desk KPI block.

Response 200:

```json
{
  "totalPatients": 5, "activePatients": 5,
  "registrationsToday": 1, "registrationsThisWeek": 3,
  "pendingPreAuths": 1, "approvedPreAuths": 1, "rejectedPreAuths": 0, "draftPreAuths": 1,
  "pendingPreAuthValue": 1800.00,
  "genderSplit": [
    { "gender": "Male", "count": 3, "percentage": 60.0 },
    { "gender": "Female", "count": 2, "percentage": 40.0 }
  ],
  "recentRegistrations": [
    { "patientId": 1005, "mrn": "MRN000105", "fullName": "Robert Osei",
      "phone": "+1-555-0209", "city": "Springfield",
      "registrationDate": "2026-12-08T14:12:00", "status": "Active",
      "registeredByName": "Ravi Kumar" }
  ],
  "registrationTrend7Days": [
    { "date": "2026-12-03T00:00:00", "count": 0 },
    { "date": "2026-12-04T00:00:00", "count": 1 },
    { "date": "2026-12-09T00:00:00", "count": 1 }
  ]
}
```

---

## 5. AI registration

### POST /api/ai-registration/extract-from-text — FrontDesk, Admin, Doctor
Deterministic local parser; OpenAI (gpt-4o-mini) used when a key is configured.

Request: `{ "text": "Name: Ananya Iyer, DOB 12/04/1990, Female, phone +1-555-0301, ananya.iyer@example.com, Address: 5 Cedar Close, Springfield IL 62711, Insurance: Aetna Policy AET-772010, Blood group B+" }`

Response 200:

```json
{
  "prefill": {
    "firstName": "Ananya", "lastName": "Iyer", "dob": "1990-04-12", "age": 36,
    "gender": "Female", "bloodGroup": "B+", "phone": "+1-555-0301",
    "email": "ananya.iyer@example.com", "address": "5 Cedar Close",
    "city": "Springfield", "state": "IL", "zip": "62711",
    "emergencyContactName": null, "emergencyContactPhone": null,
    "insuranceProvider": "Aetna", "insuranceNumber": "AET-772010"
  },
  "source": "LocalParser",
  "model": null,
  "message": "OPENAI_API_KEY is not set; extracted with the local text parser. Verify all fields.",
  "warnings": []
}
```

`source` is `OpenAI` (with `model: "gpt-4o-mini"`) or `LocalParser`.

### POST /api/ai-registration/extract-from-image — FrontDesk, Admin, Doctor
Multipart form: field `image`, image content type, max 8 MB. Requires `OPENAI_API_KEY`.
Response 200: same shape as above with `source: "OpenAI"`.
Without a key: `source: "None"`, empty `prefill`, and a clear `message` telling the
front desk to set the key, use text extraction, or type the details — HTTP 200 so the
UI can show guidance. 400 for missing/non-image file; hard AI failures surface as 500
with a readable message.

---

## 6. Users (Admin only)

### GET /api/users
Query: `page`, `pageSize`, `role` (Admin|Doctor|Patient|FrontDesk), `search`.
Response 200: paged `UserResponseDto` (same shape as the login `user` object).

### GET /api/users/{id}
Response 200: `UserResponseDto`; 404 unknown.

### POST /api/users
Request:

```json
{
  "fullName": "Dr. Peter Owusu", "email": "peter.owusu@medicareplus.com",
  "password": "Doctor@456", "role": "Doctor", "phone": "+1-555-0140",
  "specialty": "Cardiology", "licenseNumber": "LIC-MD-90211", "consultationFee": 300.00
}
```

`specialty` and `licenseNumber` are required when `role` is `Doctor`; for other roles
they are ignored. Response 201: created `UserResponseDto` including `doctorProfile`.
409 when the email already exists.

### PUT /api/users/{id}
Request: `{ "fullName": "Dr. Peter Owusu", "phone": "+1-555-0141", "isActive": true }`
Response 200: updated user.

### POST /api/users/{id}/reset-password
Request: `{ "newPassword": "Doctor@789" }`
Response 200: `{ "message": "Password reset successfully." }`

---

## 7. Health

### GET /health — public
`{ "status": "healthy", "time": "2026-12-09T15:02:33Z" }`

---

## Role matrix

| Endpoint | Admin | Doctor | FrontDesk | Patient | Anonymous |
|---|---|---|---|---|---|
| POST /api/auth/login | ✓ | ✓ | ✓ | ✓ | ✓ |
| GET/PUT /api/auth/me, change-password | ✓ | ✓ | ✓ | ✓ | — |
| GET /api/patients (all reads) | ✓ | ✓ | ✓ | ✓ | — |
| POST/PUT /api/patients | ✓ | — | ✓ | — | — |
| DELETE /api/patients/{id} | ✓ | — | — | — | — |
| POST/submit /api/preauths | ✓ | — | ✓ | — | — |
| approve/reject /api/preauths | ✓ | — | — | — | — |
| GET /api/dashboard/stats | ✓ | ✓ | ✓ | ✓ | — |
| POST /api/ai-registration/* | ✓ | ✓ | ✓ | — | — |
| ALL /api/users | ✓ | — | — | — | — |
| GET /health | ✓ | ✓ | ✓ | ✓ | ✓ |

## Route aliases & additions (React app alignment)

- `GET /api/dashboard/frontdesk` — alias of `GET /api/dashboard/stats` (same payload).
- Pre-auth routes are `api/preauth` (not `api/preauths`):
  - `GET /api/preauth` (also `GET /api/preauth/mine` for the Patient role, resolved by email)
  - `POST /api/preauth` (draft), `POST|PUT /api/preauth/{id}/submit|approve|reject`
  - `status=Submitted` is accepted as an alias for `Pending`.
- Appointments (new):
  - `GET /api/appointments` — paged list; filters `date`, `doctorId`, `patientId`. Patients see only their own.
  - `GET /api/appointments/mine` — patient's or doctor's own appointments.
  - `POST /api/appointments` (FrontDesk/Admin/Doctor) — body `{ patientId, doctorId, date, timeSlot, reason }`.

---

## 8. Smart Hospital HRMS (Dapper ORM) — `/api/hrm`

### Admin Endpoints (`Admin` only, except `GET /departments`)
- `GET /api/hrm/dashboard` — present/leave/absent KPIs, department attendance bars, needs-attention list.
- `GET /api/hrm/departments` (`Admin, FrontDesk, Doctor`) · `POST / PUT / DELETE /api/hrm/departments/{id}` (`Admin`).
- `GET /api/hrm/employees` · `GET / POST / PUT / DELETE /api/hrm/employees/{id}`.
- `POST /api/hrm/employees/ai-extract-text` · `POST /api/hrm/employees/ai-extract-image` — AI pre-fill for employee onboarding.
- `GET /api/hrm/attendance/matrix?month=YYYY-MM&departmentId=&search=` — 1–31 monthly grid (`P`, `H`, `L`, `A`, `WO`, `HO`).
- `PUT /api/hrm/attendance/regularize` — update single cell `{ employeeId, date, status }`.
- `GET /api/hrm/attendance/template?month=YYYY-MM` · `POST /api/hrm/attendance/import` (CSV).
- `GET /api/hrm/leaves` · `PUT /api/hrm/leaves/{id}/approve` · `PUT /api/hrm/leaves/{id}/reject` (approve syncs `L` or `A` to `Attendance`).
- `GET / PUT /api/hrm/salary-setup` · `POST /api/hrm/salary-setup/reset`.
- `GET /api/hrm/payroll?month=YYYY-MM` · `POST /api/hrm/payroll/compute?month=YYYY-MM` · `PUT /api/hrm/payroll/{id}/approve|disburse` · `GET /api/hrm/payroll/{id}/export-csv`.

### Staff Self-Service (`Admin`, `FrontDesk`, `Doctor`)
- `GET /api/hrm/me` — linked employee profile.
- `GET /api/hrm/me/attendance` · `POST /api/hrm/me/check-in` · `POST /api/hrm/me/check-out`.
- `GET /api/hrm/me/leaves` · `POST /api/hrm/me/leaves` · `PUT /api/hrm/me/leaves/{id}/cancel`.
- `GET /api/hrm/me/payslips` — approved/disbursed payslips for the logged-in employee.
