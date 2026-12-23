# 00 - Architecture & Conventions: CadenceStudy

## 1. Project Overview
**CadenceStudy** is a full-stack spaced-repetition study planner that combines AI-assisted topic/quiz generation with a deterministic SM-2 scheduling engine, deadline clamping, and daily review caps.

## 2. Language Policy
- **100% English** across all code, file names, folder names, API routes, database tables/columns, comments, commit messages, and documentation.
- Portuguese is strictly forbidden in the codebase.

## 3. Tech Stack & Dependency Policy
Stick to official Microsoft and Angular packages. Third-party libraries are only allowed when explicitly approved in a spec.

### Backend (`/backend`)
- **Framework:** ASP.NET Core Web API (.NET, Minimal APIs)
- **API Documentation:** Built-in OpenAPI + **Scalar** (`Scalar.AspNetCore`)
- **Database:** SQLite via Entity Framework Core (`Microsoft.EntityFrameworkCore.Sqlite`)
- **Testing:** xUnit (`CadenceStudy.Tests`)
- **HTTP & AI Calls:** Native `HttpClient` (`IHttpClientFactory`) — no third-party AI SDKs.
- **Time Abstraction:** Always use .NET's built-in `TimeProvider` instead of `DateTime.UtcNow` or `DateOnly.FromDateTime(DateTime.Now)` directly.

### Frontend (`/frontend/cadence-study-web`)
- **Framework:** Angular (Standalone Components, Signals, modern control flow `@if`, `@for`)
- **Styling:** Plain SCSS (no third-party UI component libraries for the MVP)
- **HTTP:** Angular `HttpClient`

## 4. Architecture & Folder Structure
- **Backend:** Vertical Slice Architecture (Modular Folder Style): `Features/<Domain>/<UseCase>/<UseCase>{Endpoint|Handler|Validator|Contracts}.cs`, plus `Domain/` and `Infrastructure/`.
- **Frontend:** Feature-based with classic explicit suffixes: `features/<domain>/<feature-name>/<feature-name>.{component|service|model|routes}.ts`.

## 5. AI Agent Guardrails (SDD Rules)
1. **Spec First:** Never implement a feature or endpoint not defined in `/specs`.
2. **Pure Domain:** Business rules must never depend on EF Core, HTTP, or `DateTime.Now`.
3. **No Magic:** Avoid MediatR or AutoMapper; use direct handler injection and explicit mapping.
4. **Error Handling:** Return standard RFC 7807 `ProblemDetails`.
