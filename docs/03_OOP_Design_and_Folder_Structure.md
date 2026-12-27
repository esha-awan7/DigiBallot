# DigiBallot: OOP Design, Folder Structure and Build Plan

Document 3 of 3. Application: ASP.NET Core MVC on .NET 10 LTS, one web project, layers `Domain`, `Data`, `Services`, `Controllers`, `Views`.

---

## 1. Layers and dependency rule

```mermaid
flowchart TD
    V[Views and wwwroot<br/>Razor, CSS, JS, Chart.js] --> C[Controllers<br/>thin: validate, call service, return view]
    C --> VM[ViewModels]
    C --> S[Services<br/>business rules, one interface per module]
    S --> D[Data<br/>DbContext, mappings, interceptor]
    S --> I[Infrastructure services<br/>email, OTP, current user]
    D --> E[Domain<br/>entities, enums, state rules]
    D --> DB[(SQL Server)]
```

Rules that keep the code easy to follow:
* A controller never touches the `DbContext`. It calls a service interface.
* Business rules (who may do what, state changes) live in the **domain entities** and **services**, not in views or controllers.
* Entities do not know about EF Core, HTTP or email.
* Everything is injected through constructors (dependency injection). No static state, no service locator.

## 2. OOP concepts used (and where)

| Concept | Where it is used |
|---|---|
| **Encapsulation** | State fields use `private set` and change only through methods: `Election.Open()`, `Election.Close()`, `Candidate.Approve()`, `Voter.Reject()`, `EmailOtp.MarkUsed()`. Illegal moves throw (for example closing an election that is `Upcoming`) |
| **Abstraction** | Every module is a service interface (`IElectionService`, `IOtpService`, ...). Controllers depend on the interface only |
| **Polymorphism** | `IEmailSender` has two implementations, `SmtpEmailSender` (MailKit) and `ConsoleEmailSender` (development). The one used is chosen by configuration |
| **Inheritance** | `AdminControllerBase` and `VoterControllerBase` carry the `[Area]` and `[Authorize(Roles=...)]` rules once; all area controllers inherit them |
| **Composition and DI** | Services are built from smaller services and registered in `Program.cs` |
| **Single responsibility** | One service per module; OTP, email, password and audit stay separate |

---

## 3. Domain layer

### 3.1 Enums (`Domain/Enums`)

| Enum | Values | Stored as |
|---|---|---|
| `UserRole` | Admin, Voter | `Users.Role` |
| `ConstituencyType` | NA, PA, Local | `Constituencies.ConstituencyType`, `VoterConstituencies.ConstituencyType` |
| `ElectionType` | National, Provincial | `Elections.ElectionType` |
| `ElectionStatus` | Upcoming, Active, Closed | `Elections.Status` |
| `ReviewStatus` | Pending, Approved, Rejected | `Voters.ApprovalStatus` and `Candidates.ScrutinyStatus` (one enum, same three values) |
| `AuditAction` | Insert, Update, Delete | `AuditLogs.Action` |

EF Core converts each enum to its name (string), which is exactly what the SQL `CHECK` constraints allow.

### 3.2 Entities (`Domain/Entities`), one class per table

```mermaid
classDiagram
    class Province { +int ProvinceId +string ProvinceName +string ProvinceCode }
    class City { +int CityId +int ProvinceId +string CityName }
    class Constituency { +int ConstituencyId +int CityId +string Code +ConstituencyType Type }
    class User { +int UserId +string FullName +string Email +string PasswordHash +UserRole Role +bool IsEmailVerified +DateTime CreatedAt +MarkEmailVerified() }
    class Voter { +int VoterId +int UserId +string SampleCnic +string UnionCouncil +string PollingStationNo +ReviewStatus ApprovalStatus +Approve() +Reject() +bool IsApproved }
    class VoterConstituency { +int VoterId +ConstituencyType Type +int ConstituencyId }
    class PoliticalParty { +int PartyId +string PartyName +string Symbol }
    class Election { +int ElectionId +string Title +ElectionType Type +DateTime StartDate +DateTime EndDate +ElectionStatus Status +Open() +Close() +bool IsEditable +ConstituencyType RequiredConstituencyType }
    class Candidate { +int CandidateId +int ElectionId +int ConstituencyId +int? PartyId +string FullName +ReviewStatus ScrutinyStatus +Approve() +Reject() }
    class VoterEligibility { +int VoterId +int ElectionId }
    class VoterParticipation { +int ParticipationId +int VoterId +int ElectionId }
    class Ballot { +int BallotId +int ElectionId +int CandidateId +DateTime CastAt }
    class EmailOtp { +int OtpId +int UserId +string OtpHash +DateTime ExpiresAt +bool IsUsed +int AttemptCount +IsExpired(now) +Cancel(now) +RegisterAttempt() +MarkUsed() }
    class AuditLog { +int LogId +string TableName +AuditAction Action +int? ChangedBy +DateTime ChangedAt +string Details }
    Province "1" --> "*" City
    City "1" --> "*" Constituency
    User "1" --> "0..1" Voter
    User "1" --> "*" EmailOtp
    Voter "1" --> "*" VoterConstituency
    Constituency "1" --> "*" VoterConstituency
    Constituency "1" --> "*" Candidate
    Election "1" --> "*" Candidate
    PoliticalParty "0..1" --> "*" Candidate
    Voter "1" --> "*" VoterEligibility
    Election "1" --> "*" VoterEligibility
    Voter "1" --> "*" VoterParticipation
    Election "1" --> "*" Ballot
    Candidate "1" --> "*" Ballot
```

Notes:
* `Ballot` has **no** reference to `Voter`. The C# model follows the database privacy rule.
* `Constituency.Type` maps to the column `ConstituencyType`; `Election.Type` maps to `ElectionType`.
* Properties that change by rule have `private set` (`Status`, `ApprovalStatus`, `ScrutinyStatus`, `IsEmailVerified`, `IsUsed`, `AttemptCount`, `ExpiresAt`). EF Core can still fill them.
* Rules in methods:
  * `Election.Open()`: only from `Upcoming`. `Election.Close()`: only from `Active`.
  * `Election.RequiredConstituencyType`: `NA` for National, `PA` for Provincial.
  * `EmailOtp.Cancel(now)`: sets `ExpiresAt = now`. `IsExpired(now)`: `now >= ExpiresAt`.

### 3.3 Result types read from stored procedures (`Models/Results`)
Plain classes (not tables): `ConstituencyResultRow`, `PartySeatRow`, `TurnoutRow`. Their property names equal the procedure column names. They are read with `Database.SqlQuery<T>`.

---

## 4. Data layer (`Data/`)

| Class | Responsibility |
|---|---|
| `DigiBallotDbContext` | 14 `DbSet`s; applies the mapping classes below |
| `Configurations/*Configuration` | One `IEntityTypeConfiguration<T>` per entity: table name, keys, composite keys, string lengths, enum conversion, relationships and delete behaviour exactly as in `02_Database_Schema.md`. `Ballot` and `VoterParticipation` have no navigation to `Voter` / `Ballot` |
| `SessionContextInterceptor` | A `DbConnectionInterceptor`. When a connection opens it runs `sp_set_session_context 'UserId', <current user id>` so the audit triggers know who made the change (decision D12) |

No repository layer. The `DbContext` already is a unit of work and repository, and an extra layer would only add code.

---

## 5. Services

Each service is an interface plus one implementation, registered as scoped. Methods return either data or an `OperationResult` (succeeded flag and a message) for expected failures such as "email already used". Exceptions are for real bugs.

| Module | Interface | Main methods |
|---|---|---|
| Infrastructure | `ICurrentUser` | `UserId`, `VoterId`, `Role`, `IsAuthenticated` (read from the cookie claims) |
| Infrastructure | `IEmailSender` | `SendAsync(to, subject, body)`. Implementations: `SmtpEmailSender`, `ConsoleEmailSender` |
| Infrastructure | `IOtpService` | `IssueAsync(user)` (cancel old, create new, email it), `VerifyAsync(userId, code)` |
| M1 Users | `IAccountService` | `RegisterVoterAsync`, `LoginAsync`, `ResendOtpAsync`, `GetPrincipal(...)` |
| M2 Geography | `ILocationService` | CRUD for provinces, cities, constituencies; dropdown lists |
| M3 Voters | `IVoterService` | paged search, details, edit, `Approve`, `Reject`, delete; own profile for the voter |
| M4 Parties and candidates | `IPartyService`, `ICandidateService` | party CRUD; candidate CRUD, `Approve`, `Reject` (only while the election is Upcoming) |
| M5 Elections | `IElectionService` | CRUD, `Open`, `Close`, assign / add / remove eligibility |
| M6 Voting | `IVotingService` | `GetMyElections`, `GetBallot`, `CastVoteAsync` (calls `sp_CastVote`, maps error 50001 to 50007 to messages) |
| M7 Results | `IResultsService` | `GetConstituencyResults`, `GetPartySeats`, `GetTurnout` (call the procedures) |
| M8 Analytics | `IDashboardService`, `IAuditLogService` | KPIs and chart data; paged audit log |

Key flows:

**Register and verify (F-23 to F-31)**
```mermaid
sequenceDiagram
    participant U as Visitor
    participant A as AccountController
    participant S as AccountService
    participant O as OtpService
    participant M as IEmailSender
    U->>A: POST Register (name, email, password, CNIC, UC, polling no, NA, PA)
    A->>S: RegisterVoterAsync
    S->>S: validate (unique email and CNIC, NA/PA same province)
    S->>S: save User, Voter (Pending), 2 VoterConstituencies, hashed password
    S->>O: IssueAsync(user)
    O->>O: cancel old OTP, make 6 digits, store HMAC hash, +5 min
    O->>M: email the code
    A-->>U: redirect to VerifyOtp
    U->>A: POST VerifyOtp (code)
    A->>O: VerifyAsync
    O-->>A: ok, or wrong / expired / too many attempts
    O->>S: user.MarkEmailVerified()
```

**Cast a vote (F-47 to F-51)**
```mermaid
sequenceDiagram
    participant U as Voter
    participant C as VotingController
    participant S as VotingService
    participant P as sp_CastVote
    U->>C: GET Ballot(electionId)
    C->>S: GetBallot (own constituency, Approved candidates only)
    U->>C: GET Confirm(candidateId), then POST Cast
    C->>S: CastVoteAsync(voterId from login, electionId, candidateId)
    S->>P: EXEC sp_CastVote
    P-->>S: success, or error 5000x
    S-->>C: OperationResult with a friendly message
    C-->>U: redirect with success or error message
```
The voter id comes from the login cookie, never from the form, so one voter cannot vote for another.

**Audit "who changed" (F-21)**: controller changes an election, EF opens a connection, `SessionContextInterceptor` sets `UserId`, `trg_Elections_Audit` writes the row with that id.

---

## 6. Controllers and routes

| Area | Controller | Actions | Access |
|---|---|---|---|
| none | `HomeController` | Index (landing, redirects by role), Error | public |
| none | `AccountController` | Register, VerifyOtp, ResendOtp, Login, Logout, AccessDenied | public (Logout: signed in) |
| none | `ResultsController` | Index (pick a Closed election), Constituency, PartySeats, Turnout, plus JSON endpoints for charts | Admin and Voter |
| Admin | `DashboardController` | Index, JSON chart endpoints | Admin |
| Admin | `ProvincesController`, `CitiesController`, `ConstituenciesController`, `PartiesController` | Index, Create, Edit, Delete | Admin |
| Admin | `ElectionsController` | Index, Details, Create, Edit, Delete, Open, Close, Eligibility, AddEligibility, RemoveEligibility | Admin |
| Admin | `CandidatesController` | Index (filter by election), Create, Edit, Delete, Approve, Reject | Admin |
| Admin | `VotersController` | Index (paged, search, status filter), Details, Edit, Approve, Reject, Delete | Admin |
| Admin | `AuditLogsController` | Index (paged, filter by table and action) | Admin |
| Voter | `ProfileController` | Index (my profile, constituencies, approval status, voting status) | Voter |
| Voter | `VotingController` | Index (my active eligible elections), Ballot, Confirm, Cast | Voter |

Cross-cutting: cookie authentication, role authorisation, global `AutoValidateAntiforgeryToken` (CSRF), server-side validation with DataAnnotations plus client-side validation, `TempData` for success and error messages, a global error page.

---

## 7. ViewModels (`Models/`)

One small class per form or page, with validation attributes and friendly messages. Grouped:

* **Account:** `RegisterViewModel` (name, email, password, confirm password, CNIC pattern, UC, polling no, NA constituency, PA constituency), `LoginViewModel`, `VerifyOtpViewModel` (six digits only)
* **Geography:** `ProvinceFormViewModel`, `CityFormViewModel`, `ConstituencyFormViewModel`
* **People and parties:** `VoterEditViewModel`, `VoterListItem`, `PartyFormViewModel`, `CandidateFormViewModel`
* **Elections:** `ElectionFormViewModel`, `EligibilityViewModel`
* **Voting:** `MyElectionItem`, `BallotViewModel`, `ConfirmVoteViewModel`
* **Analytics:** `DashboardViewModel`, `KpiCard`, `ChartData`
* **Shared:** `PagedList<T>` (page, size, total, items), `OperationResult`

---

## 8. Configuration and secrets

`appsettings.json` (committed, contains **no** secrets, only empty placeholders and non-secret options):

| Key | Example | Secret? |
|---|---|---|
| `ConnectionStrings:DigiBallot` | empty | yes, user-secrets |
| `Smtp:Host`, `Smtp:Port`, `Smtp:FromAddress` | smtp.gmail.com, 587 | no |
| `Smtp:Username`, `Smtp:Password` | Gmail address, App Password | yes |
| `Otp:HmacKey` | 32+ random characters | yes |
| `Otp:ExpiryMinutes`, `Otp:MaxAttempts`, `Otp:Length` | 5, 5, 6 | no |
| `Seed:AdminEmail`, `Seed:AdminPassword`, `Seed:AdminName` | first admin | yes |

Set with, for example: `dotnet user-secrets set "Otp:HmacKey" "<random>"`. The README will list every command. On first start `AdminSeeder` creates the admin from these values if no admin exists. If `Smtp:Host` is empty in Development, `ConsoleEmailSender` prints the OTP to the console (decision D13).

Packages (only two NuGet packages beyond the framework): `Microsoft.EntityFrameworkCore.SqlServer`, `MailKit`. Password hashing uses `PasswordHasher<T>` which is already part of ASP.NET Core. Bootstrap 5 and Chart.js are static files in `wwwroot/lib`.

---

## 9. Folder structure

```
DigiBallot/                                  <- Git repository root (GitHub: OOP-DS-A-DigiBallot / DB-DS-A-DigiBallot)
├── .gitignore                               bin/ obj/ .vs/ *.user secrets, local settings
├── README.md                                what it is, setup, secrets, run, demo accounts
├── DigiBallot.sln
├── docs/
│   ├── 01_Overview_and_Feature_Checklist.md
│   ├── 02_Database_Schema.md
│   └── 03_OOP_Design_and_Folder_Structure.md
├── database/
│   ├── DigiBallot.sql                       schema, view, procedures, triggers, sample data
│   ├── DigiBallot_AppLogin.sql              limited login and permissions
│   ├── DigiBallot_SyntheticData.sql         50,000 voters for speed tests
│   └── DigiBallot_Tests.sql                 test cases T-01 to T-19
└── src/
    └── DigiBallot.Web/
        ├── DigiBallot.Web.csproj
        ├── Program.cs                       DI registration, auth, middleware, seeder
        ├── appsettings.json                 placeholders only
        ├── Domain/
        │   ├── Enums/                       UserRole, ConstituencyType, ElectionType, ElectionStatus, ReviewStatus, AuditAction
        │   └── Entities/                    14 entity classes
        ├── Data/
        │   ├── DigiBallotDbContext.cs
        │   ├── SessionContextInterceptor.cs
        │   ├── AdminSeeder.cs
        │   └── Configurations/              14 mapping classes
        ├── Services/
        │   ├── Abstractions/                interfaces
        │   ├── Infrastructure/              CurrentUser, SmtpEmailSender, ConsoleEmailSender, OtpService, options classes
        │   └── (module services)            AccountService, LocationService, VoterService, PartyService, CandidateService, ElectionService, VotingService, ResultsService, DashboardService, AuditLogService
        ├── Models/
        │   ├── (ViewModels per section 7)
        │   ├── Results/                     ConstituencyResultRow, PartySeatRow, TurnoutRow
        │   └── Common/                      PagedList, OperationResult
        ├── Controllers/                     Home, Account, Results
        ├── Areas/
        │   ├── Admin/
        │   │   ├── Controllers/             AdminControllerBase + 9 controllers
        │   │   └── Views/                   one folder per controller
        │   └── Voter/
        │       ├── Controllers/             VoterControllerBase + Profile, Voting
        │       └── Views/
        ├── Views/
        │   ├── Shared/                      _Layout (role-based menu), _ValidationScripts, _Pager, _Alerts, Error
        │   ├── Account/                     Register, VerifyOtp, Login, AccessDenied
        │   ├── Home/
        │   └── Results/
        └── wwwroot/
            ├── css/site.css
            ├── js/                          charts.js (Chart.js helpers), register.js (dependent dropdowns)
            └── lib/                         bootstrap, jquery-validation, chart.js
```

Backend and GitHub: everything above is committed. Not committed: `bin`, `obj`, `.vs`, user-secrets (they live outside the repo in your Windows profile), and the database files.

---

## 10. Build plan (phases, file by file)

I will send **one phase per message** (large phases are split into parts so nothing gets cut off). After each phase I tick the checklist rows in document 1 and wait for your "next".

| Phase | Content | Files (approx.) | Checklist rows |
|---|---|---|---|
| 0 | Repo and project scaffold: `.gitignore`, `README.md`, `.sln`, `.csproj`, `Program.cs` skeleton, `appsettings.json`, secrets commands | 6 | F-33, F-66 |
| 1 | Database scripts, in parts: schema and indexes; view and procedures; triggers; sample data; app login; synthetic data; tests | 4 `.sql` files | F-01 to F-20, F-29, F-34, F-62, F-63 |
| 2 | Domain and Data: 6 enums, 14 entities, 14 mappings, `DbContext`, interceptor, `ICurrentUser` | about 40 | F-04 to F-08, F-21 |
| 3 | Users module: options, email senders, OTP service, account service, admin seeder, `AccountController`, layout, account views, home | about 20 | F-23 to F-31, F-25, F-26, F-27 |
| 4 | Geography and parties: location service, party service, 4 controllers and views, paging helper | about 25 | F-36 to F-39 |
| 5 | Voters and candidates: services, controllers, views, approve / reject | about 20 | F-32, F-41 to F-44 |
| 6 | Elections: service, controller, views, open / close, eligibility | about 12 | F-40, F-45 |
| 7 | Voter area: voting service, profile and voting controllers, views | about 10 | F-35, F-47 to F-51 |
| 8 | Results: results service, controller, views, Chart.js script | about 10 | F-52 to F-55, F-59 |
| 9 | Dashboard and audit: services, controllers, views, province-wise chart | about 10 | F-22, F-56 to F-60 |
| 10 | Final: test run notes, ERD regeneration guide, normalisation text, demo script, full review against the checklist | docs | F-12, F-18, F-19, F-61, F-65, F-67 |

### How I will keep the code correct

1. Every file is written complete (no "..." or "rest is the same").
2. After writing each phase I re-read every line for: unused code, naming, null handling, security (CSRF, authorisation, SQL injection through parameters only), and that it matches the schema document.
3. **Important limit:** this working environment has no .NET SDK and no SQL Server, so I **cannot compile or run** the code here. I will review it carefully by hand, but you should run `dotnet build` (and run the SQL scripts in SSMS) after each phase and paste any error to me. I will fix it before we continue. I will not claim a phase "works" until you have run it.
4. Naming and style: C# conventions, `async` all the way for I/O, nullable reference types on, `AsNoTracking` for read-only queries, no magic strings (enums and constants).
