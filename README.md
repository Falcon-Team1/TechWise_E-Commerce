# TechWise Web Application

TechWise is a smart e-commerce and product-intelligence application. A shopping sentence becomes
structured requirements, the catalogue is filtered on the server, compatibility and purchase
decisions are computed from stored facts, and ownership continues into a verified second-life
marketplace.

Implemented today: SQL Server persistence with EF Core, JWT authentication, backend RBAC, the product
and product-truth domain, deterministic search, compatibility, the decision engine, ownership and
lifecycle tracking, and the second-life marketplace with reviewer-assessed eligibility and ownership
transfer.

AI is not the source of truth. A provider-agnostic adapter (OpenAI-compatible chat completions) is
implemented and used for requirement extraction, interview wording and recommendation explanations.
Every suggestion is validated by the backend, and search, comparison, scoring and the decision
engine keep working when no provider is configured. Nothing in this repository contains an API key.

---

## Repository layout

```
TechWise Web Application/
├─ frontend/        React 19 + TypeScript + Vite single-page application
├─ backend/         ASP.NET Core 10 solution (Api / Application / Domain / Infrastructure)
└─ docs/            Implementation documentation, decisions, status, and verification evidence
```

---

## Prerequisites

| Tool | Version used |
|---|---|
| Node.js | 24.16 |
| npm | 12 |
| .NET SDK | 10.0.400 |
| SQL Server | LocalDB `MSSQLLocalDB` (development) |

---

## Run locally

### 1. Database

The development configuration points at LocalDB:

```
Server=(localdb)\MSSQLLocalDB;Database=TechWise;Trusted_Connection=True;TrustServerCertificate=True
```

It is stored in `backend/src/TechWise.Api/appsettings.Development.json` (`Persistence:Provider`,
`Persistence:ConnectionString`). No credentials are committed. Point a different environment at its
own SQL Server instance with configuration or environment variables.

### 2. API

```bash
cd backend
dotnet run --project src/TechWise.Api/TechWise.Api.csproj --launch-profile http -- --seed
```

- HTTP: `http://localhost:5080`
- OpenAPI JSON (Development): `http://localhost:5080/openapi/v1.json`
- `--seed` applies migrations (if needed), seeds reference data, imports the reviewed real
  catalogue bundle from `backend/data/catalogue/scan-catalogue.json`, and then seeds the idempotent
  demo marketplace (users, reviews for every product, assets, ownership, listings, evidence,
  condition and eligibility assessments, and price history).

Without `--seed`, apply migrations explicitly:

```bash
dotnet ef database update --project src/TechWise.Infrastructure --startup-project src/TechWise.Api
```

`--import-catalogue` re-imports only the bundle. `TECHWISE_CATALOGUE_FILE` can point at a bundle
outside the source tree. The pipeline is documented in `docs/CATALOGUE_PIPELINE.md`.

### 3. Web app

```bash
cd frontend
npm install
npm run dev
```

Open `http://localhost:5173/`.

```dotenv
VITE_API_BASE_URL=http://localhost:5080
VITE_SHOW_ENV_BANNER=true
```

Every `VITE_*` value is public in the browser bundle. Never place a secret there.

### 4. Accounts

Register from `/sign-in?mode=register`; new accounts receive the **Customer** role. There is no
pre-seeded customer account: the catalogue is real, ownership starts empty, and the first purchase
creates the first asset.

`Seller` may be granted to a customer through the seller workflow. **Reviewer** and
**Administrator** are granted in the database (`UserRoleAssignments`); there is no self-service or
admin API for role escalation, and the API never lets a token grant itself a role.

---

## Application routes

| Route | Purpose |
|---|---|
| `/splash`, `/onboarding` | Branded startup route and first-visit introduction; `/` redirects to `/splash` |
| `/home` | Storefront: categories, featured and value picks, second-life entry |
| `/search`, `/search-results` | Intent search with visible structured requirements |
| `/hardware` | Catalogue with server-side category, brand, and price filters |
| `/product/:id` | Product dossier: specifications, provenance, reviews |
| `/product/:id/truth` | Product truth layer with fact classes and sources |
| `/compare` | Side-by-side facts plus Help me choose (the decision engine lives here; `/decision` redirects) |
| `/own`, `/own/:assetId` | Ownership fleet, lifecycle timeline, usage, advice |
| `/market`, `/market/:listingId` | Second-life marketplace and listing trust tiers |
| `/sell/manage` | Seller workspace: draft, submit, evidence, status, publish when Eligible |
| `/sign-in` | Register or sign in |
| `/credits` | Source and licence for every imported product photograph |
| `/diagnostics`, `/design-system` | Development builds only; not linked for customers |
| `/docs`, `/assistant`, … (legacy) | Redirect to real customer surfaces; no placeholder screens remain |

---

## API surface

| Area | Endpoints |
|---|---|
| System | `GET /api/v1/system/health`, `GET /api/v1/system/readiness` |
| Auth | `POST /api/v1/auth/register`, `POST /api/v1/auth/sign-in`, `GET /api/v1/auth/me` |
| Catalogue | `GET /api/v1/catalog/categories`, `/catalog/products`, `/catalog/products/{id}`, `/{id}/truth`, `/{id}/reviews` |
| Search | `POST /api/v1/search`, `POST /api/v1/search/interpret` |
| Compatibility | `GET /api/v1/compatibility`, `GET /api/v1/compatibility/product/{id}` |
| Decision | `POST /api/v1/decision/evaluate` |
| Lifecycle advice | `POST /api/v1/lifecycle/advise` |
| Ownership | `GET/POST /api/v1/ownership/assets`, `/{id}`, `/{id}/timeline`, `/{id}/usage` |
| Reviews | `POST /api/v1/reviews` (owner-gated); `GET /api/v1/catalog/products/{id}/reviews` (public, cross-user) |
| Marketplace | `GET /listings`, `/listings/{id}`, `/my-listings`; `POST /listings`, `/{id}/submit`, `/{id}/publish`, `/{id}/evidence`, `/{id}/evidence/file`, `/{id}/evidence/{evidenceId}/assessment`, `/{id}/eligibility`, `PATCH /{id}/price`, `POST /{id}/condition`, `POST /{id}/blocking-conditions`, `POST /blocking-conditions/{id}/resolve`, `/{id}/transfer` |
| Evidence files | `GET /listings/{id}/evidence/{evidenceId}/file` (owner and reviewer only) |

Errors are RFC 7807 `application/problem+json` with a stable `code` and a trace ID.

---

## Second-life rules in force

- Only the validated current owner may create a listing for an asset.
- Submitting a listing does not make it live. A reviewer must accept evidence, and the deterministic
  eligibility assessment must return `Eligible`.
- Eligibility requires platform-origin acquisition, no open blocking condition, and accepted evidence.
- A transfer closes the seller's ownership period and opens the buyer's. The asset, its first
  acquisition date, and its usage history are unchanged; prior holders are masked.
- No payment, escrow, shipping, or delivery is recorded, and no listing claims physical inspection.

---

## Verify

```bash
# Frontend
cd frontend
npm run typecheck
npm run lint
npm test
npm run build

# Backend
cd backend
dotnet build TechWise.slnx -warnaserror
dotnet test TechWise.slnx
```

Current state: backend **122/122 tests**, frontend **58/58 tests**, scraper **63/63 tests**, zero
build warnings, zero lint errors. The backend integration tests create a real SQL Server LocalDB
database per run, apply the real migration, and exercise authentication, checkout integrity,
ownership isolation, the marketplace lifecycle, the catalogue query contract and the decision
engine over HTTP.

Evidence and exact results: `docs/VERIFICATION.md`. Current status:
`docs/PROJECT_STATUS.md`. Catalogue pipeline: `docs/CATALOGUE_PIPELINE.md`. Database design and
mapping: `docs/DATABASE_IMPLEMENTATION.md`.

### Manual integration check

1. Start the API with `--seed`, then the web app.
2. `/home` shows the real catalogue with product photographs and their recorded source.
3. Open a product: specifications are marked source-attributed, and the gallery shows that
   product's own photographs.
4. Register an account, add a product to the cart, and check out. Online payment is simulated; the
   order is `Paid` and ownership is created.
5. `/orders` still lists the order and its receipt after a refresh or a new sign-in.
6. `/own` lists the purchased asset. Create a draft in `/sell/manage`, submit it, and add evidence.
   It stays invisible on `/market` until a reviewer records an accepted assessment.
7. `/market` can show the published listing; a second account can acquire it and finds the asset
   under `/own` with its acquisition history.
8. In development, `/diagnostics` shows health and readiness; both report `ok`.

---

## AI provider configuration

The provider is configured **only** through environment variables (or the equivalent `Ai`
configuration section). No key is ever committed, logged, or sent to the browser.

| Variable | Required | Meaning |
|---|---|---|
| `AI_PROVIDER` | yes | `openai` (any OpenAI-compatible endpoint), `azure-openai`, or your provider label |
| `AI_API_KEY` | yes | Secret key. Sent only in the `Authorization: Bearer` header (or `api-key` for Azure) |
| `AI_MODEL` | yes | Model or deployment name, e.g. the exact model id your provider expects |
| `AI_BASE_URL` | no | Defaults to `https://api.openai.com/v1/`. Set it for Groq, OpenRouter, Together, a proxy, or an on-prem gateway |
| `AI_API_VERSION` | no | Azure OpenAI API version (defaults to `2024-06-01`) |
| `AI_TIMEOUT_SECONDS` | no | Provider timeout, default `10` |

PowerShell example (current session only):

```powershell
$env:AI_PROVIDER = "openai"
$env:AI_API_KEY  = "<your key>"
$env:AI_MODEL    = "<model id>"
# optional: $env:AI_BASE_URL = "https://api.openai.com/v1/"
dotnet run --project backend/src/TechWise.Api/TechWise.Api.csproj --launch-profile http
```

If the provider is unconfigured, unreachable, slow, returns a non-2xx status, or returns output that
fails validation, the backend falls back to the deterministic path and the UI labels the result as
coming from the deterministic engine. The AI key is used only by the API process. For local
development these values can live in `backend/.env` (git-ignored; copy `backend/.env.example`); a real
process environment variable takes precedence.

## Catalogue data

`--seed` imports the committed real catalogue: 24 products (8 laptops, 8 monitors, 8 headphones)
read from Scan Computers product pages, with 662 source-attributed facts and 48 locally stored
product photographs. Every product keeps its source URL; every fact is `Retailer` /
`SourceAttributed` / `Medium` confidence; every image is `RetailerListingReference` and
`IsIllustrative = false`. Prices are GBP reference prices from the listing, not a TechWise quote.

The pipeline (crawl → normalize → import) and its rejection rules are documented in
`docs/CATALOGUE_PIPELINE.md`. A synthetic demo catalogue remains in the repository only as an
integration-test fixture; it is never seeded into a user-facing database.
