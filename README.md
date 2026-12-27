# DigiBallot

Digital Election Management and Analytics Simulation for Pakistan.
UET Lahore, Department of Data Science, Section A, Spring 2026.
One shared project for **CSC-104L Database Systems Lab** and **CSC-103L Object Oriented Programming Lab**.

> **All data is fictional sample data. This is a student simulation and is not for real elections.**

A voter registers, verifies a 6-digit email OTP, is approved by an admin, and then casts exactly one vote per
election for an approved candidate of their own constituency (halqa). An admin manages provinces, cities,
constituencies, parties, candidates, elections and voters. When an election closes, the system shows
constituency winners, winning margins, party seats, turnout (overall, by province, city and constituency)
and KPIs with Chart.js charts. **SQL Server itself** prevents duplicate votes, keeps ballots free of voter
identity and audits every change to elections and candidates.

---

## 1. Tech stack

| Layer | Choice |
|---|---|
| Runtime | C# on **.NET 10 LTS** |
| Web | ASP.NET Core MVC (Razor views, areas `Admin` and `Voter`) |
| Data access | Entity Framework Core (SQL Server provider), **database-first**, no migrations |
| Database | **Local** Microsoft SQL Server (Developer, Express or LocalDB), T-SQL procedures and triggers |
| Front end | Bootstrap 5, Bootstrap Icons, jQuery Validation, Chart.js (local files in `wwwroot/lib`) |
| Email | MailKit over SMTP (Gmail App Password), or the console in Development |

No cloud service of any kind is used. The database runs on your own Windows PC.

---

## 2. Repository layout

```
DigiBallot/
├── DigiBallot.sln              open this in Visual Studio
├── setup.ps1                   one-time setup: database, login, secrets, libraries, HTTPS certificate
├── run.ps1                     start the website on https://localhost:7180
├── README.md  .gitignore
├── .github/workflows/build.yml GitHub builds the project on every push (green tick = it compiles)
├── frontend/                   FRONTEND - what the browser sees (see frontend/README.md)
│   ├── Views/                  Razor views: layout, account, home, results
│   ├── Areas/Admin/Views/      admin pages
│   ├── Areas/Voter/Views/      voter dashboard, ballot, confirmation
│   └── wwwroot/                css/site.css, js/*.js, favicon.svg, lib/ (Bootstrap, Chart.js, ...)
├── backend/                    BACKEND - the ASP.NET Core MVC app (see backend/README.md)
│   └── DigiBallot.Web/         DigiBallot.Web.csproj, Program.cs, appsettings*.json, Domain, Data,
│                               Services, Models, Controllers, Areas/*/Controllers
├── database/                   DATABASE - SQL Server scripts (schema, login, synthetic data, tests)
├── docs/                       design documents
└── tools/get-libs.ps1          downloads the front-end libraries into frontend/wwwroot/lib
```

ASP.NET Core MVC renders the pages on the server, so frontend and backend run as **one website**:
the backend project links the Razor views from `frontend/` and serves `frontend/wwwroot` as its web root.
Keep the two folders side by side.

---

## Quick start (after the prerequisites in section 3)

1. Enable SQL logins once (section 4, step 2).
2. In PowerShell, in the repository folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\setup.ps1     # asks for your server name and two passwords
powershell -ExecutionPolicy Bypass -File .\run.ps1       # starts https://localhost:7180
```

Or open `DigiBallot.sln` in Visual Studio and press F5 (after `setup.ps1` has run once).
Sections 4 and 5 below explain every step that `setup.ps1` performs, if you prefer to do them by hand.

---

## 3. Prerequisites (Windows)

1. **.NET 10 SDK**: check with `dotnet --list-sdks` (a line starting with `10.0.`). Download: https://dotnet.microsoft.com/download
2. **SQL Server** on your PC (Developer or Express edition) and **SSMS**.
3. **Git**, and Visual Studio 2026 or VS Code with the C# Dev Kit extension.
4. Internet access once, for NuGet packages and `tools/get-libs.ps1`.

### Find your SQL Server instance name

Open PowerShell and run:

```powershell
Get-Service -Name 'MSSQL*' | Select-Object Name, Status
```

| You see | Your server name for connection strings |
|---|---|
| `MSSQLSERVER` (default instance, typical for Developer edition) | `localhost` |
| `MSSQL$SQLEXPRESS` (named instance, typical for Express) | `localhost\SQLEXPRESS` (same as `.\SQLEXPRESS`) |
| `MSSQL$SOMENAME` | `localhost\SOMENAME` |

It is also the "Server name" you type in the SSMS connect window. Below, **`<SERVER>`** means this name.

---

## 4. Setup, step by step

All commands are **PowerShell**, run from the repository root (the folder that contains `DigiBallot.sln`).

### Step 1 - Get the code

Put this project in a fresh folder (do not mix it with an earlier `dotnet new mvc` scaffold: the template's
`HomeController`, `ErrorViewModel` and views clash with this project).

```powershell
Set-Location 'C:\Projects\DigiBallot'
```

### Step 2 - Allow SQL Server logins (one time)

The application uses a SQL login with limited permissions, so SQL Server must accept SQL logins:

1. In SSMS, connect to `<SERVER>` with Windows Authentication.
2. Right-click the server in Object Explorer > **Properties** > **Security**.
3. Choose **SQL Server and Windows Authentication mode** > **OK**.
4. Right-click the server > **Restart** (answer Yes).

### Step 3 - Create the database

1. In SSMS, open `database\DigiBallot.sql`.
2. Press **Execute** (F5). It creates the `DigiBallot` database with all objects and the sample data.
   (If a `DigiBallot` database already exists it is dropped and rebuilt.)

### Step 4 - Create the limited application login

Choose a password with at least 8 characters, upper and lower case letters, a digit and a symbol.
Avoid quotes and `$`. Example: `DigiBallot#App2026`.

**Option A - command line** (`sqlcmd` is installed with SQL Server):

```powershell
sqlcmd -S <SERVER> -E -C -i database\DigiBallot_AppLogin.sql -v AppPassword="DigiBallot#App2026"
```

**Option B - SSMS:** open `database\DigiBallot_AppLogin.sql`, tick **Query > SQLCMD Mode**, type
`:setvar AppPassword "DigiBallot#App2026"` as the first line of the editor, press F5, and **do not save** the file.

> Run this step again every time you re-run `DigiBallot.sql` (rebuilding the database removes its users).

### Step 5 - Store the secrets (never in Git)

Secrets are kept by .NET user-secrets in `%APPDATA%\Microsoft\UserSecrets\`, outside the repository.

**Connection string** (replace `<SERVER>` and the password):

```powershell
dotnet user-secrets set 'ConnectionStrings:DigiBallot' 'Server=<SERVER>;Database=DigiBallot;User Id=digiballot_app;Password=DigiBallot#App2026;TrustServerCertificate=True' --project backend\DigiBallot.Web
```

Examples: `Server=localhost;...` (default instance) or `Server=localhost\SQLEXPRESS;...` (Express).

> Plan B, only if you cannot enable SQL logins: `Server=<SERVER>;Database=DigiBallot;Trusted_Connection=True;TrustServerCertificate=True`.
> The app then runs with your Windows account instead of the limited login (requirement F-34 is no longer demonstrated).

**OTP HMAC key** (random, generated on your PC):

```powershell
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
dotnet user-secrets set 'Otp:HmacKey' ([Convert]::ToBase64String($bytes)) --project backend\DigiBallot.Web
```

**First administrator** (created automatically on the first start):

```powershell
dotnet user-secrets set 'Seed:AdminName' 'System Admin' --project backend\DigiBallot.Web
dotnet user-secrets set 'Seed:AdminEmail' 'admin@digiballot.local' --project backend\DigiBallot.Web
dotnet user-secrets set 'Seed:AdminPassword' 'Admin#2026pass' --project backend\DigiBallot.Web
```

**Real email (optional).** Without these, OTP codes are printed in the console window (Development only).
Gmail needs 2-Step Verification and an App Password.

```powershell
dotnet user-secrets set 'Smtp:Host' 'smtp.gmail.com' --project backend\DigiBallot.Web
dotnet user-secrets set 'Smtp:Username' 'yourname@gmail.com' --project backend\DigiBallot.Web
dotnet user-secrets set 'Smtp:FromAddress' 'yourname@gmail.com' --project backend\DigiBallot.Web
dotnet user-secrets set 'Smtp:Password' 'your16charapppassword' --project backend\DigiBallot.Web
```

Check: `dotnet user-secrets list --project backend\DigiBallot.Web`

### Step 6 - Download the front-end libraries (one time)

```powershell
powershell -ExecutionPolicy Bypass -File tools\get-libs.ps1
```

### Step 7 - Build and run

```powershell
dotnet dev-certs https --trust
dotnet build
dotnet run --project backend\DigiBallot.Web
```

Open **https://localhost:7180**. On the first start the console shows `Administrator account ... created.`

### Upgrading an existing database: voter approval settings

The admin **Settings** page lets the administrator choose what happens after a voter verifies their email:
**Instant**, **After a delay** (1, 2, 5 or 10 minutes) or **Manual** (the default, the original behaviour).

* New install: `DigiBallot.sql` and `DigiBallot_AppLogin.sql` already include everything.
* Existing database (no data is lost): run `database\DigiBallot_ApprovalSettings.sql` once in SSMS,
  **before** starting the new version of the website. It adds `Users.EmailVerifiedAt`, the `AppSettings` table
  and the permission for `digiballot_app`. It is safe to run more than once.

### Step 8 - Database tests and synthetic data (optional)

In SSMS:

1. `database\DigiBallot_Tests.sql` - prints PASS / FAIL for T-01 to T-19 and shows a result grid.
   Run it on fresh sample data (re-run `DigiBallot.sql` + `DigiBallot_AppLogin.sql` first if you have already
   closed the Provincial election or voted as `voter01` through the app).
2. `database\DigiBallot_SyntheticData.sql` - adds about 50,000 voters and about 30,000 votes in the closed election.
   Run the tests again afterwards: T-19 then records real timings, and T-16 checks results against an
   independent recount instead of the hand-calculated sample numbers.

---

## 5. Demo walkthrough (about 10 minutes)

| # | As | Do | Shows |
|---|---|---|---|
| 1 | Admin | Log in with the `Seed:` email and password | Dashboard KPIs, voter and OTP charts, results of the closed sample election |
| 2 | Admin | Results > *General Election 2026 (Sample)* | Winners and margins, a **tie** in NA-3, an **Independent** winner in NA-4, party seats, turnout by province / city / constituency |
| 3 | Visitor | Log out, **Register** (Punjab > Lahore > NA-1 / PA-1) | Dependent drop-downs, validation, OTP issued |
| 4 | Voter | Read the code from the console (or email), enter it | OTP expiry, attempts, resend |
| 5 | Admin | Voters > Pending > Approve | Voter becomes eligible for every non-closed election (D3) |
| 6 | Voter | Vote > *Provincial Assembly Election 2026* > choose > confirm | Only approved PA-1 candidates; one vote |
| 7 | Voter | Try to open the ballot again | "You have already voted" (enforced by the database) |
| 8 | Admin | Elections > Provincial > **Close voting** > Results | Results appear only after closing |
| 9 | Admin | Audit log | Every insert / update / delete of elections and candidates, with who did it |

The ~40 sample voters (`voter01@sample.digiballot.local` ...) exist for results only and cannot log in.

---

## 6. Configuration reference

| Key | Secret? | Where | Default |
|---|---|---|---|
| `ConnectionStrings:DigiBallot` | yes | user-secrets | - |
| `Otp:HmacKey` | yes | user-secrets | - |
| `Otp:ExpiryMinutes`, `Otp:MaxAttempts`, `Otp:Length` | no | appsettings.json | 5, 5, 6 |
| `Seed:AdminName`, `Seed:AdminEmail`, `Seed:AdminPassword` | yes | user-secrets | - |
| `Smtp:Host`, `Smtp:FromAddress` | no (local switch) | user-secrets | empty = console email |
| `Smtp:Port` | no | appsettings.json | 587 |
| `Smtp:Username`, `Smtp:Password` | yes | user-secrets | - |

---

## 7. How the main rules are enforced

| Rule | Where |
|---|---|
| One vote per voter per election | `UQ_VoterParticipation_VoterId_ElectionId` + checks in `sp_CastVote` (one transaction, rollback on any failure) |
| Ballot privacy | `Ballots` has no voter column; the app login has **no** rights on `Ballots`; `VoterParticipation` has no timestamp |
| Only Active elections accept votes | `sp_CastVote` step 2 and trigger `trg_Ballots_RequireActiveElection` (error 50010) |
| Own constituency, approved candidate, eligible voter | `sp_CastVote` steps 3-6 (errors 50003-50006); composite foreign keys |
| Results only after closing | `sp_GetConstituencyResults`, `sp_GetPartySeats`, `sp_GetTurnout` raise 50020 otherwise |
| Winner, tie and margin logic in one place | view `vw_ConstituencyResults` |
| Who changed what | `trg_Elections_Audit`, `trg_Candidates_Audit`; the app sets `SESSION_CONTEXT('UserId')` on every connection |
| Least privilege | `digiballot_app`: CRUD on master data only, SELECT-only on participation and audit, EXECUTE on the procedures |
| Voter approval mode (Instant, After a delay, Manual) | `AppSettings` table, admin Settings page, `ApprovalWorker` (checks every 10 seconds) and `VoterService.ApproveDueAsync` |
| Passwords and OTPs | `PasswordHasher` (PBKDF2 + salt); OTP stored only as `HMAC-SHA256("UserId:code")`, constant-time compare |
| CSRF, roles | global `AutoValidateAntiforgeryToken`; `AdminControllerBase` / `VoterControllerBase` carry `[Authorize(Roles=...)]` |

---

## 8. Implementation notes (small decisions made while building)

* **EF mappings of composite keys.** The database has composite foreign keys on `VoterConstituencies`
  (constituency + type) and `Ballots` (election + candidate). EF Core maps the plain part of each relationship
  (a composite key on an identity column is fragile in EF); the database still enforces the full composite rule.
* **Triggers and EF Core.** `Elections`, `Candidates` and `Ballots` are declared with `HasTrigger(...)`, which
  is required for SQL Server tables that have triggers.
* **Extra error 50021** from `sp_GetTurnout` for an invalid `@GroupBy` value.
* **sp_CastVote and outer transactions.** If the caller already has a transaction (the test script does), the
  procedure uses a savepoint so the caller's earlier work is kept; otherwise it uses its own transaction.
* **OTP resend cooldown** of 30 seconds, so the resend button cannot flood a mailbox.
* **Opening an election** requires at least one Approved candidate. **Deleting** is allowed only while Upcoming.
* **Approving a voter** requires a verified email. **Rejecting** removes eligibility for non-closed elections
  in which the voter has not voted.
* **Constituency type** cannot change after creation (voter slots and candidates depend on it).

---

## 9. Troubleshooting

| Problem | Fix |
|---|---|
| App stops with "connection string ... is empty" | Do step 5 (`dotnet user-secrets list` to check). |
| `Login failed for user 'digiballot_app'` | Enable SQL logins (step 2), re-run step 4, check the password in the connection string. |
| `Cannot open database "DigiBallot"` | Run `database\DigiBallot.sql` (step 3), then step 4 again. |
| `The certificate chain was issued by an authority that is not trusted` | Keep `TrustServerCertificate=True` in the connection string. |
| Browser warns about HTTPS | `dotnet dev-certs https --trust`, then restart the browser. |
| No styles or "Chart.js is missing" | Run `tools\get-libs.ps1` (step 6). |
| No OTP email arrives | Without `Smtp:Host` the code is in the console window. With Gmail, use an App Password. |
| Test script says voter01 already voted | Re-run `DigiBallot.sql` and `DigiBallot_AppLogin.sql`, then the tests. |

---

## 10. Upload to GitHub

1. On https://github.com/new create an **empty** repository (no README, no .gitignore, no licence),
   for example `DigiBallot`.
2. In PowerShell, in the repository folder:

```powershell
git init -b main
git add .
git status      # check: no bin/, obj/, .vs/ or secrets.json in the list
git commit -m "DigiBallot: frontend, backend, database scripts and documentation"
git remote add origin https://github.com/YOUR_USERNAME/DigiBallot.git
git push -u origin main
```

3. Open the **Actions** tab on GitHub. The `build` workflow compiles the backend and every frontend view;
   a green tick means the project builds.

What is uploaded: `frontend/`, `backend/`, `database/`, `docs/`, the scripts and `frontend/wwwroot/lib` (after
`get-libs.ps1`). What is never uploaded: build output, Visual Studio files, your secrets (they live in
`%APPDATA%\Microsoft\UserSecrets`) and the database itself (only the scripts that rebuild it).

After changes: `git add .`, `git commit -m "what changed"`, `git push`.


## Group Members

- Esha Awan
- Musfira Gohar
- Meerub Sohail
- Hafiz Zohaib Ali