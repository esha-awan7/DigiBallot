/* =====================================================================================
   DigiBallot - synthetic data for index and speed testing (about 50,000 voters)

   Run AFTER DigiBallot.sql, as a Windows administrator in SSMS. Takes about 10-60 seconds.
   Safe to run once; running it a second time is refused (the synthetic voters already exist).

   What it adds:
     * 50,000 Approved, email-verified voter users with unique generated CNICs and an
       unusable password hash ('!no-login'), spread over the 12 sample constituencies.
     * Eligibility for every election (decision D3).
     * About 60% turnout in the closed National election, with one ballot per participating
       voter. Ballots are inserted in random order and are never linked to a voter.

   The closed election is briefly set to Active while ballots are inserted, because the
   trigger on Ballots (correctly) refuses votes for elections that are not Active.

   NOTE: after this script, results of the closed election include the synthetic votes.
         DigiBallot_Tests.sql detects this and checks T-16 against a fresh recount
         instead of the hand-calculated sample numbers.
   ===================================================================================== */

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

USE DigiBallot;
GO

IF EXISTS (SELECT 1 FROM dbo.Users WHERE Email LIKE N'%@synthetic.digiballot.local')
    THROW 50200, N'Synthetic data already exists. Re-run DigiBallot.sql first if you want a fresh copy.', 1;
GO

DECLARE @VoterCount INT = 50000;
DECLARE @StartedAt  DATETIME2 = SYSDATETIME();
DECLARE @Closed     INT = (SELECT ElectionId FROM dbo.Elections WHERE Title = N'General Election 2026 (Sample)');

IF @Closed IS NULL
    THROW 50201, N'The sample closed election was not found. Run DigiBallot.sql first.', 1;

BEGIN TRANSACTION;

/* --- 1. Numbers 1..@VoterCount (tally table) --- */
CREATE TABLE #Numbers (n INT NOT NULL PRIMARY KEY);

WITH e1(x) AS (SELECT 1 FROM (VALUES (1),(1),(1),(1),(1),(1),(1),(1),(1),(1)) v(x)),
     e2(x) AS (SELECT 1 FROM e1 a CROSS JOIN e1 b),      -- 100
     e4(x) AS (SELECT 1 FROM e2 a CROSS JOIN e2 b),      -- 10,000
     e8(x) AS (SELECT 1 FROM e4 a CROSS JOIN e4 b)       -- 100,000,000 (TOP limits it)
INSERT INTO #Numbers (n)
SELECT TOP (@VoterCount) ROW_NUMBER() OVER (ORDER BY (SELECT NULL))
FROM e8;

/* --- 2. Users --- */
INSERT INTO dbo.Users (FullName, Email, PasswordHash, Role, IsEmailVerified)
SELECT CONCAT(N'Synthetic Voter ', RIGHT(CONCAT(N'00000', n), 5)),
       CONCAT(N'syn', RIGHT(CONCAT(N'00000', n), 5), N'@synthetic.digiballot.local'),
       N'!no-login',
       N'Voter',
       1
FROM #Numbers;

/* --- 3. Voters (CNIC prefix 90000 never collides with the sample prefix 10000) --- */
INSERT INTO dbo.Voters (UserId, SampleCnic, UnionCouncil, PollingStationNo, ApprovalStatus)
SELECT u.UserId,
       CONCAT(N'90000-', RIGHT(CONCAT(N'0000000', x.n), 7), N'-', x.n % 10),
       CONCAT(N'UC-', (x.n % 25) + 1),
       CONCAT(N'PS-', RIGHT(CONCAT(N'00', (x.n % 120) + 1), 3)),
       N'Approved'
FROM dbo.Users u
CROSS APPLY (SELECT CAST(SUBSTRING(u.Email, 4, 5) AS INT) AS n) x
WHERE u.Email LIKE N'syn_____@synthetic.digiballot.local';

/* --- 4. Constituencies: NA-k with k = n % 4 + 1, PA = 2k-1 or 2k in the same city --- */
WITH SynVoters AS
(
    SELECT v.VoterId, CAST(SUBSTRING(u.Email, 4, 5) AS INT) AS n
    FROM dbo.Voters v
    JOIN dbo.Users u ON u.UserId = v.UserId
    WHERE u.Email LIKE N'syn_____@synthetic.digiballot.local'
),
Slots AS
(
    SELECT VoterId, N'NA' AS ConstituencyType, CONCAT(N'NA-', n % 4 + 1) AS Code FROM SynVoters
    UNION ALL
    SELECT VoterId, N'PA', CONCAT(N'PA-', 2 * (n % 4) + 1 + ((n / 4) % 2)) FROM SynVoters
)
INSERT INTO dbo.VoterConstituencies (VoterId, ConstituencyType, ConstituencyId)
SELECT s.VoterId, s.ConstituencyType, k.ConstituencyId
FROM Slots s
JOIN dbo.Constituencies k ON k.Code = s.Code;

/* --- 5. Eligibility in every election (decision D3) --- */
INSERT INTO dbo.VoterEligibility (VoterId, ElectionId)
SELECT v.VoterId, e.ElectionId
FROM dbo.Voters v
JOIN dbo.Users u ON u.UserId = v.UserId
CROSS JOIN dbo.Elections e
WHERE u.Email LIKE N'%@synthetic.digiballot.local';

/* --- 6. About 60% of synthetic voters vote in the closed election.
       A random number per voter is materialised first, so every voter gets their own draw. --- */
CREATE TABLE #Draw (VoterId INT NOT NULL PRIMARY KEY, ConstituencyId INT NOT NULL, TurnoutRoll INT NOT NULL, ChoiceRoll INT NOT NULL);

INSERT INTO #Draw (VoterId, ConstituencyId, TurnoutRoll, ChoiceRoll)
SELECT vc.VoterId,
       vc.ConstituencyId,
       ABS(CHECKSUM(NEWID())) % 100,
       ABS(CHECKSUM(NEWID())) % 100
FROM dbo.VoterConstituencies vc
JOIN dbo.Voters v ON v.VoterId = vc.VoterId
JOIN dbo.Users u  ON u.UserId = v.UserId
WHERE vc.ConstituencyType = N'NA'
  AND u.Email LIKE N'%@synthetic.digiballot.local';

DELETE FROM #Draw WHERE TurnoutRoll >= 60;

/* Candidates of the closed election numbered 1..k per constituency. */
CREATE TABLE #Cand (ConstituencyId INT NOT NULL, Slot INT NOT NULL, CandidateId INT NOT NULL, SlotCount INT NOT NULL,
                    PRIMARY KEY (ConstituencyId, Slot));

INSERT INTO #Cand (ConstituencyId, Slot, CandidateId, SlotCount)
SELECT c.ConstituencyId,
       ROW_NUMBER() OVER (PARTITION BY c.ConstituencyId ORDER BY c.CandidateId),
       c.CandidateId,
       COUNT(*) OVER (PARTITION BY c.ConstituencyId)
FROM dbo.Candidates c
WHERE c.ElectionId = @Closed AND c.ScrutinyStatus = N'Approved';

/* Weighted choice 50% / 30% / 20%, rotated by constituency so different parties win in different seats. */
CREATE TABLE #Choice (CandidateId INT NOT NULL);

INSERT INTO #Choice (CandidateId)
SELECT c.CandidateId
FROM #Draw d
CROSS APPLY (SELECT CASE WHEN d.ChoiceRoll < 50 THEN 1 WHEN d.ChoiceRoll < 80 THEN 2 ELSE 3 END AS BaseSlot) b
CROSS APPLY (SELECT TOP (1) SlotCount FROM #Cand WHERE ConstituencyId = d.ConstituencyId) sc
JOIN #Cand c ON c.ConstituencyId = d.ConstituencyId
            AND c.Slot = ((b.BaseSlot - 1 + d.ConstituencyId) % sc.SlotCount) + 1;

/* --- 7. Open, record participation and ballots, close again --- */
UPDATE dbo.Elections SET Status = N'Active' WHERE ElectionId = @Closed;

INSERT INTO dbo.VoterParticipation (VoterId, ElectionId)
SELECT d.VoterId, @Closed
FROM #Draw d
ORDER BY NEWID();

INSERT INTO dbo.Ballots (ElectionId, CandidateId)
SELECT @Closed, ch.CandidateId
FROM #Choice ch
ORDER BY NEWID();

UPDATE dbo.Elections SET Status = N'Closed' WHERE ElectionId = @Closed;

COMMIT TRANSACTION;

DROP TABLE #Choice;
DROP TABLE #Cand;
DROP TABLE #Draw;
DROP TABLE #Numbers;

/* --- 8. Fresh statistics so the optimizer sees the new row counts --- */
UPDATE STATISTICS dbo.Users;
UPDATE STATISTICS dbo.Voters;
UPDATE STATISTICS dbo.VoterConstituencies;
UPDATE STATISTICS dbo.VoterEligibility;
UPDATE STATISTICS dbo.VoterParticipation;
UPDATE STATISTICS dbo.Ballots;

DECLARE @Seconds INT = DATEDIFF(SECOND, @StartedAt, SYSDATETIME());
DECLARE @Report NVARCHAR(400) = CONCAT(
    N'Synthetic data done in ', @Seconds, N' s. Voters: ',
    (SELECT COUNT(*) FROM dbo.Voters),
    N', participations in closed election: ',
    (SELECT COUNT(*) FROM dbo.VoterParticipation WHERE ElectionId = @Closed),
    N', ballots in closed election: ',
    (SELECT COUNT(*) FROM dbo.Ballots WHERE ElectionId = @Closed), N'.');
PRINT @Report;
GO
