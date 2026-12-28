# CadenceStudy

**English** | [Português (BR)](README.pt-BR.md)

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![Angular](https://img.shields.io/badge/Angular-Signals-DD0031?logo=angular&logoColor=white)
![SQLite](https://img.shields.io/badge/SQLite-EF%20Core-003B57?logo=sqlite&logoColor=white)
![Scalar](https://img.shields.io/badge/OpenAPI-Scalar-1C1C1C)
![Workflow](https://img.shields.io/badge/Workflow-Spec--Driven%20Development-0969DA)
![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)

An invite-only spaced-repetition study planner built with **.NET 10 (Vertical Slice Architecture)**, **Angular (Signals)**, **SQLite**, **Scalar**, and **Spec-Driven Development (SDD)**.

> **Status:** The approved MVP specifications in [`/specs`](specs/) define the target architecture below (Google OIDC invite-only auth, server-managed AI, editable prerequisite-ordered plans, on-demand lessons, BKT + SM-2 scheduling, and admin governance). Implementation slices are being delivered incrementally via Pull Requests from `main`.

---

## Target Architecture (Approved Specs)

```mermaid
flowchart LR
    SPA["Angular SPA<br/>(Signals + Same-Origin XSRF)"]
    API["ASP.NET Core Minimal APIs<br/>(Vertical Slices + Auth/CSRF/Limits)"]
    DOMAIN["Pure Domain<br/>(BKT, SM-2, Mastery, DAG, TodayQueue)"]
    INFRA["Infrastructure<br/>(EF Core SQLite WAL & Server-Only AI)"]
    SQLITE[("SQLite Database")]
    AI["Server-Managed AI Provider<br/>(AiProviderOptions via Secret Manager / Env)"]

    SPA --> API
    API --> DOMAIN
    API --> INFRA
    INFRA --> SQLITE
    INFRA --> AI
```

---

## Core Design Highlights

- **Study Flow:**
  1. Learner provides `Subject`, `Goal`, and `DailyMinutes`.
  2. AI generates an editable, acyclic prerequisite-ordered study plan (in the learner's input language).
  3. On-demand lessons (`Explanation`, `Example`, `CommonMistakes`, `Summary`) are validated, sanitized, and persisted (with optional explicit regeneration).
  4. Lesson-grounded quizzes are generated and graded strictly on the server, including **"I don't know"** and **"Question has an error"** actions.
  5. **Today** prioritizes pending reviews first (including due maintenance reviews for mastered concepts), then newly unlocked concepts.
  6. Wrong or **"I don't know"** answers show the related excerpt grounded in the saved lesson.

- **Learning Engine (Pure Domain):**
  - **BKT (Bayesian Knowledge Tracing)** per concept with configurable defaults: `P(L0)=0.50`, `P(G)=0.25`, `P(S)=0.10`, `P(T)=0.10`.
  - **Classic SM-2** derived from BKT mastery (`>=0.95 -> 5`, `>=0.80 -> 4`, `>=0.60 -> 3`, `>=0.40 -> 2`, `>=0.20 -> 1`, `<0.20 -> 0`), with no deadline clamping.
  - **Mastered criterion:** `MasteryProbability >= 0.95` AND non-contested correct answers on **2 different UTC days** with **2 different questions**.
  - Contested questions never modify mastery, scheduling, or mastery evidence.

- **Security & Governance:**
  - **Server-only AI key:** read from `AiProviderOptions` (local `dotnet user-secrets` in development, Secret Manager or env vars in production). Client overrides via headers, body, or query are rejected (`400`).
  - **Google OIDC only** (PKCE, `iss` + `sub` identity, `email_verified == true`), invite-only beta, `HttpOnly`/`Secure`/`SameSite=Lax` cookie, `SessionVersion` revocation, and self-service account/data deletion.
  - **Admin panel** (first admin via server config `Auth:InitialAdminEmail`): users, invites, usage/estimated spend, limits, immediate blocking, global AI pause, and immutable audit log — without exposing API keys or user study content.
  - **Atomic quotas & limits:** per-IP, per-user, concurrency, and global daily spend cap (`429` with `Retry-After` / `retryAt`, `503` when paused).
  - **Web hardening:** CSRF double-submit, strict CSP, HTTPS/HSTS, owner isolation, `64 KB` payload cap, and zero secret/token logging.

---

## Specifications (`/specs`)

- [`specs/00-architecture-and-conventions.md`](specs/00-architecture-and-conventions.md) — Language policy, stack, out-of-scope items, server-only AI, auth & security baseline, and SDD guardrails.
- [`specs/01-domain-rules.md`](specs/01-domain-rules.md) — Ubiquitous language, entities, BKT math, mastery-to-SM-2 mapping, Mastery criterion, Today queue, and atomic quota rules.
- [`specs/02-mvp-slices.md`](specs/02-mvp-slices.md) — Cross-cutting API policies, 24 backend vertical slices, Angular screens, legacy cleanup, and acceptance criteria.

---

## Local Development

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js 22+](https://nodejs.org/) and `npm`

### Configuration
Copy the variable names documented in [`.env.example`](.env.example). For local .NET development, store secrets using **User Secrets** (never commit secrets):

```bash
cd backend/src/CadenceStudy.Api
dotnet user-secrets init
dotnet user-secrets set "AiProvider:ApiKey" "<your-key>"
dotnet user-secrets set "Auth:Google:ClientId" "<your-client-id>"
dotnet user-secrets set "Auth:Google:ClientSecret" "<your-client-secret>"
dotnet user-secrets set "Auth:InitialAdminEmail" "<your-email>"
```

### Run Backend & Frontend
```bash
# Backend (.NET 10)
cd backend/src/CadenceStudy.Api
dotnet run

# Frontend (Angular)
cd frontend/cadence-study-web
npm ci
npm start
```

### Run Tests & Dependency Audits
```bash
# Backend
cd backend
dotnet test
dotnet list package --vulnerable --include-transitive

# Frontend
cd frontend/cadence-study-web
npm test -- --watch=false
npm audit --omit=dev --audit-level=high
```

---

## Security & License

- To report a security vulnerability privately, see [`SECURITY.md`](SECURITY.md).
- Licensed under the **MIT License** — see [`LICENSE`](LICENSE).