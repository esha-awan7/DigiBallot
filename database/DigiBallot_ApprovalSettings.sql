/* =====================================================================================
   DigiBallot - upgrade for an EXISTING database: voter approval settings

   Adds what the Instant / After a delay / Manual approval feature needs:
     1. Users.EmailVerifiedAt   (when the OTP was verified)
     2. dbo.AppSettings         (stores the administrator's chosen approval mode and delay)
     3. Permission for the limited application login digiballot_app on AppSettings

   Nothing is dropped or deleted: all voters, elections and votes stay exactly as they are.
   Safe to run more than once. The default mode is Manual (the original behaviour).

   How to run (SSMS, Windows Authentication, NOT as digiballot_app):
     1. File > Open > this file.
     2. Make sure the database dropdown (top-left) shows DigiBallot, or leave the USE line below.
     3. Press F5.

   Run this BEFORE you start the new version of the website.
   (A fresh install does not need this file: database\DigiBallot.sql already contains these changes.)
   ===================================================================================== */

USE DigiBallot;
GO

SET NOCOUNT ON;
GO

/* 1. Users.EmailVerifiedAt (existing voters keep NULL: the administrator approves them manually). */
IF COL_LENGTH(N'dbo.Users', N'EmailVerifiedAt') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD EmailVerifiedAt DATETIME2(0) NULL;
    PRINT N'Added column dbo.Users.EmailVerifiedAt.';
END
ELSE
    PRINT N'Column dbo.Users.EmailVerifiedAt already exists.';
GO

/* 2. dbo.AppSettings and its default rows. */
IF OBJECT_ID(N'dbo.AppSettings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppSettings
    (
        SettingKey    NVARCHAR(50)  NOT NULL CONSTRAINT PK_AppSettings PRIMARY KEY,
        SettingValue  NVARCHAR(200) NOT NULL,
        UpdatedAt     DATETIME2(0)  NOT NULL CONSTRAINT DF_AppSettings_UpdatedAt DEFAULT (SYSUTCDATETIME())
    );
    PRINT N'Created table dbo.AppSettings.';
END
ELSE
    PRINT N'Table dbo.AppSettings already exists.';
GO

IF NOT EXISTS (SELECT 1 FROM dbo.AppSettings WHERE SettingKey = N'ApprovalMode')
    INSERT INTO dbo.AppSettings (SettingKey, SettingValue) VALUES (N'ApprovalMode', N'Manual');

IF NOT EXISTS (SELECT 1 FROM dbo.AppSettings WHERE SettingKey = N'ApprovalDelayMinutes')
    INSERT INTO dbo.AppSettings (SettingKey, SettingValue) VALUES (N'ApprovalDelayMinutes', N'2');
GO

/* 3. Permission for the website's limited login (skipped if that login has not been created). */
IF DATABASE_PRINCIPAL_ID(N'digiballot_app') IS NOT NULL
BEGIN
    GRANT SELECT, INSERT, UPDATE ON dbo.AppSettings TO digiballot_app;
    PRINT N'Granted SELECT, INSERT, UPDATE on dbo.AppSettings to digiballot_app.';
END
ELSE
    PRINT N'User digiballot_app not found: run DigiBallot_AppLogin.sql (it now includes this permission).';
GO

PRINT N'Approval settings upgrade finished.';
GO
