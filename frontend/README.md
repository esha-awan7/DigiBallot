# DigiBallot frontend

Everything the browser sees: Razor views, CSS, JavaScript and static files.

```
frontend/
├── Views/                 shared layout, account, home and results pages
│   ├── Shared/            _Layout, _Alerts, _Pager, _KpiCards, _ResultsNav, _ValidationScripts, Error
│   ├── Account/           Register, VerifyOtp, Login, AccessDenied
│   ├── Home/              landing page
│   └── Results/           Index, Constituency, PartySeats, Turnout
├── Areas/
│   ├── Admin/Views/       dashboard, provinces, cities, constituencies, parties, elections, candidates, voters, audit log
│   └── Voter/Views/       profile (voter dashboard), voting (election list, ballot, confirm)
└── wwwroot/
    ├── css/site.css       DigiBallot theme on top of Bootstrap 5
    ├── js/site.js         confirmations, single-submit vote button, OTP input, audit JSON
    ├── js/charts.js       Chart.js helpers (charts load JSON from the backend)
    ├── js/register.js     Province -> City -> NA / PA drop-downs
    ├── favicon.svg
    └── lib/               Bootstrap, Bootstrap Icons, jQuery validation, Chart.js (run tools/get-libs.ps1)
```

## How it connects to the backend

ASP.NET Core MVC renders these views on the server, so the frontend is not a separate app:

* `backend/DigiBallot.Web/DigiBallot.Web.csproj` **links** every `.cshtml` file here into the backend project at its
  normal MVC path (`Views/...`, `Areas/Admin/Views/...`). They are compiled with the backend, and in
  Visual Studio they appear in Solution Explorer under the project's `Views` and `Areas` folders.
* `backend/DigiBallot.Web/Program.cs` serves `frontend/wwwroot` as the web root (`/css/site.css`, `/js/...`, `/lib/...`).

Edit any file here and run the site with `run.ps1` from the repository root. Keep `frontend` and `backend` side by side.
