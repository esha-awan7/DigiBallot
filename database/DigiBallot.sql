/* =====================================================================================
   DigiBallot - complete database script (database-first source of truth)
   UET Lahore, Department of Data Science, Section A, Spring 2026

   Creates: database DigiBallot, 14 tables plus the AppSettings table, constraints, indexes, 1 view,
            4 stored procedures, 3 triggers and the fictional sample data.

   WARNING: if a database named DigiBallot already exists it is DROPPED and rebuilt.
            After running this script, run DigiBallot_AppLogin.sql again
            (dropping the database also drops the digiballot_app database user).

   Run in SSMS as a Windows administrator of your SQL Server instance (F5).
   All data is sample data. This is not for real elections.
   ===================================================================================== */

SET NOCOUNT ON;
GO

USE master;
GO

/* Rebuild from scratch: drop the old copy if present. */
IF DB_ID(N'DigiBallot') IS NOT NULL
BEGIN
    ALTER DATABASE DigiBallot SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE DigiBallot;
END;
GO

CREATE DATABASE DigiBallot;
GO

USE DigiBallot;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

/* =====================================================================================
   1. GEOGRAPHY
   ===================================================================================== */

/* Provinces: sample provinces and territories. */
CREATE TABLE dbo.Provinces
(
    ProvinceId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Provinces PRIMARY KEY,
    ProvinceName  NVARCHAR(50)      NOT NULL CONSTRAINT UQ_Provinces_ProvinceName UNIQUE,
    ProvinceCode  NVARCHAR(5)       NOT NULL CONSTRAINT UQ_Provinces_ProvinceCode UNIQUE
);
GO

/* Cities: each city belongs to one province. */
CREATE TABLE dbo.Cities
(
    CityId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Cities PRIMARY KEY,
    ProvinceId  INT               NOT NULL CONSTRAINT FK_Cities_Provinces REFERENCES dbo.Provinces (ProvinceId),
    CityName    NVARCHAR(60)      NOT NULL,
    CONSTRAINT UQ_Cities_ProvinceId_CityName UNIQUE (ProvinceId, CityName)
);
GO

/* Constituencies (halqa): each belongs to one main city. Code prefix must equal the type. */
CREATE TABLE dbo.Constituencies
(
    ConstituencyId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Constituencies PRIMARY KEY,
    CityId            INT               NOT NULL CONSTRAINT FK_Constituencies_Cities REFERENCES dbo.Cities (CityId),
    Code              NVARCHAR(20)      NOT NULL CONSTRAINT UQ_Constituencies_Code UNIQUE,
    ConstituencyType  NVARCHAR(5)       NOT NULL CONSTRAINT CK_Constituencies_Type CHECK (ConstituencyType IN (N'NA', N'PA', N'Local')),
    CONSTRAINT CK_Constituencies_CodePrefix CHECK (Code LIKE ConstituencyType + N'-%'),
    /* Target of the composite foreign key from VoterConstituencies. */
    CONSTRAINT UQ_Constituencies_ConstituencyId_ConstituencyType UNIQUE (ConstituencyId, ConstituencyType)
);
GO

/* =====================================================================================
   2. IDENTITY AND ACCESS
   ===================================================================================== */

/* Users: login accounts for both roles. Email is unique and case-insensitive. */
CREATE TABLE dbo.Users
(
    UserId           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users PRIMARY KEY,
    FullName         NVARCHAR(100)     NOT NULL,
    Email            NVARCHAR(254) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL CONSTRAINT UQ_Users_Email UNIQUE,
    PasswordHash     NVARCHAR(256)     NOT NULL,
    Role             NVARCHAR(10)      NOT NULL CONSTRAINT CK_Users_Role CHECK (Role IN (N'Admin', N'Voter')),
    IsEmailVerified  BIT               NOT NULL CONSTRAINT DF_Users_IsEmailVerified DEFAULT (0),
    CreatedAt        DATETIME2(0)      NOT NULL CONSTRAINT DF_Users_CreatedAt DEFAULT (SYSUTCDATETIME()),
    EmailVerifiedAt  DATETIME2(0)      NULL,   -- when the OTP was verified; used by the "approve after a delay" setting
    CONSTRAINT CK_Users_Email CHECK (Email LIKE N'%_@_%._%')
);
GO

/* Voters: one voter profile per voter user. */
CREATE TABLE dbo.Voters
(
    VoterId           INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Voters PRIMARY KEY,
    UserId            INT               NOT NULL CONSTRAINT FK_Voters_Users REFERENCES dbo.Users (UserId),
    SampleCnic        NVARCHAR(15)      NOT NULL,
    UnionCouncil      NVARCHAR(60)      NOT NULL,
    PollingStationNo  NVARCHAR(20)      NOT NULL,
    ApprovalStatus    NVARCHAR(10)      NOT NULL CONSTRAINT DF_Voters_ApprovalStatus DEFAULT (N'Pending'),
    CONSTRAINT UQ_Voters_UserId UNIQUE (UserId),
    CONSTRAINT UQ_Voters_SampleCnic UNIQUE (SampleCnic),
    CONSTRAINT CK_Voters_SampleCnic CHECK (SampleCnic LIKE N'[0-9][0-9][0-9][0-9][0-9]-[0-9][0-9][0-9][0-9][0-9][0-9][0-9]-[0-9]'),
    CONSTRAINT CK_Voters_ApprovalStatus CHECK (ApprovalStatus IN (N'Pending', N'Approved', N'Rejected'))
);
GO

/* VoterConstituencies: one NA and one PA constituency per voter.
   The composite foreign key makes an NA slot pointing at a PA constituency impossible. */
CREATE TABLE dbo.VoterConstituencies
(
    VoterId           INT         NOT NULL CONSTRAINT FK_VoterConstituencies_Voters REFERENCES dbo.Voters (VoterId) ON DELETE CASCADE,
    ConstituencyType  NVARCHAR(5) NOT NULL CONSTRAINT CK_VoterConstituencies_Type CHECK (ConstituencyType IN (N'NA', N'PA')),
    ConstituencyId    INT         NOT NULL,
    CONSTRAINT PK_VoterConstituencies PRIMARY KEY (VoterId, ConstituencyType),
    CONSTRAINT FK_VoterConstituencies_Constituencies FOREIGN KEY (ConstituencyId, ConstituencyType)
        REFERENCES dbo.Constituencies (ConstituencyId, ConstituencyType)
);
GO

/* EmailOtps: one row per OTP issued. Only the HMAC hash is stored, never the code. */
CREATE TABLE dbo.EmailOtps
(
    OtpId         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_EmailOtps PRIMARY KEY,
    UserId        INT               NOT NULL CONSTRAINT FK_EmailOtps_Users REFERENCES dbo.Users (UserId) ON DELETE CASCADE,
    OtpHash       VARCHAR(64)       NOT NULL,
    ExpiresAt     DATETIME2(0)      NOT NULL,
    IsUsed        BIT               NOT NULL CONSTRAINT DF_EmailOtps_IsUsed DEFAULT (0),
    AttemptCount  INT               NOT NULL CONSTRAINT DF_EmailOtps_AttemptCount DEFAULT (0),
    CONSTRAINT CK_EmailOtps_AttemptCount CHECK (AttemptCount >= 0)
);
GO

/* =====================================================================================
   3. ELECTION CORE
   ===================================================================================== */

/* PoliticalParties: fictional parties with a text symbol name. */
CREATE TABLE dbo.PoliticalParties
(
    PartyId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PoliticalParties PRIMARY KEY,
    PartyName  NVARCHAR(100)     NOT NULL CONSTRAINT UQ_PoliticalParties_PartyName UNIQUE,
    Symbol     NVARCHAR(50)      NOT NULL
);
GO

/* Elections: National or Provincial; status moves Upcoming -> Active -> Closed (manually). */
CREATE TABLE dbo.Elections
(
    ElectionId    INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Elections PRIMARY KEY,
    Title         NVARCHAR(150)     NOT NULL,
    ElectionType  NVARCHAR(10)      NOT NULL CONSTRAINT CK_Elections_Type CHECK (ElectionType IN (N'National', N'Provincial')),
    StartDate     DATETIME2(0)      NOT NULL,
    EndDate       DATETIME2(0)      NOT NULL,
    Status        NVARCHAR(10)      NOT NULL CONSTRAINT DF_Elections_Status DEFAULT (N'Upcoming'),
    CONSTRAINT CK_Elections_Dates CHECK (EndDate > StartDate),
    CONSTRAINT CK_Elections_Status CHECK (Status IN (N'Upcoming', N'Active', N'Closed'))
);
GO

/* Candidates: a person standing in one constituency of one election. PartyId NULL = independent. */
CREATE TABLE dbo.Candidates
(
    CandidateId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Candidates PRIMARY KEY,
    ElectionId      INT               NOT NULL CONSTRAINT FK_Candidates_Elections REFERENCES dbo.Elections (ElectionId),
    ConstituencyId  INT               NOT NULL CONSTRAINT FK_Candidates_Constituencies REFERENCES dbo.Constituencies (ConstituencyId),
    PartyId         INT               NULL     CONSTRAINT FK_Candidates_PoliticalParties REFERENCES dbo.PoliticalParties (PartyId),
    FullName        NVARCHAR(100)     NOT NULL,
    ScrutinyStatus  NVARCHAR(10)      NOT NULL CONSTRAINT DF_Candidates_ScrutinyStatus DEFAULT (N'Pending'),
    CONSTRAINT CK_Candidates_ScrutinyStatus CHECK (ScrutinyStatus IN (N'Pending', N'Approved', N'Rejected')),
    CONSTRAINT UQ_Candidates_ElectionId_ConstituencyId_FullName UNIQUE (ElectionId, ConstituencyId, FullName),
    /* Target of the composite foreign key from Ballots. */
    CONSTRAINT UQ_Candidates_ElectionId_CandidateId UNIQUE (ElectionId, CandidateId)
);
GO

/* VoterEligibility: which voter may vote in which election. */
CREATE TABLE dbo.VoterEligibility
(
    VoterId     INT NOT NULL CONSTRAINT FK_VoterEligibility_Voters REFERENCES dbo.Voters (VoterId) ON DELETE CASCADE,
    ElectionId  INT NOT NULL CONSTRAINT FK_VoterEligibility_Elections REFERENCES dbo.Elections (ElectionId) ON DELETE CASCADE,
    CONSTRAINT PK_VoterEligibility PRIMARY KEY (VoterId, ElectionId)
);
GO

/* =====================================================================================
   4. VOTING (the privacy split)
   ===================================================================================== */

/* VoterParticipation: records THAT a voter voted. No timestamp and no candidate, on purpose. */
CREATE TABLE dbo.VoterParticipation
(
    ParticipationId  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_VoterParticipation PRIMARY KEY,
    VoterId          INT               NOT NULL CONSTRAINT FK_VoterParticipation_Voters REFERENCES dbo.Voters (VoterId),
    ElectionId       INT               NOT NULL CONSTRAINT FK_VoterParticipation_Elections REFERENCES dbo.Elections (ElectionId),
    /* The duplicate-vote guard. */
    CONSTRAINT UQ_VoterParticipation_VoterId_ElectionId UNIQUE (VoterId, ElectionId),
    /* Only an eligible voter can have a participation row. */
    CONSTRAINT FK_VoterParticipation_VoterEligibility FOREIGN KEY (VoterId, ElectionId)
        REFERENCES dbo.VoterEligibility (VoterId, ElectionId)
);
GO

/* Ballots: records WHAT was voted. No voter column, on purpose. */
CREATE TABLE dbo.Ballots
(
    BallotId     INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Ballots PRIMARY KEY,
    ElectionId   INT               NOT NULL CONSTRAINT FK_Ballots_Elections REFERENCES dbo.Elections (ElectionId),
    CandidateId  INT               NOT NULL,
    CastAt       DATETIME2(0)      NOT NULL CONSTRAINT DF_Ballots_CastAt DEFAULT (SYSUTCDATETIME()),
    /* The candidate must belong to the same election. */
    CONSTRAINT FK_Ballots_Candidates FOREIGN KEY (ElectionId, CandidateId)
        REFERENCES dbo.Candidates (ElectionId, CandidateId)
);
GO

/* =====================================================================================
   5. AUDIT
   ===================================================================================== */

/* AuditLogs: written only by the audit triggers. ChangedBy NULL = change made outside the app. */
CREATE TABLE dbo.AuditLogs
(
    LogId      INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_AuditLogs PRIMARY KEY,
    TableName  NVARCHAR(50)      NOT NULL,
    Action     NVARCHAR(10)      NOT NULL CONSTRAINT CK_AuditLogs_Action CHECK (Action IN (N'Insert', N'Update', N'Delete')),
    ChangedBy  INT               NULL     CONSTRAINT FK_AuditLogs_Users REFERENCES dbo.Users (UserId),
    ChangedAt  DATETIME2(0)      NOT NULL CONSTRAINT DF_AuditLogs_ChangedAt DEFAULT (SYSUTCDATETIME()),
    Details    NVARCHAR(MAX)     NOT NULL
);
GO

/* =====================================================================================
   5b. SETTINGS
   ===================================================================================== */

/* AppSettings: administrator-controlled settings (voter approval mode and delay). Key/value rows. */
CREATE TABLE dbo.AppSettings
(
    SettingKey    NVARCHAR(50)  NOT NULL CONSTRAINT PK_AppSettings PRIMARY KEY,
    SettingValue  NVARCHAR(200) NOT NULL,
    UpdatedAt     DATETIME2(0)  NOT NULL CONSTRAINT DF_AppSettings_UpdatedAt DEFAULT (SYSUTCDATETIME())
);
GO

/* Default: the original behaviour (an administrator approves each voter). Mode: Manual, Instant or Delayed. */
INSERT INTO dbo.AppSettings (SettingKey, SettingValue) VALUES (N'ApprovalMode', N'Manual'), (N'ApprovalDelayMinutes', N'2');
GO

/* =====================================================================================
   6. INDEXES (every foreign key column is indexed)
   ===================================================================================== */

CREATE INDEX IX_Cities_ProvinceId                     ON dbo.Cities (ProvinceId);
CREATE INDEX IX_Constituencies_CityId                 ON dbo.Constituencies (CityId);
CREATE INDEX IX_Voters_ApprovalStatus                 ON dbo.Voters (ApprovalStatus);
CREATE INDEX IX_VoterConstituencies_ConstituencyId    ON dbo.VoterConstituencies (ConstituencyId, ConstituencyType);
CREATE INDEX IX_Candidates_ElectionId_ConstituencyId  ON dbo.Candidates (ElectionId, ConstituencyId);
CREATE INDEX IX_Candidates_ConstituencyId             ON dbo.Candidates (ConstituencyId);
CREATE INDEX IX_Candidates_PartyId                    ON dbo.Candidates (PartyId);
CREATE INDEX IX_VoterEligibility_ElectionId           ON dbo.VoterEligibility (ElectionId);
CREATE INDEX IX_VoterParticipation_ElectionId         ON dbo.VoterParticipation (ElectionId);
CREATE INDEX IX_Ballots_ElectionId_CandidateId        ON dbo.Ballots (ElectionId, CandidateId);
CREATE INDEX IX_EmailOtps_UserId                      ON dbo.EmailOtps (UserId);
CREATE INDEX IX_AuditLogs_ChangedBy                   ON dbo.AuditLogs (ChangedBy);
CREATE INDEX IX_AuditLogs_ChangedAt                   ON dbo.AuditLogs (ChangedAt DESC);

/* One candidate per party per seat in one election (independents are not limited). */
CREATE UNIQUE INDEX UQ_Candidates_ElectionId_ConstituencyId_PartyId
    ON dbo.Candidates (ElectionId, ConstituencyId, PartyId)
    WHERE PartyId IS NOT NULL;
GO

/* =====================================================================================
   7. VIEW: vw_ConstituencyResults - the single place where winner logic is written
   ===================================================================================== */

CREATE VIEW dbo.vw_ConstituencyResults
AS
WITH CandidateVotes AS
(
    /* Step 1: votes per Approved candidate (0 if none). */
    SELECT  c.ElectionId,
            c.ConstituencyId,
            c.CandidateId,
            c.FullName                               AS CandidateName,
            c.PartyId,
            COALESCE(p.PartyName, N'Independent')    AS PartyName,
            CAST((SELECT COUNT(*)
                  FROM dbo.Ballots b
                  WHERE b.ElectionId = c.ElectionId
                    AND b.CandidateId = c.CandidateId) AS INT) AS Votes
    FROM dbo.Candidates c
    LEFT JOIN dbo.PoliticalParties p ON p.PartyId = c.PartyId
    WHERE c.ScrutinyStatus = N'Approved'
),
Ranked AS
(
    /* Step 2: totals and rank per (election, constituency). */
    SELECT  cv.ElectionId, cv.ConstituencyId, cv.CandidateId, cv.CandidateName, cv.PartyId, cv.PartyName, cv.Votes,
            CAST(SUM(cv.Votes) OVER (PARTITION BY cv.ElectionId, cv.ConstituencyId) AS INT)                          AS ConstituencyTotalVotes,
            CAST(RANK() OVER (PARTITION BY cv.ElectionId, cv.ConstituencyId ORDER BY cv.Votes DESC) AS INT)           AS VoteRank,
            MAX(cv.Votes) OVER (PARTITION BY cv.ElectionId, cv.ConstituencyId)                                       AS TopVotes
    FROM CandidateVotes cv
),
Flagged AS
(
    /* Steps 3-5 helpers: how many share rank 1, and the best vote count below rank 1. */
    SELECT  r.ElectionId, r.ConstituencyId, r.CandidateId, r.CandidateName, r.PartyId, r.PartyName, r.Votes,
            r.ConstituencyTotalVotes, r.VoteRank, r.TopVotes,
            SUM(CASE WHEN r.VoteRank = 1 THEN 1 ELSE 0 END) OVER (PARTITION BY r.ElectionId, r.ConstituencyId)      AS TopCount,
            MAX(CASE WHEN r.VoteRank > 1 THEN r.Votes ELSE 0 END) OVER (PARTITION BY r.ElectionId, r.ConstituencyId) AS RunnerUpVotes
    FROM Ranked r
)
SELECT  f.ElectionId,
        f.ConstituencyId,
        k.Code                  AS ConstituencyCode,
        ci.CityId,
        ci.CityName,
        pr.ProvinceId,
        pr.ProvinceName,
        f.CandidateId,
        f.CandidateName,
        f.PartyId,
        f.PartyName,
        f.Votes,
        f.ConstituencyTotalVotes,
        CAST(CASE WHEN f.ConstituencyTotalVotes = 0 THEN 0
                  ELSE ROUND(100.0 * f.Votes / f.ConstituencyTotalVotes, 2) END AS DECIMAL(5,2))       AS VotePercent,
        f.VoteRank,
        CAST(CASE WHEN f.VoteRank = 1 AND f.TopVotes > 0 AND f.TopCount = 1 THEN 1 ELSE 0 END AS BIT)  AS IsWinner,
        CAST(CASE WHEN f.TopCount > 1 AND f.TopVotes > 0 THEN 1 ELSE 0 END AS BIT)                     AS IsTie,
        CAST(CASE WHEN f.VoteRank = 1 AND f.TopVotes > 0 AND f.TopCount = 1
                  THEN f.Votes - f.RunnerUpVotes END AS INT)                                           AS WinningMargin
FROM Flagged f
JOIN dbo.Constituencies k ON k.ConstituencyId = f.ConstituencyId
JOIN dbo.Cities ci        ON ci.CityId = k.CityId
JOIN dbo.Provinces pr     ON pr.ProvinceId = ci.ProvinceId;
GO

/* =====================================================================================
   8. STORED PROCEDURES
   Error numbers: 50001-50007 sp_CastVote, 50010 Ballots trigger,
                  50020 results not available, 50021 invalid turnout grouping.
   ===================================================================================== */

/* sp_CastVote: validates every voting rule and records participation + ballot in ONE transaction.
   Any failed check rolls back everything. If the caller already has a transaction open
   (for example the test script), a savepoint is used so the caller's work is kept. */
CREATE PROCEDURE dbo.sp_CastVote
    @VoterId     INT,
    @ElectionId  INT,
    @CandidateId INT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    DECLARE @Err                 INT = 0;
    DECLARE @Msg                 NVARCHAR(200) = NULL;
    DECLARE @OwnTran             BIT = CASE WHEN @@TRANCOUNT = 0 THEN 1 ELSE 0 END;
    DECLARE @ElectionType        NVARCHAR(10);
    DECLARE @ElectionStatus      NVARCHAR(10);
    DECLARE @RequiredType        NVARCHAR(5);
    DECLARE @CandElectionId      INT;
    DECLARE @CandConstituencyId  INT;
    DECLARE @CandStatus          NVARCHAR(10);
    DECLARE @VoterConstituencyId INT;

    BEGIN TRY
        IF @OwnTran = 1
            BEGIN TRANSACTION;
        ELSE
            SAVE TRANSACTION CastVote;

        /* 1. Voter exists, is Approved and email-verified. */
        IF NOT EXISTS (SELECT 1
                       FROM dbo.Voters v
                       JOIN dbo.Users u ON u.UserId = v.UserId
                       WHERE v.VoterId = @VoterId
                         AND v.ApprovalStatus = N'Approved'
                         AND u.IsEmailVerified = 1)
            SELECT @Err = 50001, @Msg = N'Voter is not approved or email is not verified.';

        /* 2. Election exists and is Active (lock held until commit so it cannot close mid-vote). */
        IF @Err = 0
        BEGIN
            SELECT @ElectionType = e.ElectionType, @ElectionStatus = e.Status
            FROM dbo.Elections e WITH (HOLDLOCK)
            WHERE e.ElectionId = @ElectionId;

            IF @ElectionStatus IS NULL OR @ElectionStatus <> N'Active'
                SELECT @Err = 50002, @Msg = N'Election is not active.';
        END;

        /* 3. Voter is eligible for this election. */
        IF @Err = 0 AND NOT EXISTS (SELECT 1 FROM dbo.VoterEligibility
                                    WHERE VoterId = @VoterId AND ElectionId = @ElectionId)
            SELECT @Err = 50003, @Msg = N'Voter is not eligible for this election.';

        /* 4. Candidate exists and belongs to this election. */
        IF @Err = 0
        BEGIN
            SELECT @CandElectionId = c.ElectionId, @CandConstituencyId = c.ConstituencyId, @CandStatus = c.ScrutinyStatus
            FROM dbo.Candidates c
            WHERE c.CandidateId = @CandidateId;

            IF @CandElectionId IS NULL OR @CandElectionId <> @ElectionId
                SELECT @Err = 50004, @Msg = N'Candidate does not belong to this election.';
        END;

        /* 5. Candidate passed scrutiny. */
        IF @Err = 0 AND @CandStatus <> N'Approved'
            SELECT @Err = 50005, @Msg = N'Candidate is not approved.';

        /* 6. Candidate stands in the voter's own constituency of the right type. */
        IF @Err = 0
        BEGIN
            SET @RequiredType = CASE @ElectionType WHEN N'National' THEN N'NA' ELSE N'PA' END;

            SELECT @VoterConstituencyId = vc.ConstituencyId
            FROM dbo.VoterConstituencies vc
            WHERE vc.VoterId = @VoterId AND vc.ConstituencyType = @RequiredType;

            IF @VoterConstituencyId IS NULL OR @VoterConstituencyId <> @CandConstituencyId
                SELECT @Err = 50006, @Msg = N'Candidate is not in the voter''s constituency.';
        END;

        /* 7. Friendly early check; the unique constraint in step 8 is the real guard. */
        IF @Err = 0 AND EXISTS (SELECT 1 FROM dbo.VoterParticipation
                                WHERE VoterId = @VoterId AND ElectionId = @ElectionId)
            SELECT @Err = 50007, @Msg = N'Voter has already voted in this election.';

        IF @Err = 0
        BEGIN
            /* 8. Record THAT the voter voted. */
            INSERT INTO dbo.VoterParticipation (VoterId, ElectionId)
            VALUES (@VoterId, @ElectionId);

            /* 9. Record WHAT was voted - no voter column. */
            INSERT INTO dbo.Ballots (ElectionId, CandidateId)
            VALUES (@ElectionId, @CandidateId);

            IF @OwnTran = 1
                COMMIT TRANSACTION;
        END
        ELSE
        BEGIN
            IF @OwnTran = 1
                ROLLBACK TRANSACTION;
            ELSE
                ROLLBACK TRANSACTION CastVote;
        END;
    END TRY
    BEGIN CATCH
        IF @OwnTran = 1 AND @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;

        /* Two simultaneous votes: the loser hits the unique key. */
        IF ERROR_NUMBER() IN (2601, 2627)
            THROW 50007, N'Voter has already voted in this election.', 1;

        THROW;
    END CATCH;

    IF @Err <> 0
        THROW @Err, @Msg, 1;
END;
GO

/* sp_GetConstituencyResults: votes, %, winner and margin per candidate. Closed elections only. */
CREATE PROCEDURE dbo.sp_GetConstituencyResults
    @ElectionId     INT,
    @ConstituencyId INT = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Elections WHERE ElectionId = @ElectionId AND Status = N'Closed')
        THROW 50020, N'Results are available only after the election is closed.', 1;

    SELECT  r.ElectionId, r.ConstituencyId, r.ConstituencyCode, r.CityId, r.CityName, r.ProvinceId, r.ProvinceName,
            r.CandidateId, r.CandidateName, r.PartyId, r.PartyName, r.Votes, r.ConstituencyTotalVotes,
            r.VotePercent, r.VoteRank, r.IsWinner, r.IsTie, r.WinningMargin
    FROM dbo.vw_ConstituencyResults r
    WHERE r.ElectionId = @ElectionId
      AND (@ConstituencyId IS NULL OR r.ConstituencyId = @ConstituencyId)
    ORDER BY r.ConstituencyCode, r.VoteRank, r.CandidateName;
END;
GO

/* sp_GetPartySeats: constituencies won per party, plus one Independent row. Ties give no seat. */
CREATE PROCEDURE dbo.sp_GetPartySeats
    @ElectionId INT
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.Elections WHERE ElectionId = @ElectionId AND Status = N'Closed')
        THROW 50020, N'Results are available only after the election is closed.', 1;

    SELECT  p.PartyId,
            p.PartyName,
            CAST(SUM(CASE WHEN r.IsWinner = 1 THEN 1 ELSE 0 END) AS INT) AS Seats
    FROM dbo.vw_ConstituencyResults r
    JOIN dbo.PoliticalParties p ON p.PartyId = r.PartyId
    WHERE r.ElectionId = @ElectionId
    GROUP BY p.PartyId, p.PartyName

    UNION ALL

    SELECT  NULL,
            N'Independent',
            CAST(COALESCE(SUM(CASE WHEN r.IsWinner = 1 THEN 1 ELSE 0 END), 0) AS INT)
    FROM dbo.vw_ConstituencyResults r
    WHERE r.ElectionId = @ElectionId
      AND r.PartyId IS NULL

    ORDER BY Seats DESC, PartyName;
END;
GO

/* sp_GetTurnout: eligible voters, votes cast and turnout %, overall or grouped.
   Grouping uses the voter's constituency of the type that matches the election.
   Only counts are returned, never who voted. */
CREATE PROCEDURE dbo.sp_GetTurnout
    @ElectionId INT,
    @GroupBy    NVARCHAR(20) = N'Overall'
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @ElectionType NVARCHAR(10), @Status NVARCHAR(10), @RequiredType NVARCHAR(5);

    SELECT @ElectionType = ElectionType, @Status = Status
    FROM dbo.Elections
    WHERE ElectionId = @ElectionId;

    IF @Status IS NULL OR @Status <> N'Closed'
        THROW 50020, N'Results are available only after the election is closed.', 1;

    IF @GroupBy IS NULL OR @GroupBy NOT IN (N'Overall', N'Province', N'City', N'Constituency')
        THROW 50021, N'GroupBy must be Overall, Province, City or Constituency.', 1;

    SET @RequiredType = CASE @ElectionType WHEN N'National' THEN N'NA' ELSE N'PA' END;

    WITH Base AS
    (
        SELECT  CASE WHEN vp.ParticipationId IS NULL THEN 0 ELSE 1 END AS Voted,
                k.ConstituencyId, k.Code AS ConstituencyCode,
                ci.CityId, ci.CityName,
                pr.ProvinceId, pr.ProvinceName
        FROM dbo.VoterEligibility ve
        LEFT JOIN dbo.VoterParticipation vp  ON vp.VoterId = ve.VoterId AND vp.ElectionId = ve.ElectionId
        LEFT JOIN dbo.VoterConstituencies vc ON vc.VoterId = ve.VoterId AND vc.ConstituencyType = @RequiredType
        LEFT JOIN dbo.Constituencies k       ON k.ConstituencyId = vc.ConstituencyId
        LEFT JOIN dbo.Cities ci              ON ci.CityId = k.CityId
        LEFT JOIN dbo.Provinces pr           ON pr.ProvinceId = ci.ProvinceId
        WHERE ve.ElectionId = @ElectionId
    ),
    Grouped AS
    (
        SELECT  CASE @GroupBy
                    WHEN N'Province'     THEN COALESCE(b.ProvinceId, 0)
                    WHEN N'City'         THEN COALESCE(b.CityId, 0)
                    WHEN N'Constituency' THEN COALESCE(b.ConstituencyId, 0)
                    ELSE 0 END AS GroupId,
                CASE @GroupBy
                    WHEN N'Province'     THEN COALESCE(b.ProvinceName, N'Unassigned')
                    WHEN N'City'         THEN COALESCE(b.CityName, N'Unassigned')
                    WHEN N'Constituency' THEN COALESCE(b.ConstituencyCode, N'Unassigned')
                    ELSE N'Overall' END AS GroupName,
                b.Voted
        FROM Base b
    )
    SELECT  g.GroupId,
            g.GroupName,
            CAST(COUNT(*) AS INT)    AS EligibleVoters,
            CAST(SUM(g.Voted) AS INT) AS VotesCast,
            CAST(CASE WHEN COUNT(*) = 0 THEN 0
                      ELSE ROUND(100.0 * SUM(g.Voted) / COUNT(*), 2) END AS DECIMAL(5,2)) AS TurnoutPercent
    FROM Grouped g
    GROUP BY g.GroupId, g.GroupName
    ORDER BY g.GroupName;
END;
GO

/* =====================================================================================
   9. TRIGGERS
   ===================================================================================== */

/* trg_Elections_Audit: one AuditLogs row per inserted, updated or deleted election.
   ChangedBy comes from SESSION_CONTEXT('UserId'), which the application sets on every connection. */
CREATE TRIGGER dbo.trg_Elections_Audit
ON dbo.Elections
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
        RETURN;

    DECLARE @ChangedBy INT = TRY_CAST(SESSION_CONTEXT(N'UserId') AS INT);
    IF @ChangedBy IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @ChangedBy)
        SET @ChangedBy = NULL;

    INSERT INTO dbo.AuditLogs (TableName, Action, ChangedBy, Details)
    SELECT  N'Elections',
            CASE WHEN i.ElectionId IS NOT NULL AND d.ElectionId IS NOT NULL THEN N'Update'
                 WHEN i.ElectionId IS NOT NULL THEN N'Insert'
                 ELSE N'Delete' END,
            @ChangedBy,
            (SELECT COALESCE(i.ElectionId, d.ElectionId) AS ElectionId,
                    JSON_QUERY((SELECT d.Title, d.ElectionType, d.StartDate, d.EndDate, d.Status
                                WHERE d.ElectionId IS NOT NULL
                                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES)) AS OldValues,
                    JSON_QUERY((SELECT i.Title, i.ElectionType, i.StartDate, i.EndDate, i.Status
                                WHERE i.ElectionId IS NOT NULL
                                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES)) AS NewValues
             FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES)
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.ElectionId = i.ElectionId;
END;
GO

/* trg_Candidates_Audit: same as above for candidates (scrutiny decisions are logged here). */
CREATE TRIGGER dbo.trg_Candidates_Audit
ON dbo.Candidates
AFTER INSERT, UPDATE, DELETE
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM inserted) AND NOT EXISTS (SELECT 1 FROM deleted)
        RETURN;

    DECLARE @ChangedBy INT = TRY_CAST(SESSION_CONTEXT(N'UserId') AS INT);
    IF @ChangedBy IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.Users WHERE UserId = @ChangedBy)
        SET @ChangedBy = NULL;

    INSERT INTO dbo.AuditLogs (TableName, Action, ChangedBy, Details)
    SELECT  N'Candidates',
            CASE WHEN i.CandidateId IS NOT NULL AND d.CandidateId IS NOT NULL THEN N'Update'
                 WHEN i.CandidateId IS NOT NULL THEN N'Insert'
                 ELSE N'Delete' END,
            @ChangedBy,
            (SELECT COALESCE(i.CandidateId, d.CandidateId) AS CandidateId,
                    JSON_QUERY((SELECT d.ElectionId, d.ConstituencyId, d.PartyId, d.FullName, d.ScrutinyStatus
                                WHERE d.CandidateId IS NOT NULL
                                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES)) AS OldValues,
                    JSON_QUERY((SELECT i.ElectionId, i.ConstituencyId, i.PartyId, i.FullName, i.ScrutinyStatus
                                WHERE i.CandidateId IS NOT NULL
                                FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES)) AS NewValues
             FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES)
    FROM inserted i
    FULL OUTER JOIN deleted d ON d.CandidateId = i.CandidateId;
END;
GO

/* trg_Ballots_RequireActiveElection: rejects any ballot for an election that is not Active,
   even if someone inserts directly and skips sp_CastVote. THROW rolls the insert back. */
CREATE TRIGGER dbo.trg_Ballots_RequireActiveElection
ON dbo.Ballots
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (SELECT 1
               FROM inserted i
               JOIN dbo.Elections e ON e.ElectionId = i.ElectionId
               WHERE e.Status <> N'Active')
        THROW 50010, N'Votes are accepted only in Active elections.', 1;
END;
GO

/* =====================================================================================
   10. SAMPLE DATA (all fictional or illustrative)
   ===================================================================================== */

BEGIN TRANSACTION;

/* --- Provinces and cities --- */
INSERT INTO dbo.Provinces (ProvinceName, ProvinceCode)
VALUES (N'Punjab', N'PB'), (N'Sindh', N'SD');

INSERT INTO dbo.Cities (ProvinceId, CityName)
SELECT p.ProvinceId, v.CityName
FROM (VALUES (N'PB', N'Lahore'), (N'PB', N'Faisalabad'), (N'SD', N'Karachi'), (N'SD', N'Hyderabad')) v (ProvinceCode, CityName)
JOIN dbo.Provinces p ON p.ProvinceCode = v.ProvinceCode;

/* --- 12 constituencies: NA-1..NA-4 and PA-1..PA-8 (numbered across both provinces) --- */
INSERT INTO dbo.Constituencies (CityId, Code, ConstituencyType)
SELECT c.CityId, v.Code, v.ConstituencyType
FROM (VALUES (N'Lahore',     N'NA-1', N'NA'),
             (N'Faisalabad', N'NA-2', N'NA'),
             (N'Karachi',    N'NA-3', N'NA'),
             (N'Hyderabad',  N'NA-4', N'NA'),
             (N'Lahore',     N'PA-1', N'PA'),
             (N'Lahore',     N'PA-2', N'PA'),
             (N'Faisalabad', N'PA-3', N'PA'),
             (N'Faisalabad', N'PA-4', N'PA'),
             (N'Karachi',    N'PA-5', N'PA'),
             (N'Karachi',    N'PA-6', N'PA'),
             (N'Hyderabad',  N'PA-7', N'PA'),
             (N'Hyderabad',  N'PA-8', N'PA')) v (CityName, Code, ConstituencyType)
JOIN dbo.Cities c ON c.CityName = v.CityName;

/* --- 4 fictional parties (not real ECP parties or symbols) --- */
INSERT INTO dbo.PoliticalParties (PartyName, Symbol)
VALUES (N'Unity Progress Party',  N'Star'),
       (N'Green Valley Alliance', N'Bridge'),
       (N'Reform Movement',       N'Compass'),
       (N'Citizens Front',        N'Feather');

/* --- 42 sample voter users: 40 Approved (results/demo), 2 Pending (approval queue demo).
       PasswordHash '!no-login' can never match: these accounts cannot sign in. --- */
WITH n AS
(
    SELECT TOP (42) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
    FROM sys.all_objects
)
INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, IsEmailVerified)
SELECT CONCAT(N'Sample Voter ', RIGHT(CONCAT(N'0', i), 2)),
       CONCAT(N'voter', RIGHT(CONCAT(N'0', i), 2), N'@sample.digiballot.local'),
       N'!no-login',
       N'Voter',
       1
FROM n;

INSERT INTO dbo.Voters (UserId, SampleCnic, UnionCouncil, PollingStationNo, ApprovalStatus)
SELECT u.UserId,
       CONCAT(N'10000-', RIGHT(CONCAT(N'0000000', x.i), 7), N'-', x.i % 10),
       CONCAT(N'UC-', (x.i % 5) + 1),
       CONCAT(N'PS-', RIGHT(CONCAT(N'00', (x.i % 9) + 1), 3)),
       CASE WHEN x.i <= 40 THEN N'Approved' ELSE N'Pending' END
FROM dbo.Users u
CROSS APPLY (SELECT CAST(SUBSTRING(u.Email, 6, 2) AS INT) AS i) x
WHERE u.Email LIKE N'voter__@sample.digiballot.local';

/* Voter i: NA-k with k = (i-1)/10 + 1 (10 voters per NA), PA = 2k-1 or 2k in the same city. */
WITH VoterNumbers AS
(
    SELECT v.VoterId, CAST(SUBSTRING(u.Email, 6, 2) AS INT) AS i
    FROM dbo.Voters v
    JOIN dbo.Users u ON u.UserId = v.UserId
    WHERE u.Email LIKE N'voter__@sample.digiballot.local'
),
Slots AS
(
    SELECT VoterId, N'NA' AS ConstituencyType, CONCAT(N'NA-', ((i - 1) % 40) / 10 + 1) AS Code FROM VoterNumbers
    UNION ALL
    SELECT VoterId, N'PA', CONCAT(N'PA-', 2 * (((i - 1) % 40) / 10) + 1 + ((i - 1) % 2)) FROM VoterNumbers
)
INSERT INTO dbo.VoterConstituencies (VoterId, ConstituencyType, ConstituencyId)
SELECT s.VoterId, s.ConstituencyType, k.ConstituencyId
FROM Slots s
JOIN dbo.Constituencies k ON k.Code = s.Code;

/* --- 3 elections. The closed one is inserted as Active so its ballots pass the trigger,
       then closed at the end of this script. --- */
INSERT INTO dbo.Elections (Title, ElectionType, StartDate, EndDate, Status)
VALUES (N'General Election 2026 (Sample)',            N'National',   '2026-02-08T08:00:00', '2026-02-08T17:00:00', N'Active'),
       (N'Provincial Assembly Election 2026 (Sample)', N'Provincial', '2026-12-01T08:00:00', '2026-12-31T17:00:00', N'Active'),
       (N'General Election 2027 (Sample)',            N'National',   '2027-03-01T08:00:00', '2027-03-01T17:00:00', N'Upcoming');

DECLARE @Closed   INT = (SELECT ElectionId FROM dbo.Elections WHERE Title = N'General Election 2026 (Sample)');
DECLARE @Active   INT = (SELECT ElectionId FROM dbo.Elections WHERE Title = N'Provincial Assembly Election 2026 (Sample)');
DECLARE @Upcoming INT = (SELECT ElectionId FROM dbo.Elections WHERE Title = N'General Election 2027 (Sample)');

/* --- Candidates --- */
INSERT INTO dbo.Candidates (ElectionId, ConstituencyId, PartyId, FullName, ScrutinyStatus)
SELECT e.ElectionId, k.ConstituencyId, p.PartyId, v.FullName, v.ScrutinyStatus
FROM (VALUES
        /* Closed National election */
        (N'General Election 2026 (Sample)', N'NA-1', N'Unity Progress Party',  N'Ahmed Raza',      N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-1', N'Green Valley Alliance', N'Sana Malik',      N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-1', N'Reform Movement',       N'Bilal Qureshi',   N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-2', N'Unity Progress Party',  N'Hina Shah',       N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-2', N'Green Valley Alliance', N'Usman Tariq',     N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-2', N'Citizens Front',        N'Fatima Noor',     N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-3', N'Green Valley Alliance', N'Imran Siddiqui',  N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-3', N'Reform Movement',       N'Ayesha Khan',     N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-3', N'Citizens Front',        N'Kamran Ali',      N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-4', NULL,                     N'Zainab Hussain',  N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-4', N'Unity Progress Party',  N'Faisal Javed',    N'Approved'),
        (N'General Election 2026 (Sample)', N'NA-4', N'Reform Movement',       N'Nadia Baig',      N'Approved'),
        /* Active Provincial election (voting demo) */
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-1', N'Unity Progress Party',  N'Hamza Aslam',     N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-1', N'Green Valley Alliance', N'Rabia Anwar',     N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-1', N'Reform Movement',       N'Pending Nominee', N'Pending'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-2', N'Reform Movement',       N'Saad Iqbal',      N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-2', N'Citizens Front',        N'Mariam Yousaf',   N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-2', N'Unity Progress Party',  N'Rejected Nominee',N'Rejected'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-3', N'Unity Progress Party',  N'Tariq Mehmood',   N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-3', N'Citizens Front',        N'Sadia Rehman',    N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-4', N'Green Valley Alliance', N'Adnan Sheikh',    N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-4', N'Reform Movement',       N'Komal Zafar',     N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-5', N'Unity Progress Party',  N'Waqas Ahmed',     N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-5', NULL,                     N'Shazia Parveen',  N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-6', N'Green Valley Alliance', N'Junaid Akhtar',   N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-6', N'Citizens Front',        N'Iqra Saleem',     N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-7', N'Reform Movement',       N'Noman Butt',      N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-7', N'Unity Progress Party',  N'Amna Farooq',     N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-8', N'Citizens Front',        N'Shahid Latif',    N'Approved'),
        (N'Provincial Assembly Election 2026 (Sample)', N'PA-8', N'Green Valley Alliance', N'Bushra Kamal',    N'Approved'),
        /* Upcoming National election (admin demo: scrutiny still pending) */
        (N'General Election 2027 (Sample)', N'NA-1', N'Unity Progress Party',  N'Omer Daud',       N'Pending'),
        (N'General Election 2027 (Sample)', N'NA-1', N'Green Valley Alliance', N'Laila Hassan',    N'Pending'),
        (N'General Election 2027 (Sample)', N'NA-3', N'Citizens Front',        N'Yasir Nadeem',    N'Pending')
     ) v (ElectionTitle, Code, PartyName, FullName, ScrutinyStatus)
JOIN dbo.Elections e           ON e.Title = v.ElectionTitle
JOIN dbo.Constituencies k      ON k.Code = v.Code
LEFT JOIN dbo.PoliticalParties p ON p.PartyName = v.PartyName;

/* --- Eligibility (decision D3): every Approved voter in every election --- */
INSERT INTO dbo.VoterEligibility (VoterId, ElectionId)
SELECT v.VoterId, e.ElectionId
FROM dbo.Voters v
CROSS JOIN dbo.Elections e
WHERE v.ApprovalStatus = N'Approved';

/* --- Votes in the closed National election (hand-calculated, used by test T-16) ---
   NA-1: Ahmed Raza 5, Sana Malik 2, Bilal Qureshi 1       -> 8 of 10 voted
   NA-2: Hina Shah 2, Usman Tariq 3, Fatima Noor 1         -> 6 of 10 voted
   NA-3: Imran Siddiqui 4, Ayesha Khan 4, Kamran Ali 1     -> 9 of 10 voted (tie)
   NA-4: Zainab Hussain 3, Faisal Javed 2, Nadia Baig 1    -> 6 of 10 voted            */
DECLARE @Votes TABLE (CandidateName NVARCHAR(100) NOT NULL, Votes INT NOT NULL);
INSERT INTO @Votes (CandidateName, Votes)
VALUES (N'Ahmed Raza', 5), (N'Sana Malik', 2), (N'Bilal Qureshi', 1),
       (N'Hina Shah', 2), (N'Usman Tariq', 3), (N'Fatima Noor', 1),
       (N'Imran Siddiqui', 4), (N'Ayesha Khan', 4), (N'Kamran Ali', 1),
       (N'Zainab Hussain', 3), (N'Faisal Javed', 2), (N'Nadia Baig', 1);

/* Participation: the first N approved voters of each NA constituency voted. */
WITH NaVoters AS
(
    SELECT vc.VoterId, vc.ConstituencyId,
           ROW_NUMBER() OVER (PARTITION BY vc.ConstituencyId ORDER BY vc.VoterId) AS rn
    FROM dbo.VoterConstituencies vc
    JOIN dbo.VoterEligibility ve ON ve.VoterId = vc.VoterId AND ve.ElectionId = @Closed
    WHERE vc.ConstituencyType = N'NA'
),
VotesPerSeat AS
(
    SELECT c.ConstituencyId, SUM(v.Votes) AS VoteCount
    FROM @Votes v
    JOIN dbo.Candidates c ON c.FullName = v.CandidateName AND c.ElectionId = @Closed
    GROUP BY c.ConstituencyId
)
INSERT INTO dbo.VoterParticipation (VoterId, ElectionId)
SELECT nv.VoterId, @Closed
FROM NaVoters nv
JOIN VotesPerSeat s ON s.ConstituencyId = nv.ConstituencyId
WHERE nv.rn <= s.VoteCount;

/* Ballots, inserted in random order (no voter link, no order link). */
WITH Numbers AS
(
    SELECT TOP (20) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects
)
INSERT INTO dbo.Ballots (ElectionId, CandidateId)
SELECT @Closed, c.CandidateId
FROM @Votes v
JOIN dbo.Candidates c ON c.FullName = v.CandidateName AND c.ElectionId = @Closed
JOIN Numbers nb ON nb.n <= v.Votes
ORDER BY NEWID();

/* Close the National election now that its ballots are in. */
UPDATE dbo.Elections SET Status = N'Closed' WHERE ElectionId = @Closed;

COMMIT TRANSACTION;
GO

PRINT N'DigiBallot database created with sample data.';
PRINT N'Next: run DigiBallot_AppLogin.sql in SQLCMD mode to create the limited application login.';
GO
