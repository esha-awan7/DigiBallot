# DigiBallot: Overview and Feature Checklist

Digital Election Management and Analytics Simulation for Pakistan.
UET Lahore, Department of Data Science. Section A, Spring 2026.
Courses: CSC-104L Database Systems Lab and CSC-103L Object Oriented Programming Lab (one shared project).

This is document 1 of 3.

| Document | Content |
|---|---|
| `01_Overview_and_Feature_Checklist.md` | Scope, decisions, architecture, **feature checklist** (this file) |
| `02_Database_Schema.md` | 14 tables, constraints, indexes, view, stored procedures, triggers, security, test data |
| `03_OOP_Design_and_Folder_Structure.md` | Classes, services, controllers, folder structure, build phases |

Source of truth: the two proposals (`DB Proposal` and `OOP Proposal`). Where they say the same thing, the checklist merges them and lists both sources.

---

## 1. What we are building (one paragraph)

A web application where a voter registers, verifies an email OTP, is approved by an admin, and then casts exactly one vote per election for an approved candidate of their own constituency (halqa). An admin manages provinces, cities, constituencies, parties, candidates, elections and voters. After an election is closed, the system shows constituency winners, party seats, turnout and other KPIs with Chart.js charts. The database prevents duplicate votes, keeps ballots free of voter identity, and logs changes to elections and candidates. All data is sample data. This is not for real elections.

## 2. Architecture and tech stack

| Layer | Choice (from proposal) |
|---|---|
| Language / runtime | C# on .NET 10 LTS |
| Web framework | ASP.NET Core MVC (Models, Views, Controllers, Services) |
| Data access | Entity Framework Core (SQL Server provider), **database-first** (the `.sql` script is the source of truth; no EF migrations) |
| Database | Microsoft SQL Server (Express or LocalDB), T-SQL stored procedures, triggers |
| Front end | Razor views, HTML, CSS (Bootstrap 5), JavaScript, Chart.js |
| Email | MailKit over SMTP (Gmail App Password) |
| Tools | SSMS, Visual Studio 2026 or VS Code, draw.io, Git + GitHub |

```mermaid
flowchart LR
    B[Browser<br/>Razor views + Chart.js] --> C[Controllers]
    C --> S[Services]
    S --> D[EF Core DbContext]
    D --> Q[(SQL Server<br/>tables, procs, triggers)]
    S --> M[MailKit SMTP]
```

### How "backend on GitHub, frontend and database local" is handled

ASP.NET Core MVC renders the Views on the server, so the "frontend" (Razor views, CSS, JS) lives inside the same web project as the controllers. It cannot be a separate app without changing the proposal's architecture. So:

* **GitHub:** the whole solution (C# code, Views, SQL scripts, docs) is pushed. Nothing secret is ever committed: connection string, SMTP password, HMAC key and admin password live in **.NET user-secrets**. `.gitignore` blocks `bin/`, `obj/`, `.vs/`, `*.user`, `secrets.json`, `appsettings.*.local.json`.
* **Local machine:** you run the site with `dotnet run` on `https://localhost`, and SQL Server runs locally. The database itself is never pushed, only the scripts that rebuild it.

## 3. Roles

| Role | Can do |
|---|---|
| **Admin** (seeded) | Everything under the Admin area: master-data CRUD, voter approval, candidate scrutiny, election control, eligibility, results, dashboard, audit logs |
| **Voter** | Register, verify OTP, log in, view own profile / constituency / voting status, see eligible active elections, vote once per election, view results of closed elections |
| **Anonymous** | Register, verify OTP, log in only |

## 4. Core rules (what the system guarantees)

1. One vote per voter per election. Enforced by a unique `(VoterId, ElectionId)` in `VoterParticipation`, plus `sp_CastVote` inside a transaction.
2. A vote is accepted only if: voter is email-verified and Approved; voter is eligible for the election; election is `Active`; candidate belongs to that election; candidate is `Approved`; candidate's constituency equals the voter's constituency for that election type (National uses the voter's NA constituency, Provincial uses the PA constituency); voter has not voted before.
3. `Ballots` has **no voter column**. Who voted (`VoterParticipation`) and what was voted (`Ballots`) are in separate tables.
4. A trigger on `Ballots` rejects any vote when the election is not `Active`.
5. Triggers on `Elections` and `Candidates` write every insert, update and delete to `AuditLogs`, including who did it.
6. Constituency winner = candidate with the most votes. A party's seats = constituencies it wins.
7. Results, turnout and winner KPIs are calculated only after the election is `Closed`.

---

## 5. Decisions I made where the proposals are silent

The proposals leave a few details open. I chose the simplest standard answer for each. **Please confirm or change these before I write code.**

| # | Topic | Decision |
|---|---|---|
| D1 | Voter chooses constituency | At registration the voter selects their NA and PA constituency from dropdowns (province, then city, then constituency). Admin reviews them (and may edit) before approving. The NA and PA constituency must be in the same province. |
| D2 | Voter approval values | `ApprovalStatus` = `Pending` (default), `Approved`, `Rejected`. An unverified or non-Approved voter can log in and see their status but cannot vote. |
| D3 | Eligibility assignment | When an election is created, all currently Approved voters are added to `VoterEligibility`. When a voter is approved later, they are added to every non-Closed election. Admin can also add or remove one voter for one election. |
| D4 | Election status changes | Manual only, one direction: `Upcoming` to `Active` to `Closed`. Start and end dates are the schedule shown to users, they do not change status automatically. |
| D5 | Editing locked after opening | Candidate create / edit / delete / scrutiny and election edit are allowed only while the election is `Upcoming`. |
| D6 | Candidate type match | National election: only NA constituencies. Provincial election: only PA constituencies. Checked in the service layer and again by `sp_CastVote`. |
| D7 | Delete behaviour | There is no `IsActive` column in the proposed tables, so "delete (or deactivate)" is a hard delete. Foreign keys block deleting anything that is still used (for example a constituency with voters, or a voter who has voted). The admin sees a clear message. |
| D8 | OTP rules | 6 digits from a cryptographic RNG, 5-minute expiry, single use, **maximum 5 wrong attempts**. A new OTP cancels the old one by setting the old `ExpiresAt` to now (so `IsUsed = 1` always means "successfully used", which keeps the OTP success rate correct). OTP is used for email verification at registration (and resend). |
| D9 | Ties | If two or more candidates tie for first place, the constituency is shown as a **Tie**, no winner and no party seat is awarded. A constituency with zero votes also has no winner. |
| D10 | Independents | Independent winners are counted as one row "Independent" in party seats. |
| D11 | Who can see results | Admin and Voter can both see results, but only for `Closed` elections. A voter sees only whether they voted, never whom they voted for (it is not stored). |
| D12 | Audit "who" | The app sets `SESSION_CONTEXT('UserId')` on every database connection, and the audit triggers read it for `ChangedBy`. Changes made directly in SSMS get `ChangedBy = NULL`. |
| D13 | Dev email | If SMTP is not configured (Development only), OTP emails are written to the console instead, so you can demo without Gmail. Production-style mode always uses SMTP. |
| D14 | Paging | Voter and audit lists are paged (50,000 synthetic voters must not be loaded at once). |
| D15 | Extra DB objects | Beyond the 14 tables I add: 1 view (`vw_ConstituencyResults`, so winner logic is written once), composite foreign keys that make type and election mismatches impossible, and a few unique indexes. The table count stays 14. See `02_Database_Schema.md`. |
| D16 | Passwords | ASP.NET Core `PasswordHasher<T>` (PBKDF2 with a random salt inside the hash). No custom crypto. |
| D17 | SQL Server edition | The limited-permission SQL login (NFR) needs SQL authentication. **SQL Server Express** supports it. LocalDB is awkward for SQL logins, so with LocalDB the app would use Windows authentication instead. Tell me which one you have. |

---

## 6. FEATURE CHECKLIST

Legend for **Source**: `DB` = Database proposal, `OOP` = OOP proposal. `O` = Objective, `FR` = Functional Requirement, `NFR` = Non-Functional Requirement, `S` = In-scope table row, `EO` = Expected Outcome, `M` = Module.
Legend for **Where**: `SQL` = database script, `Dom` = Domain/Entities, `Svc` = Service, `Ctl` = Controller, `View` = Razor view, `Cfg` = configuration.
**Phase** numbers refer to the build plan in document 3. The last column is for you to tick after each phase.

### A. Database design and integrity

| ID | Requirement | Source | Where | Phase | Done |
|---|---|---|---|---|---|
| F-01 | 14 normalised tables (up to 3NF) with primary keys, foreign keys, unique, not-null and check constraints | DB O1, DB FR-01, DB NFR-01, OOP NFR-02, DB S1, S2 | SQL | 1 | ☐ |
| F-02 | Province → City → Constituency hierarchy (province has many cities, city has many constituencies) | DB O1, DB S1 | SQL | 1 | ☐ |
| F-03 | Constituency types NA, PA (and Local, supported by design only) | DB Table 3 | SQL | 1 | ☐ |
| F-04 | Voter has one NA and one PA constituency (`VoterConstituencies`, unique per voter and type) | DB §6.1, OOP FR-01 | SQL, Dom | 1, 2 | ☐ |
| F-05 | Voter stores sample CNIC (unique), Union Council, polling station number | DB FR-04, OOP FR-01 | SQL, Dom | 1, 2 | ☐ |
| F-06 | Candidate belongs to one election and one constituency; party optional (independent) | DB Table 3 | SQL, Dom | 1, 2 | ☐ |
| F-07 | Candidate scrutiny status Pending / Approved / Rejected | DB FR-10, OOP FR-12 | SQL, Dom | 1, 2 | ☐ |
| F-08 | Election has type (National / Provincial), dates, status (Upcoming / Active / Closed) | DB Table 3, OOP FR-06 | SQL, Dom | 1, 2 | ☐ |
| F-09 | `VoterEligibility` records which voter may vote in which election | DB FR-04, OOP FR-07 | SQL | 1 | ☐ |
| F-10 | Indexes on foreign keys | DB NFR-04 | SQL | 1 | ☐ |
| F-11 | One `.sql` script creates the whole database; clear naming rules and comments | DB NFR-05, DB S, OOP NFR-05 (recreate on another machine) | SQL | 1 | ☐ |
| F-12 | ERD matching the implemented schema, relational schema and normalisation steps | DB O1, DB EO | docs | 1, 10 | ☐ |

### B. Voting integrity and ballot privacy

| ID | Requirement | Source | Where | Phase | Done |
|---|---|---|---|---|---|
| F-13 | Database rejects a second participation for the same voter and election (unique constraint) | DB O2, DB FR-06, OOP O2 | SQL | 1 | ☐ |
| F-14 | `sp_CastVote` runs in one transaction and checks: voter approved and verified, eligibility, election Active, candidate in election, candidate Approved, voter's own constituency, no earlier participation. Any failed check rolls back everything | DB O2, DB FR-05, OOP FR-08, DB NFR-02, OOP NFR-02 | SQL | 1 | ☐ |
| F-15 | Votes after the election closes are rejected | DB FR-05, OOP FR-08 | SQL | 1 | ☐ |
| F-16 | `Ballots` has no voter identifier; participation and ballots are separate tables | DB O3, DB FR-07, OOP O3, OOP NFR-01 | SQL | 1 | ☐ |
| F-17 | Trigger on `Ballots` rejects votes when election is not Active | DB O4, DB FR-08, OOP FR-11 | SQL | 1 | ☐ |
| F-18 | No duplicate vote accepted in testing (documented test run) | DB O2, OOP O2 | SQL tests | 1, 10 | ☐ |
| F-19 | Votes for candidates outside the voter's constituency, not Approved, or in non-Active elections are rejected (documented test run) | DB EO, OOP EO | SQL tests | 1, 10 | ☐ |

### C. Audit

| ID | Requirement | Source | Where | Phase | Done |
|---|---|---|---|---|---|
| F-20 | Triggers on `Elections` and `Candidates` write insert / update / delete to `AuditLogs` (table, action, changed-by, time, details) | DB O4, DB FR-08, OOP FR-11, OOP M8 | SQL | 1 | ☐ |
| F-21 | `ChangedBy` is the real logged-in user (session context set by the app) | DB §2 problem statement ("who changed") | Svc, Cfg | 2 | ☐ |
| F-22 | Admin page to view audit logs | OOP M8 | Ctl, View | 9 | ☐ |

### D. Authentication, users, OTP, security

| ID | Requirement | Source | Where | Phase | Done |
|---|---|---|---|---|---|
| F-23 | Voter registration with name, email, password, sample CNIC | OOP O1, OOP FR-01, OOP M1 | Svc, Ctl, View | 3 | ☐ |
| F-24 | Registration records NA and PA constituency, UC, polling station number | OOP FR-01 | Svc, View | 3 | ☐ |
| F-25 | Login and logout with role-based access (Admin, Voter) | OOP O1, OOP FR-04, OOP M1 | Ctl, Cfg | 3 | ☐ |
| F-26 | Role-based menus and separate Admin / Voter pages | OOP FR-04, OOP S2 | View | 3 | ☐ |
| F-27 | Passwords stored as salted hashes | DB NFR-03, OOP NFR-01 | Svc | 3 | ☐ |
| F-28 | Random 6-digit OTP, emailed (SMTP via MailKit) | OOP O1, OOP FR-02, DB tools | Svc | 3 | ☐ |
| F-29 | OTP stored only as keyed HMAC hash, with expiry, used flag, attempt count | DB FR-03, DB NFR-03, OOP FR-02 | SQL, Svc | 1, 3 | ☐ |
| F-30 | OTP accepted only if correct, unused, within 5 minutes, within limited attempts | OOP O1, OOP FR-02 | Svc | 3 | ☐ |
| F-31 | A new OTP cancels the old one (resend) | OOP FR-02 | Svc | 3 | ☐ |
| F-32 | Unverified or unapproved voters cannot vote | OOP FR-03 | SQL, Svc | 1, 5 | ☐ |
| F-33 | Connection string, SMTP credentials, HMAC key kept out of source code (user-secrets) | DB §6.3, DB NFR-03, OOP NFR-01 | Cfg | 0 | ☐ |
| F-34 | Application uses a database login with limited permissions | DB NFR-03 | SQL | 1 | ☐ |
| F-35 | Voters cannot see other people's data | OOP NFR-01 | Ctl, Svc | 7 | ☐ |

### E. Admin CRUD and management modules

| ID | Requirement | Source | Where | Phase | Done |
|---|---|---|---|---|---|
| F-36 | CRUD: provinces | DB FR-02, OOP FR-05, OOP M2 | Svc, Ctl, View | 4 | ☐ |
| F-37 | CRUD: cities | same | same | 4 | ☐ |
| F-38 | CRUD: constituencies (NA and PA) | same | same | 4 | ☐ |
| F-39 | CRUD: political parties | DB FR-02, OOP FR-05, OOP M4 | same | 4 | ☐ |
| F-40 | CRUD: elections; schedule, open, close National and Provincial elections | DB FR-02, OOP FR-05, FR-06, OOP M5 | same | 6 | ☐ |
| F-41 | CRUD: candidates linked to election and constituency | DB FR-02, OOP FR-05, OOP M4 | same | 5 | ☐ |
| F-42 | Admin approves or rejects candidates (scrutiny); only Approved appear on ballot and are accepted by `sp_CastVote` | DB FR-10, OOP FR-12, OOP S4 | Svc, Ctl, View, SQL | 5, 7 | ☐ |
| F-43 | CRUD: voters (view, edit constituency / UC / polling station, delete) | DB FR-02, OOP FR-05, OOP M3 | same | 5 | ☐ |
| F-44 | Admin approves or rejects voter eligibility (voter review) | OOP FR-03, OOP S4, OOP M3 | same | 5 | ☐ |
| F-45 | System assigns voter eligibility per election | OOP FR-07, DB FR-04 | Svc, SQL | 6 | ☐ |
| F-46 | Input validation and understandable error messages on all forms | OOP NFR-03 | Models, View | all | ☐ |

### F. Voter experience

| ID | Requirement | Source | Where | Phase | Done |
|---|---|---|---|---|---|
| F-47 | Voter sees only active elections they are eligible for | DB FR-04, OOP FR-07 | Svc, View | 7 | ☐ |
| F-48 | Voter sees only the Approved candidates of their own constituency | DB FR-04, OOP FR-07 | Svc, View | 7 | ☐ |
| F-49 | Voter picks one candidate, confirms, vote is saved via `sp_CastVote` | DB §6.3, OOP §6 | Svc, Ctl, View | 7 | ☐ |
| F-50 | Voter can view own profile, constituency and voting status | DB §6.3 (CRUD), OOP FR-07 | Ctl, View | 7 | ☐ |
| F-51 | Friendly message for every rejection reason (already voted, wrong constituency, closed, etc.) | OOP NFR-03 | Svc | 7 | ☐ |

### G. Results, KPIs, dashboard

| ID | Requirement | Source | Where | Phase | Done |
|---|---|---|---|---|---|
| F-52 | `sp_GetConstituencyResults`: votes, % per candidate, constituency winner, winning margin | DB FR-09, DB §6.3, OOP FR-09 | SQL, Svc | 1, 8 | ☐ |
| F-53 | `sp_GetPartySeats`: seats per party (constituencies won) | DB FR-09, OOP FR-09 | SQL, Svc | 1, 8 | ☐ |
| F-54 | `sp_GetTurnout`: turnout % (votes cast ÷ eligible × 100), overall and by constituency / city / province | DB FR-09, DB §6.3 | SQL, Svc | 1, 8 | ☐ |
| F-55 | Results calculated after election closes | OOP O4, OOP FR-09 | SQL, Svc | 1, 8 | ☐ |
| F-56 | KPI: total votes, votes and % per candidate | DB §6.3 | Svc | 8, 9 | ☐ |
| F-57 | KPI: approved vs registered voters | DB §6.3 | Svc | 9 | ☐ |
| F-58 | KPI: OTP success rate | DB §6.3 | Svc | 9 | ☐ |
| F-59 | Chart.js charts: candidate votes, party seats, turnout | DB O5, OOP O4, OOP FR-10, OOP M8 | View, JS | 8, 9 | ☐ |
| F-60 | Province-wise comparison chart | OOP O4, OOP FR-10 | View, JS | 9 | ☐ |
| F-61 | Results and dashboard pages load within about 3 seconds for up to 1,000 votes | DB NFR-04, OOP NFR-04 | SQL, Svc | 8, 9 | ☐ |

### H. Data, performance, documentation, delivery

| ID | Requirement | Source | Where | Phase | Done |
|---|---|---|---|---|---|
| F-62 | Sample data: two provinces with NA and PA constituencies, parties, candidates, elections (all fictional) | DB EO, DB S | SQL | 1 | ☐ |
| F-63 | Synthetic data: about 50,000 voters (and votes) to test index and query speed | DB NFR-04, DB EO | SQL | 1 | ☐ |
| F-64 | Code organised in layers: Models, Views, Controllers, Services | OOP NFR-05 | all | all | ☐ |
| F-65 | OOP design (classes, interfaces, encapsulation, polymorphism) documented | OOP project goal | docs | 10 | ☐ |
| F-66 | Git repository ready (`.gitignore`, README, no secrets) | DB tools, OOP tools | Cfg | 0 | ☐ |
| F-67 | Final report material: ERD, relational schema, normalisation, test results, demo steps | DB EO, OOP EO | docs | 10 | ☐ |

### I. Explicitly OUT of scope (will not be built)

Blockchain voting · facial recognition or fingerprint · AI voter verification · NADRA / real CNIC databases · real ECP constituency, polling station, candidate or party lists · legal-compliance claims · local-government elections (the `Local` constituency type exists in the design only) · mobile app · SMS OTP · public deployment · NoSQL or cloud databases · data warehouse / big data · replication, clustering, failover.

### J. Counts, so you can verify nothing is missing

| Item | Count | Covered by |
|---|---|---|
| DB functional requirements (FR-01 to FR-10) | 10 | F-01, F-04, F-05, F-09, F-13 to F-17, F-20, F-29, F-36 to F-44, F-47, F-48, F-52 to F-54 |
| OOP functional requirements (FR-01 to FR-12) | 12 | F-23 to F-31, F-40, F-42, F-44, F-45, F-47 to F-49, F-52 to F-55, F-59, F-60 |
| DB non-functional requirements (NFR-01 to NFR-05) | 5 | F-01, F-14, F-27, F-29, F-33, F-34, F-10, F-61, F-63, F-11 |
| OOP non-functional requirements (NFR-01 to NFR-05) | 5 | F-16, F-27, F-35, F-14, F-46, F-61, F-64, F-11 |
| DB objectives | 5 | F-01, F-13, F-14, F-16, F-17, F-20, F-59 |
| OOP objectives | 5 | F-23 to F-31, F-13, F-16, F-52 to F-60, F-36 to F-43 |
| OOP modules (M1 to M8) | 8 | M1 F-23 to F-27; M2 F-36 to F-38; M3 F-43, F-44; M4 F-39, F-41, F-42; M5 F-40, F-45; M6 F-49; M7 F-52 to F-55; M8 F-56 to F-60, F-20 to F-22 |
| Tables | 14 | `02_Database_Schema.md` §2 |
| Stored procedures named in proposal | 4 | `sp_CastVote`, `sp_GetConstituencyResults`, `sp_GetPartySeats`, `sp_GetTurnout` |
| Triggers named in proposal | 3 behaviours | audit on Elections, audit on Candidates, block Ballots when not Active |

After every build phase I will re-open this table and tick the rows that phase delivered.
