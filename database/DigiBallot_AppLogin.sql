/* =====================================================================================
   DigiBallot - limited application login (digiballot_app)

   The password is a SQLCMD variable and is NEVER stored in this file or in Git.

   Option A (recommended), PowerShell, from the repository root:
       sqlcmd -S localhost -E -i database\DigiBallot_AppLogin.sql -v AppPassword="Your#Strong1Pass"
     (use -S .\SQLEXPRESS for a named Express instance)

   Option B, SSMS:
       1. Query menu > SQLCMD Mode (must be ticked).
       2. Type this line at the very top of the editor window (do NOT save the file afterwards):
              :setvar AppPassword "Your#Strong1Pass"
       3. Execute (F5).

   Requirements:
     * SQL Server must allow "SQL Server and Windows Authentication mode" (see README.md).
     * Run DigiBallot.sql first. Run this script again every time DigiBallot.sql is re-run.

   What the login can do (principle of least privilege):
     * SELECT/INSERT/UPDATE/DELETE on master-data and identity tables.
     * EmailOtps: SELECT, INSERT, UPDATE (no DELETE).
     * VoterParticipation and AuditLogs: SELECT only.
     * Ballots and vw_ConstituencyResults: no rights at all.
     * EXECUTE on the 4 stored procedures, which reach Ballots, the view and AuditLogs
       through ownership chaining (all objects are owned by dbo).
   ===================================================================================== */

:on error exit

SET NOCOUNT ON;
GO

USE master;
GO

IF N'$(AppPassword)' = N''
    THROW 50100, N'AppPassword is empty. Pass -v AppPassword="..." or add :setvar AppPassword "..." at the top.', 1;
GO

/* Server login: create it, or reset its password if it already exists. */
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'digiballot_app')
    CREATE LOGIN digiballot_app
        WITH PASSWORD = N'$(AppPassword)',
             DEFAULT_DATABASE = DigiBallot,
             CHECK_POLICY = ON,
             CHECK_EXPIRATION = OFF;
ELSE
    ALTER LOGIN digiballot_app WITH PASSWORD = N'$(AppPassword)';
GO

USE DigiBallot;
GO

/* Database user mapped to the login. */
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'digiballot_app')
    CREATE USER digiballot_app FOR LOGIN digiballot_app WITH DEFAULT_SCHEMA = dbo;
GO

/* Master data and identity: full CRUD. */
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.Provinces           TO digiballot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.Cities              TO digiballot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.Constituencies      TO digiballot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.Users               TO digiballot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.Voters              TO digiballot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.VoterConstituencies TO digiballot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.PoliticalParties    TO digiballot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.Elections           TO digiballot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.Candidates          TO digiballot_app;
GRANT SELECT, INSERT, UPDATE, DELETE ON dbo.VoterEligibility    TO digiballot_app;

/* Settings (voter approval mode): read and updated by the administrator pages, never deleted. */
GRANT SELECT, INSERT, UPDATE ON dbo.AppSettings TO digiballot_app;

/* OTPs: no DELETE (old codes are cancelled by expiry, never removed by the app). */
GRANT SELECT, INSERT, UPDATE ON dbo.EmailOtps TO digiballot_app;

/* Read-only: the app cannot forge participation or edit the audit trail. */
GRANT SELECT ON dbo.VoterParticipation TO digiballot_app;
GRANT SELECT ON dbo.AuditLogs          TO digiballot_app;

/* Explicitly no access to ballots or the raw results view. */
DENY SELECT, INSERT, UPDATE, DELETE ON dbo.Ballots                TO digiballot_app;
DENY SELECT                         ON dbo.vw_ConstituencyResults TO digiballot_app;
DENY INSERT, UPDATE, DELETE         ON dbo.VoterParticipation     TO digiballot_app;
DENY INSERT, UPDATE, DELETE         ON dbo.AuditLogs              TO digiballot_app;

/* Stored procedures: the only way to write or count votes. */
GRANT EXECUTE ON dbo.sp_CastVote               TO digiballot_app;
GRANT EXECUTE ON dbo.sp_GetConstituencyResults TO digiballot_app;
GRANT EXECUTE ON dbo.sp_GetPartySeats          TO digiballot_app;
GRANT EXECUTE ON dbo.sp_GetTurnout             TO digiballot_app;
GO

PRINT N'Login and user digiballot_app are ready with limited permissions.';
GO
