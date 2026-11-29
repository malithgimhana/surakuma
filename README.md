<p align="center">
  <img src="frontend/public/surakuma-email-logo.png" width="110" alt="Surakuma logo">
</p>
<h1 align="center">Surakuma · සුරැකුම</h1>
 
<p align="center"><strong>AI-assisted humanitarian aid coordination for Sri Lanka, India and Nepal</strong></p>
<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white" alt=".NET 10">
  <img src="https://img.shields.io/badge/React-19-087EA4?logo=react&logoColor=white" alt="React 19">
  <img src="https://img.shields.io/badge/TypeScript-5.9-3178C6?logo=typescript&logoColor=white" alt="TypeScript">
  <img src="https://img.shields.io/badge/SQL%20Server-LocalDB-A4262C?logo=microsoftsqlserver&logoColor=white" alt="SQL Server">
  <img src="https://img.shields.io/badge/AI-OpenAI%20%2B%20local%20rules-166534" alt="AI">
  <a href="https://github.com/malithgimhana/surakuma/actions/workflows/ci.yml"><img src="https://github.com/malithgimhana/surakuma/actions/workflows/ci.yml/badge.svg?branch=main" alt="CI status"></a>
</p>
<p align="center">
  <a href="#-overview">Overview</a> ·
  <a href="#-features">Features</a> ·
  <a href="#-gallery">Gallery</a> ·
  <a href="#-installation">Installation</a> ·
  <a href="#-configuration">Configuration</a> ·
  <a href="#-test-credentials">Test credentials</a> ·
  <a href="#-api-information">API</a> ·
  <a href="#-known-limitations">Known limitations</a> ·
  <a href="#-team">Team</a>
</p>
![Surakuma public homepage](assets/readme/homepage.jpg)
 
---
 
## 🌍 Overview
 
In a crisis, requests, stock counts, shelter space and field updates arrive through many channels. **Surakuma** gives households one place to ask for help and track it, and gives response organisations one shared case record to prioritise, allocate, deliver and verify aid.
 
- **For citizens:** submit a request (food and water, medical, shelter, transport, accessibility), follow its status and give feedback.
- **For response teams:** triage cases, reserve stock, dispatch supplies, place households in shelters, assign volunteers and track funding.
- **For administrators:** country-scoped dashboards, reports (CSV and PDF) and a full audit trail.
- **AI assists, people decide.** Every recommendation shows its source and a staff member approves, changes or rejects it.
Surakuma is a university software engineering project. It supports **Sri Lanka, India and Nepal** and the **English, Sinhala, Tamil, Hindi and Nepali** languages.
 
```mermaid
flowchart LR
    A[Citizen submits request] --> B[Routing and triage]
    B --> C[Case manager review<br/>AI evidence + human decision]
    C --> D{Type of aid}
    D -->|Supplies| E[Coordinator authorises<br/>Logistics packs and dispatches]
    D -->|Shelter| F[Shelter staff reserve<br/>and check in household]
    D -->|Field help| G[Volunteer assigned<br/>and report verified]
    E --> H[Delivery or handover confirmed]
    F --> H
    G --> H
    H --> I[Case fulfilled and closed<br/>citizen notified]
```
 
## ✨ Features
 
| | Area | What it does |
| --- | --- | --- |
| 🆘 | **Citizen assistance** | Category-specific request forms, drafts, evidence upload, status tracking, feedback |
| 📋 | **Case management** | Automatic routing or staff triage, case manager assignment, decisions, escalation |
| 📦 | **Logistics** | Depots, stock movements, reservations, packing, dispatch, receipts, partial deliveries |
| 🏠 | **Shelters** | Capacity and accessibility, placement review, check-in and departure |
| 🙋 | **Volunteers** | Verified rosters, availability, skill-based assignment, report verification |
| 💰 | **Donors and funding** | Campaigns, pledges, receipts, allocations, expenses |
| 🚨 | **Public alerts** | Country-specific alerts with translations and a review workflow |
| 🤖 | **AI decision support** | Request classification, priority, duplicate detection, resource, shelter and volunteer ranking, demand forecasts, anomaly flags, multilingual drafts, crisis briefings |
| 🗺️ | **Maps** | Leaflet and OpenStreetMap, bundled place-name search, optional online geocoding and driving routes |
| 🔔 | **Notifications** | In-app, email (Brevo or local capture), optional browser push |
| 📊 | **Reports and audit** | Scoped dashboards, CSV and PDF export, recorded audit history |
| 🔐 | **Role-based access** | 12 roles, scoped by country, organisation, crisis or depot |
 
**Roles:** System Administrator, Country Administrator, Case Manager, Crisis Coordinator, Logistics Officer, Shelter Administrator, Volunteer Coordinator, Volunteer, Citizen, Funding Officer, Donor, Partner.
 
## 🖼️ Gallery
 
> All captures use fictional demonstration data.
 
| Citizen dashboard | Assistance request |
| --- | --- |
| <img src="assets/readme/citizen-dashboard.jpg" width="480" alt="Citizen dashboard"> | <img src="assets/readme/citizen-request.jpg" width="480" alt="Assistance request form"> |
 
| Request tracking | Case manager and AI review |
| --- | --- |
| <img src="assets/readme/my-requests.jpg" width="480" alt="Request tracking"> | <img src="assets/readme/case-manager.jpg" width="480" alt="Case manager review"> |
 
| Crisis coordination | Logistics |
| --- | --- |
| <img src="assets/readme/crisis-coordinator.jpg" width="480" alt="Crisis coordinator workspace"> | <img src="assets/readme/logistics.jpg" width="480" alt="Logistics workspace"> |
 
| Shelter administration | Volunteer coordination |
| --- | --- |
| <img src="assets/readme/shelter-administration.jpg" width="480" alt="Shelter administrator workspace"> | <img src="assets/readme/volunteer-coordination.jpg" width="480" alt="Volunteer coordinator workspace"> |
 
| Country administration | Operational reports |
| --- | --- |
| <img src="assets/readme/administration.jpg" width="480" alt="Country administration"> | <img src="assets/readme/reports.jpg" width="480" alt="Operational reports"> |
 
## 🚀 Installation
 
### Prerequisites
 
| Requirement | Version |
| --- | --- |
| Windows | 10 or 11 |
| PowerShell | 7.4 or later |
| Git | any recent version |
| .NET SDK | 10 |
| Node.js | 24 LTS (with npm) |
| SQL Server Express LocalDB | `sqllocaldb` on PATH |
 
The first run needs internet access for NuGet and npm.
 
### Install and run

Open **PowerShell 7.4 or later**. If you already cloned the repository, open PowerShell in the `surakuma` folder. For a new clone, run:

```powershell
git clone https://github.com/malithgimhana/surakuma.git
Set-Location surakuma
```

#### Update an existing checkout

Stop the running launcher with **Ctrl+C**. From the `surakuma` folder on `main`, pull the update:

```powershell
git pull --ff-only origin main
```

Then run the `-Setup` command below for **local development, Full Integration or the prepared database**, depending on your installation. This refreshes dependencies and checks the selected database. For routine restarts between updates, omit `-Setup`.

#### Start with your own local database

This prepares `Surakuma_Development` on your PC and starts the website. A fresh database contains reference data and roles. Citizens and donors can register from the website.

```powershell
.\scripts\Start-Surakuma.ps1 -Setup -Local
```

#### Start Full Integration for assessment

This prepares `Surakuma_Assessment_Full` with synthetic users and exercise data for Sri Lanka, India and Nepal. Repeat setup preserves the existing assessment records.

```powershell
.\scripts\Start-Surakuma.ps1 -Setup -FullIntegration
```

For later launches, use `.\scripts\Start-Surakuma.ps1 -FullIntegration`. Live OpenAI, Brevo and online mapping use the assessment owner's privately supplied settings. The launcher reports which integrations are ready. The synthetic logins below also work without provider credentials. Real demo logins are provisioned when the private assessment profile includes those accounts.

#### Use the prepared database and listed test accounts

Use this option when you have the team's prepared database. If needed, restore it as `Surakuma` on `(localdb)\MSSQLLocalDB`, then run:

```powershell
.\scripts\Start-Surakuma.ps1 -Setup -Local -Database Surakuma
```

If setup reports older pending migrations, ask the assessment owner for a backup prepared for this version.

The launcher starts the backend API and frontend website together. When it prints **Surakuma is ready**, open [http://localhost:5173](http://localhost:5173) and sign in with an account from [Test credentials](#-test-credentials). Keep this one terminal open while using the website. Press **Ctrl+C** to stop both services.

**On later runs**, open PowerShell in the repository folder and run:

```powershell
.\scripts\Start-Surakuma.ps1 -Local -Database Surakuma
```

#### Start the Sri Lanka demo with local email capture

To create a separate database with a synthetic Sri Lanka scenario, run this once from the repository folder:

```powershell
.\scripts\Setup.ps1 -Assessment
```

Copy the full `Start-Surakuma.ps1` command printed by setup and run it in the same terminal. It starts both services with the generated database name. Setup also prints the path to the login sheet for this demo. Save the printed start command and reuse it whenever you want to reopen the same demo.

| URL | Purpose |
| --- | --- |
| http://localhost:5173 | Website and sign-in |
| https://localhost:7043/swagger | API documentation (Swagger) |
| https://localhost:7043/api/v1/health | Liveness check |
| https://localhost:7043/api/v1/ready | Database check |

If a default port is busy, append `-ApiPort 7143 -WebPort 5192` to your start command and open the website URL printed by the launcher.

### Run the automated tests
 
```powershell
sqllocaldb start MSSQLLocalDB
$env:SURAKUMA_TEST_SERVER = '(localdb)\MSSQLLocalDB'
.\scripts\Test.ps1
```
 
This runs the xUnit backend tests against disposable SQL Server databases, the production frontend build and the Vitest suite. The browser suite is run with `.\scripts\Test-InternationalAcceptance.ps1`.
 
## ⚙️ Configuration
 
Surakuma runs locally **without any configuration**. Each PC uses its own SQL Server database. Local triage scoring and place-name search work without provider keys. OpenAI assessment and Brevo delivery require configured credentials. Change a setting only when you need a real integration or a different database.
 
For local development, use the Git-ignored `backend/data/development-settings.json` (see the [example](backend/development-settings.example.json)) or PowerShell environment variables. For Full Integration, use the assessment settings provided privately in the same PowerShell session. The provider variables are `Ai__OpenAiApiKey` (or `OPENAI_API_KEY`), `Email__ApiKey`, `Email__Sender`, and `Mapping__ApiKey`. The launcher selects Full Integration automatically when these provider settings are present, so use `-Local` to select local development explicitly. Keep provider keys in private settings and out of Git.
 
### Backend settings
 
| Setting | Default | Purpose |
| --- | --- | --- |
| `ConnectionStrings__Default` | LocalDB, database `Surakuma_Development`, Windows authentication | SQL Server connection |
| `Jwt__Key` | generated automatically on first local run | Token signing key. Set it explicitly outside local development |
| `Jwt__Issuer`, `Jwt__Audience` | `Surakuma`, `Surakuma.Client` | Token validation |
| `Cors__Origins` | `http://localhost:5173` and `127.0.0.1` variants | Browser origins allowed to call the API |
| `Email__Provider` | `Brevo`, with `Capture` for the Sri Lanka fixture | Full Integration sends Brevo email to real addresses. Synthetic accounts receive in-app notifications. |
| `Email__PortalBaseUrl` | `http://localhost:5173` | Link base used in emails |
| `Ai__OpenAiApiKey` | empty | Enables OpenAI features. Without it, AI runs on local rules |
| `Ai__OpenAiModel` | `gpt-6-luna` | OpenAI text model |
| `Ai__Tasks__triage__Provider`, `Ai__Tasks__embedding__Provider` | `OpenAI`, with local fallback | Set a task to `Rules` to run it locally. |
| `Mapping__ApiKey` | empty | openrouteservice key for online geocoding and driving routes |
| `BrowserPush__PublicKey`, `BrowserPush__PrivateKey`, `BrowserPush__Subject` | empty | VAPID keys for optional browser push |
| `RateLimits__AuthPermitLimit` | `20` per minute | Sign-in rate limit |
| `RateLimits__GlobalPermitLimit` | `240` | Global per-IP request limit |
 
#### Location search without a key

Choose the matching country and try **Colombo Fort Railway Station**, **New Delhi** or **Kathmandu**. Local results cover selected named settlements, administrative areas and landmarks. Check the label and pin before submitting a request. The index contains names, aliases and coordinates adapted from the [GeoNames country extracts](https://www.geonames.org/export/) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

### Frontend settings
 
| Setting | Default | Purpose |
| --- | --- | --- |
| `VITE_API_URL` | `/api/v1` | API base path (see [`frontend/.env.example`](frontend/.env.example)) |
| `SURAKUMA_API_PROXY` | `https://localhost:7043` | Where the Vite dev server forwards `/api` |
 
## 🔑 Test credentials
 
Use these accounts to explore each role. All of them share one password. They exist in the team's shared test database; a fresh local database has its own accounts (see the note below the table).
 
**Password for all accounts:** `Surakuma@123`
 
| Role | Email | Try this |
| --- | --- | --- |
| System Administrator | `info.surakuma@gmail.com` | Cross-country oversight, reports and audit |
| Country Administrator | `me.sanjuhansamal@gmail.com` | Review organisations, staff access and activity |
| Case Manager | `contact.ndewon@gmail.com` | Review evidence and AI assessment, save a decision |
| Crisis Coordinator | `contact.miadavis987@gmail.com` | Confirm crisis scope, authorise fulfilment |
| Logistics Officer | `abhee2327@gmail.com` | Reserve and pack stock, dispatch, record receipt |
| Shelter Administrator | `suhanasiingh@gmail.com` | Reserve a placement, check in a household |
| Volunteer Coordinator | `sanshenhasat@gmail.com` | Assign a volunteer, verify the field report |
| Volunteer 1 | `vichamp3434@gmail.com` | Accept an assignment, report the outcome |
| Volunteer 2 | `sanjuhansamal64@gmail.com` | Second account for assignment and availability checks |
| Citizen | `nurudarwin@gmail.com` | Submit a request, track progress, give feedback |
| Funding Officer | `info.silvajosh@gmail.com` | Review receipts, allocations and expenses |
| Donor | `nickildewon@gmail.com` | Pledge to a campaign, track the contribution (**use the donor sign-in**) |
 
**Account rules:** passwords need at least 10 characters. Five failed sign-ins lock an account for 10 minutes.
 
**Suggested demo path:** submit a food request as the Citizen, review and approve it as the Case Manager, authorise fulfilment as the Crisis Coordinator, then reserve, pack and dispatch the stock as the Logistics Officer. Record a partial delivery first, then deliver the remainder.
 
Full Integration synthetic accounts use `Surakuma@123`. Start with `citizen@surakuma.test`, `case@surakuma.test`, or `admin@surakuma.test`. Add `-in` or `-np` to a country-specific account name for India or Nepal, for example `case-in@surakuma.test`. The system administrator is shared across countries.

<details>
<summary><strong>Running locally with the built-in assessment data?</strong></summary>
`Setup.ps1 -Assessment` creates its own synthetic accounts instead of the ones above. They use the `@surakuma.test` domain (`citizen@`, `case@`, `coordinator@`, `logistics@`, `shelter@`, `volunteers@`, `volunteer@`, `volunteer2@`, `funding@`, `donor@`, `partner@`, `country-admin@` and `admin@`). The setup script generates a random shared password and saves it to a git-ignored file:
 
```text
backend/data/assessment/<database-name>/ASSESSMENT-ACCESS-PRIVATE.md
```
 
Open that file locally to copy the password.
 
</details>
## 📡 API information
 
| Item | Details |
| --- | --- |
| **Base URL** | `https://localhost:7043/api/v1` |
| **Docs** | `https://localhost:7043/swagger` (Development only) |
| **Auth** | JWT bearer access token (15 min) plus a rotating refresh token in an HTTP-only cookie (7 days) |
| **Errors** | JSON `ProblemDetails` |
| **Access** | Role **and** scope (country, organisation, crisis, depot) are checked on every request |
 
**Try it in PowerShell.** Step 1 signs in and receives an access token. Step 2 sends that token to a protected endpoint. This uses the Citizen test account.
 
```powershell
# 1. Sign in and keep the access token
$body  = @{ email = 'nurudarwin@gmail.com'; password = 'Surakuma@123' } | ConvertTo-Json
$login = Invoke-RestMethod -Method Post -Uri https://localhost:7043/api/v1/auth/login `
  -ContentType 'application/json' -Body $body -SkipCertificateCheck
 
# 2. Call a protected endpoint (the citizen's own requests)
Invoke-RestMethod -Uri https://localhost:7043/api/v1/requests/mine `
  -Headers @{ Authorization = "Bearer $($login.accessToken)" } -SkipCertificateCheck
```
 
`-SkipCertificateCheck` accepts the local development HTTPS certificate. Tokens expire after 15 minutes, so repeat step 1 when you get a 401.
 
| Area | Example routes |
| --- | --- |
| Authentication | `POST /auth/register`, `/auth/login`, `/auth/donor/login`, `/auth/refresh`, `/auth/logout`, `/auth/forgot-password` |
| Public | `GET /health`, `/ready`, `/shelters`, `/alerts` |
| Requests and cases | `GET /requests/mine`, `/requests/triage`, `/requests/{id}`; `POST /requests/{id}/decisions`, `/escalate`, `/feedback` |
| Fulfilment and logistics | `POST /fulfillment/cases/{id}/authorize`, `/fulfillment/cases/{id}/dispatches`; `/logistics/orders`, `/logistics/depots` |
| Funding | `/funding/{country}/campaigns`, `/donations/{id}/confirm`, `/allocations/{id}/expenses` |
| AI decision support | `POST /crises/{crisisId}/decision-support/forecasts`, `/briefings` |
| Administration and reports | `GET /admin/overview`, `/admin/reports`, `/admin/reports/export`, `/admin/reports/export/pdf` |
 
Rate limits (per IP): 240 requests globally, 20 per minute on auth, 30 per minute on maps, 20 per minute on AI drafts. Swagger lists every endpoint with its schema.
 
## ⚠️ Known limitations
 
| Area | Limitation |
| --- | --- |
| Platform | Setup and start scripts need **Windows, PowerShell 7.4 and SQL Server LocalDB**. No Docker or Linux/macOS path is provided. |
| Assessment data | Full Integration reuses its assessment database. `Setup.ps1 -Assessment` creates a separate Sri Lanka fixture each time. |
| Accounts | A plain `Setup.ps1` (without `-Assessment`) creates reference data only, with no user accounts. Only citizens and donors can self-register. |
| Coverage | Full Integration includes exercise data for Sri Lanka, India and Nepal. The separate local capture fixture covers Sri Lanka. |
| AI | Advisory only. OpenAI features need an API key, access to the configured models and feature flags. Local rules remain available. Forecasts are withheld when data is sparse. |
| Payments | No online payment processing. Funding receipts are recorded manually from external transactions. |
| Maps and email | Offline search covers places in the bundled index. Reverse geocoding and driving routes require a mapping key. Real email delivery requires Brevo credentials and a verified sender. |
| Deployment | CI ends at a build artifact. CORS and allowed hosts are limited to localhost, and background workers run inside the API process. |
| Testing | Playwright browser tests are not part of CI. |
 
## 👥 Team
 
| Contributor | Area |
| --- | --- |
| [Malith Gimhana](https://github.com/malithgimhana) | Public and citizen frontend |
| [Navitha Thewnim](https://github.com/navithathewnim17-hub) | Staff and administration frontend |
| [MAY-Vimansa](https://github.com/MAY-Vimansa) | Backend API and security |
| [Sanju Hansamal](https://github.com/sashansamal) | Backend business logic and integrations |
| [Ravishka Nirmal](https://github.com/WRR-Nirmal) | Database and data access |
| [ipjrathnayake](https://github.com/ipjrathnayake) | Testing, integration and delivery |
 
---
 
<p align="center"><sub>Built as a university software architecture project · Sri Lanka · India · Nepal</sub></p>
 
