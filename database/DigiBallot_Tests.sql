/* =====================================================================================
   DigiBallot - database test script (test cases T-01 to T-19 from 02_Database_Schema.md)

   Run AFTER DigiBallot.sql (and optionally DigiBallot_AppLogin.sql and
   DigiBallot_SyntheticData.sql), as a Windows administrator in SSMS.

   Every test that changes data runs inside a transaction that is rolled back,
   so the database is unchanged afterwards. Results are printed as PASS / FAIL and
   returned as a result grid at the end.

   T-16 compares results with the hand-calculated sample numbers. If synthetic data is
   present, the hand numbers no longer apply, so T-16 compares the procedures against an
   independent recount from the base tables instead.
   T-18 is skipped (reported as SKIP) if DigiBallot_AppLogin.sql has not been run.
   ===================================================================================== */

USE DigiBallot;
GO

SET NOCOUNT ON;
SET XACT_ABORT OFF;   /* errors must be catchable so each test can report its result */
GO

IF OBJECT_ID(N'tempdb..#Results') IS NOT NULL DROP TABLE #Results;
CREATE TABLE #Results
(
    TestId   NVARCHAR(10)  NOT NULL,
    TestName NVARCHAR(200) NOT NULL,
    Outcome  NVARCHAR(4)   NOT NULL,   /* PASS, FAIL or SKIP */
    Detail   NVARCHAR(400) NULL
);
GO

/* =====================================================================================
   Test fixtures (all looked up by name, never by hard-coded id)
   ===================================================================================== */
DECLARE @Closed   INT = (SELECT ElectionId FROM dbo.Elections WHERE Title = N'General Election 2026 (Sample)');
DECLARE @Active   INT = (SELECT ElectionId FROM dbo.Elections WHERE Title = N'Provincial Assembly Election 2026 (Sample)');
DECLARE @Upcoming INT = (SELECT ElectionId FROM dbo.Elections WHERE Title = N'General Election 2027 (Sample)');

/* voter01 is Approved, verified, eligible everywhere, NA-1 and PA-1, and has not voted in the Active election. */
DECLARE @VoterId INT = (SELECT v.VoterId FROM dbo.Voters v JOIN dbo.Users u ON u.UserId = v.UserId
                        WHERE u.Email = N'voter01@sample.digiballot.local');
DECLARE @VoterPa INT = (SELECT ConstituencyId FROM dbo.VoterConstituencies WHERE VoterId = @VoterId AND ConstituencyType = N'PA');

DECLARE @GoodCandidate     INT = (SELECT TOP (1) CandidateId FROM dbo.Candidates
                                  WHERE ElectionId = @Active AND ConstituencyId = @VoterPa AND ScrutinyStatus = N'Approved'
                                  ORDER BY CandidateId);
DECLARE @OtherSeatCandidate INT = (SELECT TOP (1) CandidateId FROM dbo.Candidates
                                   WHERE ElectionId = @Active AND ConstituencyId <> @VoterPa AND ScrutinyStatus = N'Approved'
                                   ORDER BY CandidateId);
DECLARE @PendingCandidate  INT = (SELECT CandidateId FROM dbo.Candidates WHERE ElectionId = @Active AND FullName = N'Pending Nominee');
DECLARE @RejectedCandidate INT = (SELECT CandidateId FROM dbo.Candidates WHERE ElectionId = @Active AND FullName = N'Rejected Nominee');
DECLARE @ClosedCandidate   INT = (SELECT CandidateId FROM dbo.Candidates WHERE ElectionId = @Closed AND FullName = N'Ahmed Raza');
DECLARE @UpcomingCandidate INT = (SELECT CandidateId FROM dbo.Candidates WHERE ElectionId = @Upcoming AND FullName = N'Omer Daud');

DECLARE @Err INT, @Err2 INT, @Err3 INT;
DECLARE @P0 INT, @B0 INT, @P1 INT, @B1 INT, @P2 INT, @B2 INT;
DECLARE @Ok BIT;

IF @Closed IS NULL OR @Active IS NULL OR @Upcoming IS NULL OR @VoterId IS NULL OR @GoodCandidate IS NULL
BEGIN
    PRINT N'Sample data not found. Run DigiBallot.sql first.';
    RETURN;
END;

/* Make sure voter01 has not voted in the Active election (e.g. through the app). */
IF EXISTS (SELECT 1 FROM dbo.VoterParticipation WHERE VoterId = @VoterId AND ElectionId = @Active)
BEGIN
    PRINT N'voter01 has already voted in the Active election. Re-run DigiBallot.sql to reset the sample data.';
    RETURN;
END;

/* =====================================================================================
   T-01  Valid vote in the Active election -> 1 participation row + 1 ballot
   ===================================================================================== */
SELECT @P0 = COUNT(*) FROM dbo.VoterParticipation;
SELECT @B0 = COUNT(*) FROM dbo.Ballots;
SET @Err = 0; SET @P1 = NULL; SET @B1 = NULL;
BEGIN TRY
    BEGIN TRANSACTION;
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @GoodCandidate;
    SELECT @P1 = COUNT(*) FROM dbo.VoterParticipation;
    SELECT @B1 = COUNT(*) FROM dbo.Ballots;
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-01', N'Valid vote in the Active election',
    CASE WHEN @Err = 0 AND @P1 = @P0 + 1 AND @B1 = @B0 + 1 THEN N'PASS' ELSE N'FAIL' END,
    CONCAT(N'error=', @Err, N', participation +', @P1 - @P0, N', ballots +', @B1 - @B0));

/* =====================================================================================
   T-02  Same voter votes again -> 50007, still only 1 + 1 rows
   ===================================================================================== */
SET @Err = 0; SET @P1 = NULL; SET @B1 = NULL; SET @P2 = NULL; SET @B2 = NULL;
BEGIN TRY
    BEGIN TRANSACTION;
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @GoodCandidate;
    SELECT @P1 = COUNT(*) FROM dbo.VoterParticipation;
    SELECT @B1 = COUNT(*) FROM dbo.Ballots;
    BEGIN TRY
        EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @GoodCandidate;
    END TRY
    BEGIN CATCH
        SET @Err = ERROR_NUMBER();
        /* A doomed transaction can still be read before it is rolled back. */
        IF XACT_STATE() <> 0
        BEGIN
            SELECT @P2 = COUNT(*) FROM dbo.VoterParticipation;
            SELECT @B2 = COUNT(*) FROM dbo.Ballots;
        END;
    END CATCH;
END TRY
BEGIN CATCH
    IF @Err = 0 SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-02', N'Same voter votes again',
    CASE WHEN @Err = 50007 AND @P1 = @P0 + 1 AND @B1 = @B0 + 1
               AND COALESCE(@P2, @P0) <= @P0 + 1 AND COALESCE(@B2, @B0) <= @B0 + 1
         THEN N'PASS' ELSE N'FAIL' END,
    CONCAT(N'error=', @Err, N', rows after first vote +', @P1 - @P0, N'/+', @B1 - @B0,
           N', never more than +1 after second attempt'));

/* =====================================================================================
   T-03  Direct second insert into VoterParticipation -> unique-key violation
   ===================================================================================== */
SET @Err = 0;
BEGIN TRY
    BEGIN TRANSACTION;
    INSERT INTO dbo.VoterParticipation (VoterId, ElectionId) VALUES (@VoterId, @Active);
    INSERT INTO dbo.VoterParticipation (VoterId, ElectionId) VALUES (@VoterId, @Active);
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-03', N'Direct duplicate insert into VoterParticipation',
    CASE WHEN @Err IN (2601, 2627) THEN N'PASS' ELSE N'FAIL' END, CONCAT(N'error=', @Err));

/* =====================================================================================
   T-04  Candidate of another constituency -> 50006
   ===================================================================================== */
SET @Err = 0;
BEGIN TRY
    BEGIN TRANSACTION;
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @OtherSeatCandidate;
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-04', N'Candidate of another constituency',
    CASE WHEN @Err = 50006 THEN N'PASS' ELSE N'FAIL' END, CONCAT(N'error=', @Err));

/* =====================================================================================
   T-05  Candidate with Pending or Rejected scrutiny -> 50005
   ===================================================================================== */
SET @Err = 0; SET @Err2 = 0;
BEGIN TRY
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @PendingCandidate;
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;

/* The Rejected nominee stands in PA-2, so voter01 is moved to PA-2 for this check. */
BEGIN TRY
    BEGIN TRANSACTION;
    UPDATE dbo.VoterConstituencies
    SET ConstituencyId = (SELECT ConstituencyId FROM dbo.Candidates WHERE CandidateId = @RejectedCandidate)
    WHERE VoterId = @VoterId AND ConstituencyType = N'PA';
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @RejectedCandidate;
END TRY
BEGIN CATCH
    SET @Err2 = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-05', N'Candidate with Pending or Rejected scrutiny',
    CASE WHEN @Err = 50005 AND @Err2 = 50005 THEN N'PASS' ELSE N'FAIL' END,
    CONCAT(N'pending error=', @Err, N', rejected error=', @Err2));

/* =====================================================================================
   T-06  Candidate of a different election -> 50004
   ===================================================================================== */
SET @Err = 0;
BEGIN TRY
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @ClosedCandidate;
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-06', N'Candidate of a different election',
    CASE WHEN @Err = 50004 THEN N'PASS' ELSE N'FAIL' END, CONCAT(N'error=', @Err));

/* =====================================================================================
   T-07  Election Upcoming -> 50002
   ===================================================================================== */
SET @Err = 0;
BEGIN TRY
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Upcoming, @CandidateId = @UpcomingCandidate;
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-07', N'Vote in an Upcoming election',
    CASE WHEN @Err = 50002 THEN N'PASS' ELSE N'FAIL' END, CONCAT(N'error=', @Err));

/* =====================================================================================
   T-08  Election Closed -> 50002
   ===================================================================================== */
SET @Err = 0;
BEGIN TRY
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Closed, @CandidateId = @ClosedCandidate;
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-08', N'Vote in a Closed election',
    CASE WHEN @Err = 50002 THEN N'PASS' ELSE N'FAIL' END, CONCAT(N'error=', @Err));

/* =====================================================================================
   T-09  Voter not eligible for the election -> 50003
   ===================================================================================== */
SET @Err = 0;
BEGIN TRY
    BEGIN TRANSACTION;
    DELETE FROM dbo.VoterEligibility WHERE VoterId = @VoterId AND ElectionId = @Active;
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @GoodCandidate;
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-09', N'Voter not eligible',
    CASE WHEN @Err = 50003 THEN N'PASS' ELSE N'FAIL' END, CONCAT(N'error=', @Err));

/* =====================================================================================
   T-10  Voter Pending, or email not verified -> 50001
   ===================================================================================== */
SET @Err = 0; SET @Err2 = 0;
BEGIN TRY
    BEGIN TRANSACTION;
    UPDATE dbo.Voters SET ApprovalStatus = N'Pending' WHERE VoterId = @VoterId;
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @GoodCandidate;
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;

BEGIN TRY
    BEGIN TRANSACTION;
    UPDATE u SET IsEmailVerified = 0
    FROM dbo.Users u JOIN dbo.Voters v ON v.UserId = u.UserId
    WHERE v.VoterId = @VoterId;
    EXEC dbo.sp_CastVote @VoterId = @VoterId, @ElectionId = @Active, @CandidateId = @GoodCandidate;
END TRY
BEGIN CATCH
    SET @Err2 = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-10', N'Voter Pending or email not verified',
    CASE WHEN @Err = 50001 AND @Err2 = 50001 THEN N'PASS' ELSE N'FAIL' END,
    CONCAT(N'pending error=', @Err, N', unverified error=', @Err2));

/* =====================================================================================
   T-11  Direct INSERT INTO Ballots for a non-Active election -> 50010 (trigger)
   ===================================================================================== */
SET @Err = 0;
BEGIN TRY
    BEGIN TRANSACTION;
    INSERT INTO dbo.Ballots (ElectionId, CandidateId) VALUES (@Closed, @ClosedCandidate);
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-11', N'Direct ballot insert into a Closed election',
    CASE WHEN @Err = 50010 THEN N'PASS' ELSE N'FAIL' END, CONCAT(N'error=', @Err));

/* =====================================================================================
   T-12  Failed votes leave no row in either table (procedure's own rollback, no outer transaction)
   ===================================================================================== */
SELECT @P0 = COUNT(*) FROM dbo.VoterParticipation;
SELECT @B0 = COUNT(*) FROM dbo.Ballots;
SET @Ok = 1;
BEGIN TRY EXEC dbo.sp_CastVote @VoterId, @Active, @OtherSeatCandidate; SET @Ok = 0; END TRY BEGIN CATCH END CATCH;
BEGIN TRY EXEC dbo.sp_CastVote @VoterId, @Active, @PendingCandidate;   SET @Ok = 0; END TRY BEGIN CATCH END CATCH;
BEGIN TRY EXEC dbo.sp_CastVote @VoterId, @Active, @ClosedCandidate;    SET @Ok = 0; END TRY BEGIN CATCH END CATCH;
BEGIN TRY EXEC dbo.sp_CastVote @VoterId, @Upcoming, @UpcomingCandidate; SET @Ok = 0; END TRY BEGIN CATCH END CATCH;
SELECT @P1 = COUNT(*) FROM dbo.VoterParticipation;
SELECT @B1 = COUNT(*) FROM dbo.Ballots;
INSERT INTO #Results VALUES (N'T-12', N'Failed votes leave no rows (rollback)',
    CASE WHEN @Ok = 1 AND @P1 = @P0 AND @B1 = @B0 AND @@TRANCOUNT = 0 THEN N'PASS' ELSE N'FAIL' END,
    CONCAT(N'participation change=', @P1 - @P0, N', ballot change=', @B1 - @B0, N', open transactions=', @@TRANCOUNT));

/* =====================================================================================
   T-13  Ballots has no column or foreign key that references a voter
   ===================================================================================== */
INSERT INTO #Results VALUES (N'T-13', N'Ballots has no voter reference (metadata)',
    CASE WHEN NOT EXISTS (SELECT 1 FROM sys.columns
                          WHERE object_id = OBJECT_ID(N'dbo.Ballots') AND (name LIKE N'%Voter%' OR name LIKE N'%User%'))
          AND NOT EXISTS (SELECT 1 FROM sys.foreign_keys
                          WHERE parent_object_id = OBJECT_ID(N'dbo.Ballots')
                            AND referenced_object_id IN (OBJECT_ID(N'dbo.Voters'), OBJECT_ID(N'dbo.VoterParticipation'), OBJECT_ID(N'dbo.Users')))
         THEN N'PASS' ELSE N'FAIL' END,
    N'columns: BallotId, ElectionId, CandidateId, CastAt');

/* =====================================================================================
   T-14  Update an election and a candidate -> matching AuditLogs rows
   ===================================================================================== */
SET @Err = 0; SET @Ok = 0;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @MaxLog INT = (SELECT COALESCE(MAX(LogId), 0) FROM dbo.AuditLogs);
    UPDATE dbo.Elections  SET Title = Title + N' (edited)'      WHERE ElectionId = @Upcoming;
    UPDATE dbo.Candidates SET FullName = FullName + N' (edited)' WHERE CandidateId = @UpcomingCandidate;
    IF EXISTS (SELECT 1 FROM dbo.AuditLogs WHERE LogId > @MaxLog AND TableName = N'Elections'  AND Action = N'Update'
                                            AND Details LIKE N'%(edited)%')
       AND EXISTS (SELECT 1 FROM dbo.AuditLogs WHERE LogId > @MaxLog AND TableName = N'Candidates' AND Action = N'Update'
                                            AND Details LIKE N'%(edited)%')
        SET @Ok = 1;
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-14', N'Audit rows written for Elections and Candidates updates',
    CASE WHEN @Err = 0 AND @Ok = 1 THEN N'PASS' ELSE N'FAIL' END, CONCAT(N'error=', @Err));

/* =====================================================================================
   T-15  Results procedures on a non-Closed election -> 50020
   ===================================================================================== */
SET @Err = 0; SET @Err2 = 0; SET @Err3 = 0;
BEGIN TRY EXEC dbo.sp_GetConstituencyResults @ElectionId = @Active; END TRY BEGIN CATCH SET @Err  = ERROR_NUMBER(); END CATCH;
BEGIN TRY EXEC dbo.sp_GetPartySeats @ElectionId = @Active;          END TRY BEGIN CATCH SET @Err2 = ERROR_NUMBER(); END CATCH;
BEGIN TRY EXEC dbo.sp_GetTurnout @ElectionId = @Active;             END TRY BEGIN CATCH SET @Err3 = ERROR_NUMBER(); END CATCH;
INSERT INTO #Results VALUES (N'T-15', N'Results refused before the election is closed',
    CASE WHEN @Err = 50020 AND @Err2 = 50020 AND @Err3 = 50020 THEN N'PASS' ELSE N'FAIL' END,
    CONCAT(N'errors=', @Err, N'/', @Err2, N'/', @Err3));

/* =====================================================================================
   T-16  Results on the closed demo election equal hand-calculated numbers
   ===================================================================================== */
CREATE TABLE #R (ElectionId INT, ConstituencyId INT, ConstituencyCode NVARCHAR(20), CityId INT, CityName NVARCHAR(60),
                 ProvinceId INT, ProvinceName NVARCHAR(50), CandidateId INT, CandidateName NVARCHAR(100), PartyId INT NULL,
                 PartyName NVARCHAR(100), Votes INT, ConstituencyTotalVotes INT, VotePercent DECIMAL(5,2), VoteRank INT,
                 IsWinner BIT, IsTie BIT, WinningMargin INT NULL);
CREATE TABLE #S (PartyId INT NULL, PartyName NVARCHAR(100), Seats INT);
CREATE TABLE #T (GroupId INT, GroupName NVARCHAR(60), EligibleVoters INT, VotesCast INT, TurnoutPercent DECIMAL(5,2));
CREATE TABLE #TP (GroupId INT, GroupName NVARCHAR(60), EligibleVoters INT, VotesCast INT, TurnoutPercent DECIMAL(5,2));

INSERT INTO #R  EXEC dbo.sp_GetConstituencyResults @ElectionId = @Closed;
INSERT INTO #S  EXEC dbo.sp_GetPartySeats @ElectionId = @Closed;
INSERT INTO #T  EXEC dbo.sp_GetTurnout @ElectionId = @Closed, @GroupBy = N'Overall';
INSERT INTO #TP EXEC dbo.sp_GetTurnout @ElectionId = @Closed, @GroupBy = N'Province';

DECLARE @Mismatches INT = 0;
DECLARE @HasSynthetic BIT = CASE WHEN EXISTS (SELECT 1 FROM dbo.Users WHERE Email LIKE N'%@synthetic.digiballot.local') THEN 1 ELSE 0 END;

/* Always: procedures agree with an independent recount from the base tables. */
SET @Mismatches += (SELECT COUNT(*) FROM #R r
                    WHERE r.Votes <> (SELECT COUNT(*) FROM dbo.Ballots b WHERE b.ElectionId = @Closed AND b.CandidateId = r.CandidateId));
SET @Mismatches += (SELECT COUNT(*) FROM (SELECT ConstituencyId FROM #R GROUP BY ConstituencyId
                                          HAVING SUM(CAST(IsWinner AS INT)) > 1) x);
SET @Mismatches += CASE WHEN (SELECT SUM(VotesCast) FROM #T) = (SELECT COUNT(*) FROM dbo.VoterParticipation WHERE ElectionId = @Closed)
                         AND (SELECT SUM(VotesCast) FROM #T) = (SELECT COUNT(*) FROM dbo.Ballots WHERE ElectionId = @Closed)
                        THEN 0 ELSE 1 END;
SET @Mismatches += CASE WHEN (SELECT SUM(Seats) FROM #S) = (SELECT COUNT(*) FROM #R WHERE IsWinner = 1) THEN 0 ELSE 1 END;

/* Only without synthetic data: the hand-calculated sample numbers. */
IF @HasSynthetic = 0
BEGIN
    SET @Mismatches += CASE WHEN EXISTS (SELECT 1 FROM #R WHERE CandidateName = N'Ahmed Raza'     AND Votes = 5 AND IsWinner = 1 AND WinningMargin = 3 AND VotePercent = 62.50) THEN 0 ELSE 1 END;
    SET @Mismatches += CASE WHEN EXISTS (SELECT 1 FROM #R WHERE CandidateName = N'Usman Tariq'    AND Votes = 3 AND IsWinner = 1 AND WinningMargin = 1 AND VotePercent = 50.00) THEN 0 ELSE 1 END;
    SET @Mismatches += CASE WHEN EXISTS (SELECT 1 FROM #R WHERE CandidateName = N'Zainab Hussain' AND Votes = 3 AND IsWinner = 1 AND WinningMargin = 1 AND PartyName = N'Independent') THEN 0 ELSE 1 END;
    SET @Mismatches += CASE WHEN (SELECT COUNT(*) FROM #R WHERE ConstituencyCode = N'NA-3' AND IsTie = 1) = 3
                             AND NOT EXISTS (SELECT 1 FROM #R WHERE ConstituencyCode = N'NA-3' AND IsWinner = 1) THEN 0 ELSE 1 END;
    SET @Mismatches += CASE WHEN EXISTS (SELECT 1 FROM #S WHERE PartyName = N'Unity Progress Party'  AND Seats = 1)
                             AND EXISTS (SELECT 1 FROM #S WHERE PartyName = N'Green Valley Alliance' AND Seats = 1)
                             AND EXISTS (SELECT 1 FROM #S WHERE PartyName = N'Reform Movement'       AND Seats = 0)
                             AND EXISTS (SELECT 1 FROM #S WHERE PartyName = N'Citizens Front'        AND Seats = 0)
                             AND EXISTS (SELECT 1 FROM #S WHERE PartyName = N'Independent' AND PartyId IS NULL AND Seats = 1) THEN 0 ELSE 1 END;
    SET @Mismatches += CASE WHEN EXISTS (SELECT 1 FROM #T  WHERE EligibleVoters = 40 AND VotesCast = 29 AND TurnoutPercent = 72.50) THEN 0 ELSE 1 END;
    SET @Mismatches += CASE WHEN EXISTS (SELECT 1 FROM #TP WHERE GroupName = N'Punjab' AND EligibleVoters = 20 AND VotesCast = 14 AND TurnoutPercent = 70.00)
                             AND EXISTS (SELECT 1 FROM #TP WHERE GroupName = N'Sindh'  AND EligibleVoters = 20 AND VotesCast = 15 AND TurnoutPercent = 75.00) THEN 0 ELSE 1 END;
END;

INSERT INTO #Results VALUES (N'T-16', N'Closed-election results equal expected numbers',
    CASE WHEN @Mismatches = 0 THEN N'PASS' ELSE N'FAIL' END,
    CONCAT(N'mismatches=', @Mismatches,
           CASE WHEN @HasSynthetic = 1 THEN N' (synthetic data present: checked against recount)'
                ELSE N' (checked against hand-calculated numbers)' END));

/* =====================================================================================
   T-17  NA slot pointing at a PA constituency -> foreign-key error 547
   ===================================================================================== */
SET @Err = 0;
BEGIN TRY
    BEGIN TRANSACTION;
    DELETE FROM dbo.VoterConstituencies WHERE VoterId = @VoterId AND ConstituencyType = N'NA';
    INSERT INTO dbo.VoterConstituencies (VoterId, ConstituencyType, ConstituencyId) VALUES (@VoterId, N'NA', @VoterPa);
END TRY
BEGIN CATCH
    SET @Err = ERROR_NUMBER();
END CATCH;
IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
INSERT INTO #Results VALUES (N'T-17', N'NA slot pointing at a PA constituency',
    CASE WHEN @Err = 547 THEN N'PASS' ELSE N'FAIL' END, CONCAT(N'error=', @Err));

/* =====================================================================================
   T-18  As digiballot_app: SELECT from Ballots and DELETE from AuditLogs -> permission denied (229)
   ===================================================================================== */
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'digiballot_app')
BEGIN
    INSERT INTO #Results VALUES (N'T-18', N'Application login permissions', N'SKIP',
        N'digiballot_app not found: run DigiBallot_AppLogin.sql first');
END
ELSE
BEGIN
    DECLARE @Dummy INT;
    SET @Err = 0; SET @Err2 = 0; SET @Err3 = 0;

    EXECUTE AS USER = N'digiballot_app';
    BEGIN TRY SELECT TOP (1) @Dummy = BallotId FROM dbo.Ballots; END TRY BEGIN CATCH SET @Err = ERROR_NUMBER(); END CATCH;
    BEGIN TRY
        BEGIN TRANSACTION;
        DELETE FROM dbo.AuditLogs WHERE LogId = -1;
    END TRY
    BEGIN CATCH
        SET @Err2 = ERROR_NUMBER();
    END CATCH;
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    /* Positive control: the app may read voters. */
    BEGIN TRY SELECT TOP (1) @Dummy = VoterId FROM dbo.Voters; END TRY BEGIN CATCH SET @Err3 = ERROR_NUMBER(); END CATCH;
    REVERT;

    INSERT INTO #Results VALUES (N'T-18', N'Application login permissions',
        CASE WHEN @Err = 229 AND @Err2 = 229 AND @Err3 = 0 THEN N'PASS' ELSE N'FAIL' END,
        CONCAT(N'SELECT Ballots error=', @Err, N', DELETE AuditLogs error=', @Err2, N', SELECT Voters error=', @Err3));
END;

/* =====================================================================================
   T-19  Speed (meaningful after DigiBallot_SyntheticData.sql): each procedure and the voter list page
   ===================================================================================== */
DECLARE @t0 DATETIME2, @msResults INT, @msSeats INT, @msTurnout INT, @msVoters INT;
DECLARE @VoterTotal INT;

SET STATISTICS TIME ON;

TRUNCATE TABLE #R;
SET @t0 = SYSDATETIME();
INSERT INTO #R EXEC dbo.sp_GetConstituencyResults @ElectionId = @Closed;
SET @msResults = DATEDIFF(MILLISECOND, @t0, SYSDATETIME());

TRUNCATE TABLE #S;
SET @t0 = SYSDATETIME();
INSERT INTO #S EXEC dbo.sp_GetPartySeats @ElectionId = @Closed;
SET @msSeats = DATEDIFF(MILLISECOND, @t0, SYSDATETIME());

TRUNCATE TABLE #TP;
SET @t0 = SYSDATETIME();
INSERT INTO #TP EXEC dbo.sp_GetTurnout @ElectionId = @Closed, @GroupBy = N'Constituency';
SET @msTurnout = DATEDIFF(MILLISECOND, @t0, SYSDATETIME());

/* Same shape as the admin voter list: one page of 20 plus the total count. */
SET @t0 = SYSDATETIME();
SELECT @VoterTotal = COUNT(*) FROM dbo.Voters WHERE ApprovalStatus = N'Approved';
SELECT v.VoterId, u.FullName, u.Email, v.SampleCnic, v.ApprovalStatus
INTO #VoterPage
FROM dbo.Voters v
JOIN dbo.Users u ON u.UserId = v.UserId
WHERE v.ApprovalStatus = N'Approved'
ORDER BY v.VoterId
OFFSET 0 ROWS FETCH NEXT 20 ROWS ONLY;
SET @msVoters = DATEDIFF(MILLISECOND, @t0, SYSDATETIME());

SET STATISTICS TIME OFF;

INSERT INTO #Results VALUES (N'T-19', N'Speed: results, seats, turnout, voter list page',
    CASE WHEN @msResults < 3000 AND @msSeats < 3000 AND @msTurnout < 3000 AND @msVoters < 3000 THEN N'PASS' ELSE N'FAIL' END,
    CONCAT(N'results ', @msResults, N' ms, seats ', @msSeats, N' ms, turnout ', @msTurnout,
           N' ms, voter page ', @msVoters, N' ms (', @VoterTotal, N' approved voters)'));

DROP TABLE #VoterPage;
DROP TABLE #R;
DROP TABLE #S;
DROP TABLE #T;
DROP TABLE #TP;

/* =====================================================================================
   Summary
   ===================================================================================== */
DECLARE @Line NVARCHAR(700);
DECLARE result_cursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT CONCAT(Outcome, N'  ', TestId, N'  ', TestName, N'  [', Detail, N']') FROM #Results ORDER BY TestId;
OPEN result_cursor;
FETCH NEXT FROM result_cursor INTO @Line;
WHILE @@FETCH_STATUS = 0
BEGIN
    PRINT @Line;
    FETCH NEXT FROM result_cursor INTO @Line;
END;
CLOSE result_cursor;
DEALLOCATE result_cursor;

PRINT CONCAT(N'Passed: ', (SELECT COUNT(*) FROM #Results WHERE Outcome = N'PASS'),
             N', Failed: ', (SELECT COUNT(*) FROM #Results WHERE Outcome = N'FAIL'),
             N', Skipped: ', (SELECT COUNT(*) FROM #Results WHERE Outcome = N'SKIP'));

SELECT TestId, TestName, Outcome, Detail FROM #Results ORDER BY TestId;
GO
