/* ============================================================
   MediCarePlus — 01_create_database.sql
   Creates the database. Safe to re-run.
   ============================================================ */
IF DB_ID(N'MediCarePlusDb') IS NULL
BEGIN
    CREATE DATABASE MediCarePlusDb;
    PRINT 'Database MediCarePlusDb created.';
END
ELSE
    PRINT 'Database MediCarePlusDb already exists — skipping.';
GO

USE MediCarePlusDb;
GO
