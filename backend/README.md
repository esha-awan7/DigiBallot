# DigiBallot backend

The ASP.NET Core MVC application on .NET 10: C# code, configuration and the project file.

```
backend/DigiBallot.Web/
├── DigiBallot.Web.csproj      project file (links the views from ../../frontend)
├── Program.cs                 dependency injection, cookie auth, routes, admin seeding, web root = frontend/wwwroot
├── appsettings.json           settings without secrets (secrets are in .NET user-secrets)
├── appsettings.Development.json
├── Properties/launchSettings.json   https://localhost:7180
├── Domain/                    Enums (6), Entities (14), DomainRuleException
├── Data/                      DigiBallotDbContext, Configurations (14 mappings), SessionContextInterceptor, AdminSeeder
├── Services/
│   ├── Abstractions/          13 interfaces (IElectionService, IVotingService, IOtpService, ...)
│   ├── Infrastructure/        OtpService, SmtpEmailSender, ConsoleEmailSender, CurrentUser, options, SqlErrors
│   └── *.cs                   10 module services (Account, Location, Voter, Party, Candidate, Election, Voting, Results, Dashboard, AuditLog)
├── Models/                    view models, Results (procedure rows), Common (PagedList, OperationResult, ...)
├── Controllers/               Home, Account, Results, AppControllerBase
└── Areas/
    ├── Admin/Controllers/     AdminControllerBase + 9 admin controllers
    └── Voter/Controllers/     VoterControllerBase + Profile, Voting
```

Database: local SQL Server only (scripts in `../database`). The connection string lives in user-secrets, set by `setup.ps1`.
