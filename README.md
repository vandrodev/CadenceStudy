# CadenceStudy

**English** | [Português (BR)](README.pt-BR.md)

![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet&logoColor=white)
![Angular](https://img.shields.io/badge/Angular-Signals-DD0031?logo=angular&logoColor=white)
![SQLite](https://img.shields.io/badge/SQLite-EF%20Core-003B57?logo=sqlite&logoColor=white)
![Scalar](https://img.shields.io/badge/OpenAPI-Scalar-1C1C1C)
![Tests](https://img.shields.io/badge/Tests-48%20passing-2EA44F)
![Workflow](https://img.shields.io/badge/Workflow-Spec--Driven%20Development-0969DA)

A full-stack spaced-repetition study planner built with **.NET 10 (Vertical Slice Architecture)**, **Angular (Signals)**, **SQLite**, **Scalar**, and **Spec-Driven Development (SDD)**.

> **No generic CRUD.** CadenceStudy is driven by deterministic SM-2 scheduling, Deadline Clamping, side-effect-free Daily Review Caps, and Bring-Your-Own-Key (BYOK) AI integration.

---

## System Architecture

```mermaid
flowchart LR
    SPA["Angular SPA<br/>(Signals + BYOK Interceptor)"]
    API["ASP.NET Core Minimal APIs<br/>(5 Vertical Slices)"]
    DOMAIN["Pure Domain<br/>(Sm2Scheduler, DailyQueueSelector)"]
    INFRA["Infrastructure<br/>(EF Core SQLite & RoutingAiStudyProvider)"]
    SQLITE[("SQLite Database")]
    ROUTER["RoutingAiStudyProvider"]
    OPENAI["OpenAiCompatibleStudyProvider<br/>(NVIDIA NIM / Groq / OpenAI)"]
    MOCK["MockAiStudyProvider<br/>(Demo Mode fallback)"]

    SPA --> API
    API --> DOMAIN
    API --> INFRA
    INFRA --> SQLITE
    INFRA --> ROUTER
    ROUTER -- "X-Ai-Api-Key present" --> OPENAI
    ROUTER -- "No API key" --> MOCK
```

---

## Review & Scheduling Flow

```mermaid
sequenceDiagram
    actor Learner
    participant UI as ReviewSessionComponent
    participant API as POST /api/study-topics/{id}/reviews
    participant Handler as SubmitReviewHandler
    participant Scheduler as Sm2Scheduler
    participant DB as AppDbContext.SaveChangesAsync()

    Learner->>UI: Submit quality score (0–5)
    UI->>API: HTTP POST { qualityScore }
    API->>Handler: Handle(topicId, request)
    Handler->>Scheduler: Calculate(topic, qualityScore, today, targetDeadline)
    Note over Scheduler: Classic SM-2 + Deadline Clamping<br/>(Maintenance Mode if today >= TargetDeadline)
    Scheduler-->>Handler: Updated schedule + clamp flag
    Handler->>DB: Atomic transaction:<br/>update StudyTopic + append immutable ReviewLog
    DB-->>Handler: Committed
    Handler-->>API: Review response payload
    API-->>UI: 200 OK (updated interval, EF, next review date)
```

---

## Core Domain Rules

All scheduling logic lives in pure, framework-free C# classes under `backend/src/CadenceStudy.Api/Domain/Scheduling/` and is strictly governed by `TimeProvider` for deterministic testing.

- **Classic SM-2 (0–5 scale):**
  - Ease Factor formula: `EF' = EF + (0.1 - (5 - q) * (0.08 + (5 - q) * 0.02))`.
  - Floored at **`1.3`** and rounded to 2 decimal places using `MidpointRounding.AwayFromZero`.
  - On **`q < 3`**: resets `Repetitions = 0` and `IntervalDays = 1`.
  - On **`q >= 3`**: `Repetitions == 0 → 1 day`, `Repetitions == 1 → 6 days`, `Repetitions >= 2 → round(PreviousIntervalDays * EF', AwayFromZero)`, incrementing `Repetitions`.

- **Deadline Clamping:**
  - Prevents `NextReviewDate` from overshooting `TargetDeadline` while preparing for an exam or goal (`today < TargetDeadline`).
  - If `today.AddDays(IntervalDays) > TargetDeadline`, clamps `NextReviewDate = TargetDeadline` and flags `WasClampedToDeadline = true`.
  - Automatically switches to **Maintenance Mode** once `today >= TargetDeadline` (no clamping applied).

- **Daily Review Cap:**
  - Side-effect-free `GET` prioritization (`GET /api/study-plans/{planId}/daily-queue`) that never mutates entity state.
  - Filters topics where `NextReviewDate <= today`, sorts deterministically by **`EaseFactor ASC` → `NextReviewDate ASC` → `OrderIndex ASC`**, and caps the returned queue at `DailyReviewCap`.
  - Returns both **`TotalDueCount`** and **`DeferredCount`** (`max(0, TotalDueCount - DailyReviewCap)`) so the UI can surface backlog pressure transparently.

---

## Architecture Decision Records (ADRs)

| ADR | Decision | Trade-off / Rationale |
| :--- | :--- | :--- |
| **ADR-01** | **Vertical Slice Architecture (Modular Folder Style)** without MediatR or AutoMapper | Keeps each use case (`Endpoint`, `Handler`, `Validator`, `Contracts`) co-located and easy to navigate. Direct handler injection and explicit mapping eliminate reflection/indirection overhead and "magic" debugging. |
| **ADR-02** | **Pure `Domain/` isolated from EF Core** (Fluent API in `Infrastructure/` + explicit join in `SubmitReviewHandler`) | Keeps domain rules pure, testable, and decoupled from persistence concerns. Avoids polluting entities with inverse navigation properties solely to satisfy ORM query patterns. |
| **ADR-03** | **Native `TimeProvider` abstraction** | Replaces direct `DateTime.UtcNow` / `DateOnly.FromDateTime(DateTime.Now)` calls across handlers and domain logic, enabling fast, deterministic unit and handler tests for SM-2, Deadline Clamping, and Daily Caps. |
| **ADR-04** | **BYOK (`X-Ai-*` headers) + `OpenAiCompatibleStudyProvider` via native `HttpClient` + `MockAiStudyProvider` fallback** | Zero third-party AI SDKs. Works immediately in Demo Mode without secrets, while letting users attach any OpenAI-compatible provider (NVIDIA NIM, Groq, OpenAI) per request without storing server-side keys. |
| **ADR-05** | **Spec-Driven Development (`/specs`)** guiding AI-assisted coding layer by layer | Establishes a single source of truth for conventions, domain invariants, and vertical slices before implementation, keeping AI-assisted changes focused, consistent, and reviewable. |
| **ADR-06** | **Official Microsoft/Angular stack + plain SCSS** | Zero third-party UI component libraries. Minimizes bundle size, dependency churn, and styling lock-in while showcasing clean modern Angular (standalone components, Signals, `@if`/`@for`). |

---

## Spec-Driven Development Workflow

Every layer of CadenceStudy is implemented directly from versioned specifications in `/specs`:

- [`specs/00-architecture-and-conventions.md`](specs/00-architecture-and-conventions.md) — Language policy, official tech stack, folder conventions, and SDD guardrails.
- [`specs/01-domain-rules.md`](specs/01-domain-rules.md) — Ubiquitous language, entity invariants, Classic SM-2 math, Deadline Clamping, and Daily Review Cap rules.
- [`specs/02-mvp-slices.md`](specs/02-mvp-slices.md) — BYOK headers, the 5 backend vertical slices, and the Angular frontend screens.

---

## Quick Start & Tests

### Backend (.NET 10)
```bash
cd backend/src/CadenceStudy.Api && dotnet run
```
- API: `http://localhost:5043`
- **Scalar UI (OpenAPI):** `http://localhost:5043/scalar/v1`

### Frontend (Angular)
```bash
cd frontend/cadence-study-web && npm install && npm start
```
- App: `http://localhost:4200`

### Tests
- **Backend (xUnit — 39 passing):**
  ```bash
  cd backend && dotnet test
  ```
- **Frontend (Vitest — 9 passing):**
  ```bash
  cd frontend/cadence-study-web && npm test -- --watch=false
  ```

> **BYOK Note:** CadenceStudy works out of the box in **Demo / Mock Mode** with zero configuration (`MockAiStudyProvider`). Optionally open **AI Settings** in the top bar to plug in a free **NVIDIA NIM**, **Groq**, or **OpenAI** API key — headers are attached client-side by the BYOK interceptor and never persisted on the server.