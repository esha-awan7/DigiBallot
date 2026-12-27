# DigiBallot: Database Schema

Document 2 of 3. Database: Microsoft SQL Server, database name `DigiBallot`.
The 14 tables below match the proposal's Table 3 and ERD. Column types are my choice (the ERD image is too small to read exact sizes), so **this document is the reference** and the ERD in the final report should be regenerated from the finished script using the SSMS database diagram tool.

Database-first: the script `database/DigiBallot.sql` is the source of truth. EF Core mapping is written by hand to match it.

---

## 1. Naming rules and conventions

| Object | Rule | Example |
|---|---|---|
| Table | Plural PascalCase | `VoterParticipation`, `Candidates` |
| Column | PascalCase; primary key `<Singular>Id` | `CandidateId` |
| Primary key | `PK_<Table>` | `PK_Candidates` |
| Foreign key | `FK_<Child>_<Parent>` (add column name if several) | `FK_Cities_Provinces` |
| Unique | `UQ_<Table>_<Columns>` | `UQ_Users_Email` |
| Check | `CK_<Table>_<Rule>` | `CK_Elections_Dates` |
| Default | `DF_<Table>_<Column>` | `DF_Users_CreatedAt` |
| Index | `IX_<Table>_<Columns>` | `IX_Candidates_ElectionId_ConstituencyId` |
| Stored procedure | `sp_<Verb><Noun>` (as named in the proposal) | `sp_CastVote` |
| Trigger | `trg_<Table>_<Purpose>` | `trg_Ballots_RequireActiveElection` |
| View | `vw_<Name>` | `vw_ConstituencyResults` |

* Primary keys are `INT IDENTITY(1,1)` except pure link tables, which use composite keys.
* Text columns are `NVARCHAR`. Enumerations are stored as readable text with a `CHECK` constraint (EF Core maps them to C# enums with string conversion).
* System timestamps (`CreatedAt`, `CastAt`, `ChangedAt`, `ExpiresAt`) are **UTC** (`SYSUTCDATETIME()`), shown in Pakistan time (UTC+5) by the UI. Election `StartDate` and `EndDate` are entered and shown as Pakistan wall-clock time, without conversion.
* Every object in the script has a short comment.

---

## 2. The 14 tables

### 2.1 Entity relationship diagram

```mermaid
erDiagram
    Provinces ||--o{ Cities : "has"
    Cities ||--o{ Constituencies : "has"
    Constituencies ||--o{ VoterConstituencies : "assigned to"
    Constituencies ||--o{ Candidates : "contested in"
    Users ||--o| Voters : "has profile"
    Users ||--o{ EmailOtps : "receives"
    Users |o--o{ AuditLogs : "changed by"
    Voters ||--o{ VoterConstituencies : "belongs to"
    Voters ||--o{ VoterEligibility : "may vote in"
    Elections ||--o{ VoterEligibility : "allows"
    VoterEligibility ||--o| VoterParticipation : "may become"
    Voters ||--o{ VoterParticipation : "took part"
    Elections ||--o{ VoterParticipation : "recorded in"
    Elections ||--o{ Candidates : "has"
    PoliticalParties |o--o{ Candidates : "fields"
    Elections ||--o{ Ballots : "contains"
    Candidates ||--o{ Ballots : "receives"

    Provinces {
        int ProvinceId PK
        string ProvinceName UK
        string ProvinceCode UK
    }
    Cities {
        int CityId PK
        int ProvinceId FK
        string CityName
    }
    Constituencies {
        int ConstituencyId PK
        int CityId FK
        string Code UK
        string ConstituencyType
    }
    Users {
        int UserId PK
        string FullName
        string Email UK
        string PasswordHash
        string Role
        bool IsEmailVerified
        datetime CreatedAt
    }
    Voters {
        int VoterId PK
        int UserId FK
        string SampleCnic UK
        string UnionCouncil
        string PollingStationNo
        string ApprovalStatus
    }
    VoterConstituencies {
        int VoterId PK
        string ConstituencyType PK
        int ConstituencyId FK
    }
    PoliticalParties {
        int PartyId PK
        string PartyName UK
        string Symbol
    }
    Elections {
        int ElectionId PK
        string Title
        string ElectionType
        datetime StartDate
        datetime EndDate
        string Status
    }
    Candidates {
        int CandidateId PK
        int ElectionId FK
        int ConstituencyId FK
        int PartyId FK
        string FullName
        string ScrutinyStatus
    }
    VoterEligibility {
        int VoterId PK
        int ElectionId PK
    }
    VoterParticipation {
        int ParticipationId PK
        int VoterId FK
        int ElectionId FK
    }
    Ballots {
        int BallotId PK
        int ElectionId FK
        int CandidateId FK
        datetime CastAt
    }
    EmailOtps {
        int OtpId PK
        int UserId FK
        string OtpHash
        datetime ExpiresAt
        bool IsUsed
        int AttemptCount
    }
    AuditLogs {
        int LogId PK
        string TableName
        string Action
        int ChangedBy FK
        datetime ChangedAt
        string Details
    }
```

Reading guide: the left side is identity (Users, Voters, OTP, audit), the top right is geography, the centre and bottom is the election and voting core. **There is no line between `Voters`/`VoterParticipation` and `Ballots`**: that missing link is the ballot-privacy design.

### 2.2 Geography

**Provinces**: sample provinces and territories.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| ProvinceId | INT IDENTITY | no | PK |
| ProvinceName | NVARCHAR(50) | no | UNIQUE |
| ProvinceCode | NVARCHAR(5) | no | UNIQUE |

**Cities**: parent Province, parent of Constituencies.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| CityId | INT IDENTITY | no | PK |
| ProvinceId | INT | no | FK → Provinces |
| CityName | NVARCHAR(60) | no | UNIQUE (ProvinceId, CityName) |

**Constituencies** (halqa): each belongs to one main city (sample-data simplification stated in the proposal).

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| ConstituencyId | INT IDENTITY | no | PK |
| CityId | INT | no | FK → Cities |
| Code | NVARCHAR(20) | no | UNIQUE (for example `NA-1`, `PA-3`) |
| ConstituencyType | NVARCHAR(5) | no | CHECK IN (`NA`, `PA`, `Local`); CHECK `Code LIKE ConstituencyType + '-%'` |
| | | | UNIQUE (ConstituencyId, ConstituencyType), the target of the composite foreign keys below |

### 2.3 Identity and access

**Users**: login accounts for both roles.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| UserId | INT IDENTITY | no | PK |
| FullName | NVARCHAR(100) | no | |
| Email | NVARCHAR(254) | no | UNIQUE (case-insensitive collation) |
| PasswordHash | NVARCHAR(256) | no | salted PBKDF2 hash (salt is inside the value) |
| Role | NVARCHAR(10) | no | CHECK IN (`Admin`, `Voter`) |
| IsEmailVerified | BIT | no | DEFAULT 0 |
| CreatedAt | DATETIME2(0) | no | DEFAULT `SYSUTCDATETIME()` |

**Voters**: voter profile, one per voter user.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| VoterId | INT IDENTITY | no | PK |
| UserId | INT | no | FK → Users, UNIQUE (one profile per user) |
| SampleCnic | NVARCHAR(15) | no | UNIQUE; CHECK format `#####-#######-#` |
| UnionCouncil | NVARCHAR(60) | no | sample UC |
| PollingStationNo | NVARCHAR(20) | no | sample polling station |
| ApprovalStatus | NVARCHAR(10) | no | DEFAULT `Pending`; CHECK IN (`Pending`, `Approved`, `Rejected`) |

**VoterConstituencies**: one NA and one PA constituency per voter.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| VoterId | INT | no | PK part 1; FK → Voters, ON DELETE CASCADE |
| ConstituencyType | NVARCHAR(5) | no | PK part 2; CHECK IN (`NA`, `PA`) |
| ConstituencyId | INT | no | composite FK (ConstituencyId, ConstituencyType) → Constituencies |

The composite foreign key means the database itself refuses an NA slot that points to a PA constituency. No trigger or service check is needed for this rule.

**EmailOtps**: one row per OTP issued.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| OtpId | INT IDENTITY | no | PK |
| UserId | INT | no | FK → Users, ON DELETE CASCADE |
| OtpHash | VARCHAR(64) | no | hex of HMAC-SHA256 (never the OTP itself) |
| ExpiresAt | DATETIME2(0) | no | created time + 5 minutes; set to now to cancel |
| IsUsed | BIT | no | DEFAULT 0; becomes 1 only on a successful verify |
| AttemptCount | INT | no | DEFAULT 0; CHECK >= 0 |

### 2.4 Election core

**PoliticalParties**

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| PartyId | INT IDENTITY | no | PK |
| PartyName | NVARCHAR(100) | no | UNIQUE |
| Symbol | NVARCHAR(50) | no | text name of the symbol |

**Elections**

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| ElectionId | INT IDENTITY | no | PK |
| Title | NVARCHAR(150) | no | |
| ElectionType | NVARCHAR(10) | no | CHECK IN (`National`, `Provincial`) |
| StartDate | DATETIME2(0) | no | |
| EndDate | DATETIME2(0) | no | CHECK `EndDate > StartDate` |
| Status | NVARCHAR(10) | no | DEFAULT `Upcoming`; CHECK IN (`Upcoming`, `Active`, `Closed`) |

**Candidates**: a person standing in one constituency of one election.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| CandidateId | INT IDENTITY | no | PK |
| ElectionId | INT | no | FK → Elections |
| ConstituencyId | INT | no | FK → Constituencies |
| PartyId | INT | **yes** | FK → PoliticalParties; NULL means independent |
| FullName | NVARCHAR(100) | no | |
| ScrutinyStatus | NVARCHAR(10) | no | DEFAULT `Pending`; CHECK IN (`Pending`, `Approved`, `Rejected`) |
| | | | UNIQUE (ElectionId, ConstituencyId, FullName) |
| | | | UNIQUE (ElectionId, CandidateId), target of the Ballots composite FK |
| | | | UNIQUE filtered index (ElectionId, ConstituencyId, PartyId) WHERE PartyId IS NOT NULL: one candidate per party per seat |

**VoterEligibility**: which voter may vote in which election.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| VoterId | INT | no | PK part 1; FK → Voters, ON DELETE CASCADE |
| ElectionId | INT | no | PK part 2; FK → Elections, ON DELETE CASCADE |

### 2.5 Voting (the privacy split)

**VoterParticipation**: records *that* a voter voted. Deliberately has **no timestamp and no candidate**.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| ParticipationId | INT IDENTITY | no | PK |
| VoterId | INT | no | FK → Voters |
| ElectionId | INT | no | FK → Elections |
| | | | **UNIQUE (VoterId, ElectionId)**: the duplicate-vote guard |
| | | | composite FK (VoterId, ElectionId) → VoterEligibility: only an eligible voter can have a participation row |

**Ballots**: records *what* was voted. Deliberately has **no voter column**.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| BallotId | INT IDENTITY | no | PK |
| ElectionId | INT | no | FK → Elections |
| CandidateId | INT | no | composite FK (ElectionId, CandidateId) → Candidates: the candidate must belong to the same election |
| CastAt | DATETIME2(0) | no | DEFAULT `SYSUTCDATETIME()` |

Why two foreign keys on `Ballots` and on `VoterParticipation`: the plain ones mirror the ERD in the proposal; the composite ones add an integrity guarantee at no cost.

### 2.6 Audit

**AuditLogs**: written only by triggers.

| Column | Type | Null | Key / constraint |
|---|---|---|---|
| LogId | INT IDENTITY | no | PK |
| TableName | NVARCHAR(50) | no | `Elections` or `Candidates` |
| Action | NVARCHAR(10) | no | CHECK IN (`Insert`, `Update`, `Delete`) |
| ChangedBy | INT | **yes** | FK → Users; NULL if changed outside the app (for example in SSMS) |
| ChangedAt | DATETIME2(0) | no | DEFAULT `SYSUTCDATETIME()` |
| Details | NVARCHAR(MAX) | no | JSON with the key and the old and new values |

---

## 3. Delete behaviour (summary of decision D7)

| Parent | Child | Rule |
|---|---|---|
| Voters | VoterConstituencies, VoterEligibility | cascade |
| Elections | VoterEligibility | cascade |
| Users | EmailOtps | cascade |
| Everything else | | **no action** (delete is blocked while the row is still used) |

Consequences: a voter who has voted cannot be deleted (participation blocks it). An election with candidates, ballots or participation cannot be deleted. A constituency with voters or candidates cannot be deleted. The service layer catches the SQL error and shows a plain message.

---

## 4. Indexes

Every foreign key column has an index (NFR), mostly as the leading column of a composite or unique index.

| Index | Columns | Purpose |
|---|---|---|
| IX_Cities_ProvinceId | ProvinceId | province to cities |
| IX_Constituencies_CityId | CityId | city to constituencies |
| IX_Voters (unique on UserId, SampleCnic) | | lookup at login, duplicate CNIC check |
| IX_Voters_ApprovalStatus | ApprovalStatus | admin approval queue |
| IX_VoterConstituencies_ConstituencyId | ConstituencyId | voters per constituency, turnout |
| IX_Candidates_ElectionId_ConstituencyId | ElectionId, ConstituencyId | ballot and results |
| IX_Candidates_ConstituencyId | ConstituencyId | constituency to candidates |
| IX_Candidates_PartyId | PartyId | party to candidates |
| IX_VoterEligibility_ElectionId | ElectionId | eligible count per election |
| UQ_VoterParticipation_VoterId_ElectionId | VoterId, ElectionId | duplicate vote guard (also the voter-status lookup) |
| IX_VoterParticipation_ElectionId | ElectionId | votes cast per election |
| IX_Ballots_ElectionId_CandidateId | ElectionId, CandidateId | vote counting |
| IX_EmailOtps_UserId | UserId | latest OTP per user |
| IX_AuditLogs_ChangedBy | ChangedBy | FK |
| IX_AuditLogs_ChangedAt | ChangedAt DESC | newest-first audit list |

---

## 5. View

**`vw_ConstituencyResults`** is the single place where winner logic is written, so results, party seats and margins can never disagree.

Logic in order:
1. For each **Approved** candidate: `Votes` = count of its ballots (0 if none).
2. Per `(ElectionId, ConstituencyId)`: `ConstituencyTotalVotes`, `VotePercent = 100 × Votes ÷ total` (0 if total is 0), `VoteRank = RANK() ORDER BY Votes DESC`.
3. `IsTie` = more than one candidate has rank 1 **and** top votes > 0.
4. `IsWinner` = rank 1, top votes > 0, and not a tie.
5. `WinningMargin` (winner row only) = winner votes − runner-up votes (runner-up counts as 0 if there is none).

Columns: `ElectionId, ConstituencyId, ConstituencyCode, CityId, CityName, ProvinceId, ProvinceName, CandidateId, CandidateName, PartyId, PartyName (Independent when no party), Votes, ConstituencyTotalVotes, VotePercent, VoteRank, IsWinner, IsTie, WinningMargin`.

The view is not callable by the app login directly. The procedures read it through ownership chaining.

---

## 6. Stored procedures

All procedures: `SET NOCOUNT ON`, parameters validated, errors raised with `THROW` and a fixed error number so the application can show a friendly message.

### 6.1 Error numbers

| No. | Message shown to the user | Raised by |
|---|---|---|
| 50001 | Voter is not approved or email is not verified. | sp_CastVote |
| 50002 | Election is not active. | sp_CastVote |
| 50003 | Voter is not eligible for this election. | sp_CastVote |
| 50004 | Candidate does not belong to this election. | sp_CastVote |
| 50005 | Candidate is not approved. | sp_CastVote |
| 50006 | Candidate is not in the voter's constituency. | sp_CastVote |
| 50007 | Voter has already voted in this election. | sp_CastVote |
| 50010 | Votes are accepted only in Active elections. | trigger on Ballots |
| 50020 | Results are available only after the election is closed. | result procedures |

### 6.2 `sp_CastVote (@VoterId INT, @ElectionId INT, @CandidateId INT)`

```
SET XACT_ABORT ON
BEGIN TRANSACTION
  1  voter exists, Voters.ApprovalStatus = Approved, Users.IsEmailVerified = 1   else 50001
  2  election exists and Status = Active                                           else 50002
  3  row exists in VoterEligibility (VoterId, ElectionId)                          else 50003
  4  candidate exists and Candidates.ElectionId = @ElectionId                      else 50004
  5  candidate ScrutinyStatus = Approved                                           else 50005
  6  required type = NA if election is National, PA if Provincial;
     voter's VoterConstituencies row of that type has the same ConstituencyId
     as the candidate                                                              else 50006
  7  no row in VoterParticipation for (VoterId, ElectionId)                        else 50007
  8  INSERT VoterParticipation (VoterId, ElectionId)
  9  INSERT Ballots (ElectionId, CandidateId)          -- no voter column
COMMIT
CATCH: roll back; if the error is a unique-key violation (2601 or 2627)
       from step 8, raise 50007 (covers two simultaneous votes); otherwise re-throw.
```

Step 7 is a friendly early check. The unique constraint in step 8 is the real guard, so two simultaneous requests cannot both succeed.

### 6.3 `sp_GetConstituencyResults (@ElectionId INT, @ConstituencyId INT = NULL)`
Raises 50020 unless the election is `Closed`. Returns the `vw_ConstituencyResults` rows for the election, optionally for one constituency, ordered by constituency code then rank.

### 6.4 `sp_GetPartySeats (@ElectionId INT)`
Raises 50020 unless `Closed`. Returns `PartyId, PartyName, Seats`, where seats = number of constituencies where the party has a candidate with `IsWinner = 1`. Includes parties with 0 seats that fielded an Approved candidate, plus one `Independent` row. Ties give no seat (D9).

### 6.5 `sp_GetTurnout (@ElectionId INT, @GroupBy NVARCHAR(20) = 'Overall')`
Raises 50020 unless `Closed`. `@GroupBy` is `Overall`, `Province`, `City` or `Constituency`. Returns `GroupId, GroupName, EligibleVoters, VotesCast, TurnoutPercent` where `TurnoutPercent = VotesCast ÷ EligibleVoters × 100`. Eligible = rows in `VoterEligibility`; votes cast = rows in `VoterParticipation`. Grouping uses the voter's constituency of the type that matches the election (NA for National, PA for Provincial). Only counts are returned, never who voted.

---

## 7. Triggers

| Trigger | On | Fires | Behaviour |
|---|---|---|---|
| `trg_Elections_Audit` | Elections | AFTER INSERT, UPDATE, DELETE | One `AuditLogs` row per changed election: `Action`, `ChangedBy = SESSION_CONTEXT('UserId')`, `Details` = JSON of old and new values |
| `trg_Candidates_Audit` | Candidates | AFTER INSERT, UPDATE, DELETE | Same as above for candidates (scrutiny changes are logged here) |
| `trg_Ballots_RequireActiveElection` | Ballots | AFTER INSERT | If any inserted ballot belongs to an election whose Status is not `Active`: error 50010 and the insert is rolled back. This protects even if someone inserts directly and skips `sp_CastVote` |

---

## 8. Security

| Item | Design |
|---|---|
| Application login | SQL login and database user `digiballot_app`, created by `DigiBallot_AppLogin.sql`. The password is a SQLCMD variable, never stored in git |
| Table rights | `SELECT, INSERT, UPDATE, DELETE` on the master-data and identity tables. `EmailOtps`: no DELETE. `VoterParticipation`: **SELECT only**. `AuditLogs`: **SELECT only**. `Ballots`: **no rights at all** |
| Procedure rights | `EXECUTE` on the 4 procedures. They reach `Ballots`, the view and `AuditLogs` through ownership chaining |
| Effect | The app cannot read, change or delete a ballot, cannot forge a participation row, and cannot edit the audit log. Votes can only be written by `sp_CastVote` and counted by the result procedures |
| Secrets | Connection string, SMTP password, OTP HMAC key, first admin password: .NET user-secrets only |
| Passwords / OTP | Password: `PasswordHasher` (PBKDF2, random salt). OTP: `HMAC-SHA256(key, "<UserId>:<code>")`, hex string, constant-time compare |

Honest limit (also stated in the proposal): the split table design shows the basic secret-ballot idea. A person with full database access who can see row insert order could still try to correlate rows. That is why `VoterParticipation` has no timestamp and why the synthetic data inserts ballots in random order. This is not real-election security.

---

## 9. Data scripts

| Script | Content |
|---|---|
| `database/DigiBallot.sql` | Creates the database, all 14 tables, indexes, view, procedures, triggers, and the **sample data** below. Safe to run on an empty server |
| `database/DigiBallot_AppLogin.sql` | Creates the limited login and grants (SQLCMD variable for the password) |
| `database/DigiBallot_SyntheticData.sql` | About 50,000 synthetic voters and votes, for index and speed testing |
| `database/DigiBallot_Tests.sql` | The test cases in section 10 |

**Sample data (all fictional or illustrative):**
* 2 provinces (Punjab, Sindh), 4 cities (Lahore, Faisalabad, Karachi, Hyderabad)
* 12 constituencies: 4 NA (`NA-1` to `NA-4`) and 8 PA (`PA-1` to `PA-8`). Codes are numbered across both provinces so they stay unique
* 4 fictional parties with symbols (no real ECP parties)
* 3 elections: one `Closed` National election with votes (for the results demo), one `Active` Provincial election with Approved candidates (for the voting demo), one `Upcoming` National election (for the admin demo)
* about 40 sample voters (approved, email verified, **no usable password**, they exist for results only) with their NA and PA constituencies
* Real demo logins are created through the app: the admin from user-secrets, voters through registration

**Synthetic data:** about 50,000 voters spread over the 12 constituencies, with unique generated CNICs and an unusable password hash, plus eligibility and a turnout of roughly 60% in the closed election. The script briefly sets the closed election to `Active`, inserts, then closes it again, because the trigger on `Ballots` (correctly) refuses votes otherwise.

---

## 10. Normalisation (for the final report)

**Starting point (unnormalised):** one flat sheet `Votes(VoterName, Email, CNIC, City, Province, Constituency, ConstituencyType, Party, Symbol, CandidateName, ElectionTitle, ElectionStatus, VoteTime)`.

| Step | Problem | Fix |
|---|---|---|
| 1NF | A voter has two constituencies (NA and PA) in one row | One row per voter and type: `VoterConstituencies` |
| 2NF | With key (voter, election) the voter's name, CNIC and the election's title depend on only part of the key | Separate `Voters`, `Users`, `Elections`, `VoterEligibility` |
| 3NF | `City → Province`, `Constituency → City`, `Party → Symbol`, `Candidate → Party, Constituency` (non-key depends on non-key) | `Provinces`, `Cities`, `Constituencies`, `PoliticalParties`, `Candidates` |
| Privacy split | Voter and candidate in one row reveals the vote | Deliberately split into `VoterParticipation` and `Ballots` |

Two places where 3NF is a conscious choice, worth knowing for the viva:
* **`VoterConstituencies`**: `ConstituencyId → ConstituencyType` is a dependency on a non-key. It is allowed in 3NF because `ConstituencyType` is part of a candidate key (3NF holds, BCNF does not). The redundancy is intentional: it lets the composite foreign key force the type to match.
* **`Ballots.ElectionId`**: it is determined by `CandidateId`, which is a transitive dependency. The proposal keeps it for fast per-election counting and for the trigger. The composite foreign key `(ElectionId, CandidateId) → Candidates` makes inconsistency impossible, so the redundancy is controlled.

---

## 11. Test plan (script `DigiBallot_Tests.sql`)

Each test runs in a transaction that is rolled back, prints PASS or FAIL, and uses the sample data.

| ID | Test | Expected |
|---|---|---|
| T-01 | Valid vote in the Active election | succeeds, 1 participation row + 1 ballot |
| T-02 | Same voter votes again | error 50007, still 1 + 1 rows |
| T-03 | Direct second insert into `VoterParticipation` | unique-key violation |
| T-04 | Candidate of another constituency | 50006, nothing saved |
| T-05 | Candidate with `Pending` or `Rejected` scrutiny | 50005 |
| T-06 | Candidate of a different election | 50004 |
| T-07 | Election `Upcoming` | 50002 |
| T-08 | Election `Closed` | 50002 |
| T-09 | Voter not eligible for the election | 50003 |
| T-10 | Voter `Pending` or email not verified | 50001 |
| T-11 | Direct `INSERT INTO Ballots` for a non-Active election | 50010 |
| T-12 | Failed vote leaves no row in either table (rollback) | row counts unchanged |
| T-13 | `Ballots` has no column that references a voter | metadata check passes |
| T-14 | Update an election and a candidate | matching `AuditLogs` rows exist |
| T-15 | Results procedures on a non-Closed election | 50020 |
| T-16 | Results on the closed demo election | winners, margins, seats and turnout equal hand-calculated numbers |
| T-17 | `NA` slot pointing at a PA constituency | foreign-key error |
| T-18 | As `digiballot_app`: `SELECT` from `Ballots`, `DELETE` from `AuditLogs` | permission denied |
| T-19 | Speed on the 50,000-voter data: each procedure and the voter list | timings recorded (`SET STATISTICS TIME ON`) |

---

## 12. How you will set it up locally (preview)

1. Install SQL Server Express (or LocalDB) and SSMS.
2. Open `DigiBallot.sql` in SSMS and run it. The database `DigiBallot` is created with sample data.
3. Run `DigiBallot_AppLogin.sql` in SQLCMD mode and enter a password (skip with LocalDB and use Windows authentication).
4. Put the connection string in user-secrets (exact commands will be in the README).
5. Optionally run `DigiBallot_SyntheticData.sql`, then `DigiBallot_Tests.sql`.
