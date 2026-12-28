# 00 - Architecture & Conventions: CadenceStudy

## 1. Project Overview
**CadenceStudy** is an invite-only, authenticated full-stack study planner that combines server-managed AI generation (editable prerequisite-ordered study plans, on-demand validated and sanitized lessons, and lesson-grounded quizzes) with deterministic Bayesian Knowledge Tracing (BKT) and Classic SM-2 spaced-repetition scheduling.

### Out of Scope (MVP)
- Manual user registration / signup and passwords
- Email confirmation workflows (Google OIDC verified email is required instead)
- Disposable or temporary email domain blocking
- Payments, subscriptions, or billing
- PDF uploads or document ingestion
- Initial diagnostic assessments
- Exam-date calendars and deadline clamping
- Client-supplied AI credentials / Bring-Your-Own-Key (BYOK) settings
- Anonymous or guest usage, including client-generated anonymous IDs

## 2. Language Policy
- **100% English** across all code, file names, folder names, API routes, database tables/columns, UI copy, comments, commit messages, and documentation.
- Portuguese is strictly forbidden in the codebase.
- **Exception for AI-generated study content:** Generated study plan concept titles/descriptions, on-demand lessons, and quizzes must match the language of the learner's input (`Subject` / `Goal`).

## 3. Tech Stack & Dependency Policy
Stick to official Microsoft and Angular packages. Third-party libraries are only allowed when explicitly approved in a spec.

### Backend (`/backend`)
- **Framework:** ASP.NET Core Web API (.NET 10, Minimal APIs)
- **API Documentation:** Built-in OpenAPI + **Scalar** (`Scalar.AspNetCore`) — enabled **only in `Development`**
- **Database:** SQLite via Entity Framework Core (`Microsoft.EntityFrameworkCore.Sqlite`), managed with **EF Core Migrations** (replacing `EnsureCreated()` so beta user data is preserved across schema updates) and configured with WAL mode and busy timeout for safe atomic server-side counters and transactions
- **Authentication & Web Security:** Official Microsoft packages — `Microsoft.AspNetCore.Authentication.OpenIdConnect` (Google OIDC), built-in Cookie Authentication, built-in Antiforgery (`IAntiforgery`), and built-in Rate Limiting (`Microsoft.AspNetCore.RateLimiting`)
- **Testing:** xUnit (`CadenceStudy.Tests`)
- **HTTP & AI Calls:** Native `HttpClient` (`IHttpClientFactory`) — no third-party AI SDKs
- **Time Abstraction:** Always use .NET's built-in `TimeProvider` instead of `DateTime.UtcNow` or `DateOnly.FromDateTime(DateTime.Now)` directly

### Frontend (`/frontend/cadence-study-web`)
- **Framework:** Angular (Standalone Components, Signals, modern control flow `@if`, `@for`)
- **Styling:** Plain SCSS (no third-party UI component libraries for the MVP)
- **HTTP:** Angular `HttpClient` with `withCredentials: true` and XSRF/CSRF configuration (`X-XSRF-TOKEN`)
- **Testing:** Vitest

## 4. Architecture & Folder Structure
- **Backend:** Vertical Slice Architecture (Modular Folder Style): `Features/<Domain>/<UseCase>/<UseCase>{Endpoint|Handler|Validator|Contracts}.cs`, plus `Domain/` (`Entities/`, `Learning/`, `Providers/`, `Scheduling/`) and `Infrastructure/` (`Ai/`, `Auth/`, `Limits/`, `Persistence/`, `Security/`).
- **Frontend:** Feature-based with classic explicit suffixes: `core/` (`auth/`, `http/`, `models/`), `features/` (`auth/`, `today/`, `study-plans/`, `study-session/`, `account/`, `admin/`), and `shared/`.

## 5. Server-Only AI Provider & Secret Management
- The AI API key belongs exclusively to the application owner, exists **only on the server**, and is read via `AiProviderOptions` (`ApiKey`, `BaseUrl`, `Model`, per-operation `MaxOutputTokens` caps defaulting to Plan `1500` / Lesson `2500` / Quiz `1500`, and input/output token USD pricing rates used for spend accounting).
- **Development:** Stored in local .NET Secret Manager (`dotnet user-secrets`), **never** committed in `appsettings.json` or any versioned file.
- **Production:** Provided via a cloud Secret Manager or server environment variables.
- `BaseUrl` (HTTPS required) and `Model` are configured exclusively on the server.
- The backend **must never accept** an API key, `BaseUrl`, or `Model` from the client via headers (`X-Ai-Api-Key`, `X-Ai-Base-Url`, `X-Ai-Model`), request body, or query string. Requests sending forbidden AI override headers or query parameters are rejected with `400 Bad Request` `ProblemDetails` (without logging their values).
- In Production, missing server AI configuration fails closed (`503 Service Unavailable`); never silently fall back to fake or mock data in Production. Deterministic test doubles (`FakeAiStudyProvider` / `MockAiStudyProvider`) are restricted to automated tests or explicit server-side Development test configuration.
- Remove the frontend **AI Settings** modal (`AiSettingsModalComponent`), `AiConfigService`, `aiHeadersInterceptor`, and all client-side key/provider UI and code. On application startup, the frontend must explicitly purge any legacy key saved in `localStorage` under `cadence_study_ai_config`.

## 6. Authentication, Authorization & Security Baseline
- **Same-Origin BFF Topology:** Serve the Angular SPA and `/api/*` under the **same origin** (reverse proxy in Production; Angular HTTPS dev server with `proxy.conf.json` targeting the HTTPS backend in Development) so `HttpOnly`, `Secure`, `SameSite=Lax` session cookies and Angular's `XSRF-TOKEN` double-submit CSRF cookie work cleanly without cross-site cookie issues.
- **Google OpenID Connect Only:** Authorization Code Flow + PKCE, `state`, `nonce`, and strict OIDC token validation (`iss`, `aud`, signature, and expiration). Optional `returnUrl` on login initiation is validated against a strict local relative-path allowlist (must start with `/` and never `//` or `/\`) to prevent Open Redirect attacks; defaults to `/today`.
- **Stable Identity & Email Updates:** Identify accounts strictly by `(OidcIssuer, OidcSubject)` (`iss` + `sub`), **never** by email. Require `email_verified == true`. When a returning `(OidcIssuer, OidcSubject)` user signs in with a changed verified Google email, update `User.Email` automatically without requiring a new `BetaInvite`.
- **Invite-Only Beta:** Only emails approved by an administrator (`BetaInvite`) or matching the server-configured bootstrap admin (`Auth:InitialAdminEmail`) may sign in and provision an account. Uninvited users are rejected without creating a `User` or session.
- **Session Cookie & Expiration:** Encrypted `HttpOnly`, `Secure`, `SameSite=Lax` cookie with server-configurable defaults of `8 hours` sliding expiration and `7 days` absolute maximum lifetime, plus server-side logout (`SessionVersion` invalidation).
- **No Anonymous Access:** Remove any anonymous ID or guest access. Every study and AI operation requires an authenticated, non-blocked user.
- **Authenticated Request Check Precedence & Immediate Blocking:** On every authenticated request, validate persisted `User` state in this exact order:
  1. `User` not found -> clear session cookie and return `401 Unauthorized`.
  2. `User.SessionVersion != cookieSessionVersion` -> clear session cookie and return `401 Unauthorized`.
  3. `User.IsBlocked == true` -> deny immediately with `403 Forbidden` (`ProblemDetails` with `code: "account_blocked"`) on all study, AI, and admin routes, **except** explicitly permitting `POST /api/auth/logout` and `DELETE /api/account` (with valid session + CSRF) so a blocked user can still sign out or delete their own account and data.
  4. Role check on `/api/admin/**` -> return `403 Forbidden` if `User.Role != Admin`.
- **Canonical Calendar Boundary:** All daily boundaries ("Today" queue, `AttemptDate` for 2-day mastery, per-user daily quotas, and global daily spend cap) use server UTC `DateOnly` from `TimeProvider.GetUtcNow()`. Client timezone offsets are never trusted.
- **Server-Configured First Admin:** Bootstrap admin is defined exclusively by server configuration (`Auth:InitialAdminEmail`), never from the frontend. All `/api/admin/**` routes enforce server-verified `Admin` role (`401 Unauthorized` if unauthenticated, `403 Forbidden` if non-admin).
- **Admin Privacy & Auditability:** Admin endpoints and UI never expose `AiProviderOptions.ApiKey` or any user's study content (plans, concepts, lessons, quizzes, prompts, or responses). Every mutating admin action writes an immutable `AdminAuditLog` entry.
- **Tenant/Owner Isolation:** Every study query and mutation filters by authenticated `UserId` server-side; accessing another user's resource ID returns `404 Not Found`.
- **Web Hardening:**
  - **HTTPS:** Enforced with HSTS in Production, HTTPS redirection, `CookieSecurePolicy.Always`, and trusted-proxy `ForwardedHeaders`.
  - **Payload Size Bound:** Enforce a default `64 KB` maximum HTTP request body size across API endpoints.
  - **CSRF:** Antiforgery double-submit token (`XSRF-TOKEN` cookie + `X-XSRF-TOKEN` header) required on all mutating endpoints (`POST`, `PUT`, `PATCH`, `DELETE`), paired with `Origin`/`Referer` verification and strict CORS (`WithOrigins(...)` + `AllowCredentials()`, no wildcard origins, no `X-Ai-*` headers).
  - **CSP & Headers:** Strict `Content-Security-Policy` (`default-src 'self'`, `script-src 'self'`, `object-src 'none'`, `base-uri 'self'`, `frame-ancestors 'none'`, `form-action 'self' https://accounts.google.com`, explicit `connect-src`, no `'unsafe-eval'`), `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, and `Referrer-Policy: strict-origin-when-cross-origin`.
  - **Specific Endpoints:** Narrow, explicitly typed Vertical Slice endpoints only (no generic CRUD; OpenAPI/Scalar disabled in Production).
  - **AI Content Safety:** Validate and sanitize all AI outputs on the server before persistence; Angular renders study content via safe interpolation (never raw `[innerHTML]`).
- **Zero Secret/Token Logging:** Never log AI API keys, OIDC `id_token`/`access_token`/`refresh_token`, OAuth codes, `Authorization` headers, cookies, CSRF tokens, or rejected client `X-Ai-*` values.

## 7. AI Agent Guardrails (SDD Rules)
1. **Spec First:** Never implement a feature, endpoint, or out-of-scope item not defined in `/specs`.
2. **Pure Domain:** Business rules (BKT, SM-2, mastery evaluation, prerequisite DAG validation, Today queue selection) must never depend on EF Core, HTTP, or `DateTime.Now`.
3. **No Magic:** Avoid MediatR or AutoMapper; use direct handler injection and explicit mapping.
4. **Error Handling:** Return standard RFC 7807 `ProblemDetails` (plus `Retry-After` header and retry metadata on `429`).
5. **Fail Closed & Server Authority:** Default-deny authorization; identity, roles, blocking, AI configuration, quiz grading, BKT/SM-2 updates, and quota accounting are strictly server-authoritative.
