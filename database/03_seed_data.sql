/* ============================================================
   MediCarePlus — 03_seed_data.sql
   Seed users, doctor profile, sample patients, pre-authorizations.
   Idempotent: only runs when Users is empty.
   Passwords (BCrypt cost 10, verified against BCrypt.Net-Next):
     admin@medicareplus.com    Admin@123
     doctor@medicareplus.com  Doctor@123
     frontdesk@medicareplus.com FrontDesk@123
     patient@medicareplus.com Patient@123
   ============================================================ */
USE MediCarePlusDb;
GO

/* ---------- Users (single guarded batch: RETURN exits the whole seed) ---------- */
IF EXISTS (SELECT 1 FROM dbo.Users)
BEGIN
    PRINT 'Users already present — seed skipped.';
    RETURN;
END

INSERT INTO dbo.Users (FullName, Email, PasswordHash, [Role], Phone, IsActive, CreatedAt) VALUES
(N'System Administrator', N'admin@medicareplus.com',
 N'$2b$10$CP66GU/8kV3WNXyhJYipd.ze6YuDx6Ao89soAX3qTf1iU8vimqj4q', N'Admin', N'+1-555-0100', 1, GETDATE()),
(N'Dr. Sarah Chen', N'doctor@medicareplus.com',
 N'$2b$10$IyNnl3UaBDjeU6DCReCi/uH3/5aPwc5aVN.SF65JFixQMSjUptq1W', N'Doctor', N'+1-555-0111', 1, GETDATE()),
(N'Ravi Kumar', N'frontdesk@medicareplus.com',
 N'$2b$10$GCrm5pkOzDBEPEUYDgxGy.3PmAyjr2u6SV8labLnO.2Pe3inNhU46', N'FrontDesk', N'+1-555-0122', 1, GETDATE()),
(N'John Doe', N'patient@medicareplus.com',
 N'$2b$10$yJ4mGK46Nqe3gEiyN7JMi.0EBaqtslNI9A1vHnGAMBQsjXh9hjuFy', N'Patient', N'+1-555-0133', 1, GETDATE());

DECLARE @AdminId     INT = (SELECT Id FROM dbo.Users WHERE Email = N'admin@medicareplus.com');
DECLARE @DoctorId    INT = (SELECT Id FROM dbo.Users WHERE Email = N'doctor@medicareplus.com');
DECLARE @FrontDeskId INT = (SELECT Id FROM dbo.Users WHERE Email = N'frontdesk@medicareplus.com');

/* ---------- Doctor profile ---------- */
INSERT INTO dbo.DoctorProfiles (UserId, Specialty, LicenseNumber, ConsultationFee)
VALUES (@DoctorId, N'Internal Medicine', N'LIC-MD-44821', 250.00);

/* ---------- Sample patients (IDs auto 1001+) ---------- */
INSERT INTO dbo.Patients
    (MRN, FirstName, LastName, DOB, Age, Gender, BloodGroup, Phone, Email, Address, City, [State], Zip,
     EmergencyContactName, EmergencyContactPhone, InsuranceProvider, InsuranceNumber,
     RegisteredBy, RegistrationDate, [Status])
VALUES
(N'MRN000101', N'John',  N'Doe',    '1985-03-14', 40, 1, N'O+', N'+1-555-0201', N'johndoe@example.com',
 N'12 Maple Street', N'Springfield', N'IL', N'62701', N'Jane Doe', N'+1-555-0202',
 N'BlueCross BlueShield', N'BCBS-884211', @FrontDeskId, DATEADD(DAY, -12, GETDATE()), 0),

(N'MRN000102', N'Maria', N'Garcia', '1992-07-22', 33, 2, N'A-', N'+1-555-0203', N'maria.garcia@example.com',
 N'45 Oak Avenue', N'Springfield', N'IL', N'62702', N'Luis Garcia', N'+1-555-0204',
 N'Aetna', N'AET-552903', @FrontDeskId, DATEADD(DAY, -5, GETDATE()), 0),

(N'MRN000103', N'Amit',  N'Sharma', '1978-11-03', 47, 1, N'B+', N'+1-555-0205', NULL,
 N'78 Pine Road', N'Decatur', N'IL', N'62521', N'Priya Sharma', N'+1-555-0206',
 N'UnitedHealth', N'UHC-117446', @AdminId, GETDATE(), 0),

(N'MRN000104', N'Emily', N'Watson', '2001-01-30', 24, 2, N'AB+', N'+1-555-0207', N'emily.watson@example.com',
 N'9 Birch Lane', N'Chatham', N'IL', N'62629', N'Mark Watson', N'+1-555-0208',
 N'Cigna', N'CIG-990312', @FrontDeskId, DATEADD(DAY, -2, GETDATE()), 0),

(N'MRN000105', N'Robert', N'Osei',  '1965-09-18', 60, 1, N'O-', N'+1-555-0209', NULL,
 N'301 Elm Court', N'Springfield', N'IL', N'62704', N'Grace Osei', N'+1-555-0210',
 N'BlueCross BlueShield', N'BCBS-443017', @FrontDeskId, DATEADD(DAY, -1, GETDATE()), 0);

/* ---------- Sample pre-authorizations ---------- */
INSERT INTO dbo.PreAuthorizations
    (PatientId, InsuranceProvider, PolicyNumber, RequestedProcedure, DiagnosisCode, EstimatedCost,
     DoctorName, RequestDate, [Status], Notes, DocumentRefs, DecidedBy, DecidedAt)
SELECT p.PatientId, N'BlueCross BlueShield', N'BCBS-884211', N'MRI - Lumbar Spine', N'M54.5', 1800.00,
       N'Dr. Sarah Chen', DATEADD(DAY, -6, GETDATE()), 1,
       N'Chronic lower back pain, conservative therapy failed.', N'referral.pdf;mri-order.pdf', NULL, NULL
FROM dbo.Patients p WHERE p.MRN = N'MRN000101';

INSERT INTO dbo.PreAuthorizations
    (PatientId, InsuranceProvider, PolicyNumber, RequestedProcedure, DiagnosisCode, EstimatedCost,
     DoctorName, RequestDate, [Status], Notes, DocumentRefs, DecidedBy, DecidedAt)
SELECT p.PatientId, N'Aetna', N'AET-552903', N'Appendectomy (Laparoscopic)', N'K35.80', 9500.00,
       N'Dr. Sarah Chen', DATEADD(DAY, -3, GETDATE()), 2,
       N'Urgent — approved same day.', N'er-report.pdf', N'admin@medicareplus.com', DATEADD(DAY, -2, GETDATE())
FROM dbo.Patients p WHERE p.MRN = N'MRN000102';

INSERT INTO dbo.PreAuthorizations
    (PatientId, InsuranceProvider, PolicyNumber, RequestedProcedure, DiagnosisCode, EstimatedCost,
     DoctorName, RequestDate, [Status], Notes, DocumentRefs, DecidedBy, DecidedAt)
SELECT p.PatientId, N'BlueCross BlueShield', N'BCBS-443017', N'Coronary Angiogram', N'I25.10', 4200.00,
       N'Dr. Sarah Chen', DATEADD(DAY, -1, GETDATE()), 0,
       N'Draft — awaiting cardiology consult notes.', N'ecg.pdf', NULL, NULL
FROM dbo.Patients p WHERE p.MRN = N'MRN000105';
GO

PRINT 'Seed complete: 4 users, 1 doctor profile, 5 patients, 3 pre-authorizations.';
GO

/* ---------- Sample appointments (doctor user id resolved above) ---------- */
DECLARE @DoctorUserId INT = (SELECT Id FROM dbo.Users WHERE Email = N'doctor@medicareplus.com');
DECLARE @PatJohn INT   = (SELECT PatientId FROM dbo.Patients WHERE MRN = N'MRN000101');
DECLARE @PatMaria INT  = (SELECT PatientId FROM dbo.Patients WHERE MRN = N'MRN000102');
DECLARE @PatAmit INT   = (SELECT PatientId FROM dbo.Patients WHERE MRN = N'MRN000103');
DECLARE @PatLena INT   = (SELECT PatientId FROM dbo.Patients WHERE MRN = N'MRN000104');
DECLARE @PatOmar INT   = (SELECT PatientId FROM dbo.Patients WHERE MRN = N'MRN000105');

INSERT INTO dbo.Appointments (PatientId, DoctorId, Date, TimeSlot, Status, Reason, CreatedAt) VALUES
(@PatJohn,  @DoctorUserId, CAST(GETDATE() AS date),              '09:00-09:30', 0, N'Annual health check-up', GETDATE()),
(@PatMaria, @DoctorUserId, CAST(GETDATE() AS date),              '10:00-10:30', 0, N'Follow-up: blood pressure review', GETDATE()),
(@PatAmit,  @DoctorUserId, CAST(GETDATE() AS date),              '11:30-12:00', 0, N'Diabetes consultation', GETDATE()),
(@PatJohn,  @DoctorUserId, DATEADD(day, -7, CAST(GETDATE() AS date)), '09:00-09:30', 1, N'Lab results review', GETDATE()),
(@PatLena,  @DoctorUserId, DATEADD(day, -3, CAST(GETDATE() AS date)), '14:00-14:30', 1, N'Cardiology follow-up', GETDATE()),
(@PatOmar,  @DoctorUserId, DATEADD(day,  2, CAST(GETDATE() AS date)), '15:00-15:30', 0, N'Ortho consultation', GETDATE());

/* Link the demo patient login to patient row 1001 so /mine endpoints resolve. */
UPDATE dbo.Patients SET Email = N'patient@medicareplus.com' WHERE PatientId = @PatJohn;
