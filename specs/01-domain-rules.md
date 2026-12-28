# 01 - Domain Rules & Ubiquitous Language: CadenceStudy

## 1. Ubiquitous Language (Core Entities & Value Objects)

### `User` (Entity)
- `Id` (`Guid`)
- `OidcIssuer` (`string`, required, max 255), `OidcSubject` (`string`, required, max 255) — unique composite identity `(OidcIssuer, OidcSubject)`
- `Email` (`string`, required, normalized lowercase, max 320), `EmailVerified` (`bool`, must be `true`)
- `DisplayName` (`string`, required, max 150)
- `Role` (`UserRole`: `Learner` | `Admin`, default `Learner`)
- `IsBlocked` (`bool`, default `false`), `BlockedAt` (`DateTimeOffset?`), `BlockedReason` (`string?`, max 300)
- `SessionVersion` (`int`, default `1`) — incremented on logout and role changes (NOT on block, so a blocked user receives `403 Forbidden` on study/AI/admin routes while remaining able to call `POST /api/auth/logout` and `DELETE /api/account`)
- Optional per-user limit overrides: `CustomDailyTokenLimit` (`int?`), `CustomDailyAiRequestLimit` (`int?`), `CustomMaxConcurrentAiCalls` (`int?`)
- `CreatedAt` (`DateTimeOffset`), `LastLoginAt` (`DateTimeOffset`)

### `BetaInvite` (Entity)
- `Id` (`Guid`)
- `NormalizedEmail` (`string`, required, max 320, unique among active `Pending`/`Accepted` invites)
- `Status` (`InviteStatus`: `Pending` | `Accepted` | `Revoked`)
- `InvitedByUserId` (`Guid?`), `AcceptedByUserId` (`Guid?`)
- `CreatedAt` (`DateTimeOffset`), `AcceptedAt` (`DateTimeOffset?`), `RevokedAt` (`DateTimeOffset?`)

### `StudyPlan` (Aggregate Root — User-Owned)
- `Id` (`Guid`), `UserId` (`Guid`, required, cascade delete)
- `Title` (`string`, required, max 120), `Subject` (`string`, required, max 200), `Goal` (`string`, required, max 500)
- `DailyMinutes` (`int`, range `10..240`, default `30`)
- `CreatedAt` (`DateTimeOffset`), `UpdatedAt` (`DateTimeOffset`)
- `Concepts` (`List<StudyConcept>`)

### `StudyConcept` (Entity)
- `Id` (`Guid`), `StudyPlanId` (`Guid`, required, cascade delete)
- `Title` (`string`, required, max 150), `Description` (`string`, required, max 500)
- `OrderIndex` (`int`, 1-based topological order)
- `EstimatedMinutes` (`int`, range `5..60`, default `15`)
- `Prerequisites` (`List<ConceptPrerequisite>` join edges `(ConceptId, PrerequisiteConceptId)` within the same plan)
- **BKT state:** `MasteryProbability` (`double`, range `0.0..1.0`, default from `BktOptions.InitialMastery = 0.50`), `IsMastered` (`bool`, default `false`), `MasteredAt` (`DateTimeOffset?`)
- **SM-2 state:** `Repetitions` (`int`, default `0`), `IntervalDays` (`int`, default `0`), `EaseFactor` (`double`, default `2.5`, min `1.3`), `NextReviewDate` (`DateOnly?`, `null` while unstudied so new content stays cleanly separated from due reviews), `LastReviewedAt` (`DateTimeOffset?`)

### `ConceptLesson` (Entity — 1:1 with `StudyConcept`, Persisted On Demand)
- `Id` (`Guid`), `StudyConceptId` (`Guid`, unique FK, cascade delete)
- `Version` (`int`, default `1`, incremented when a learner explicitly regenerates a lesson in place, preserving `ConceptLesson.Id` and historical `QuizAttempt` records)
- `Explanation` (`string`, required, max 4000)
- `Example` (`string`, required, max 2500)
- `CommonMistakes` (`IReadOnlyList<string>`, 2..5 items, max 2000 total)
- `Summary` (`string`, required, max 1000)
- `ModelUsed` (`string`, required, max 100), `GeneratedAt` (`DateTimeOffset`)
- All fields are validated and sanitized plain text.

### `QuizQuestion` (Entity — Lesson-Grounded, Persisted)
- `Id` (`Guid`), `StudyConceptId` (`Guid`, cascade delete), `ConceptLessonId` (`Guid`, cascade delete)
- `LessonVersion` (`int`, required — records which `ConceptLesson.Version` generated the question so older questions are excluded after lesson regeneration without deleting historical attempts)
- `QuestionText` (`string`, required, max 500), `QuestionHash` (`string`, SHA-256 hex of normalized `QuestionText`)
- `Options` (`IReadOnlyList<string>`, exactly 4 distinct non-empty strings, max 300 each)
- `CorrectOptionIndex` (`int`, `0..3`, server-only until answered)
- `Explanation` (`string`, required, max 1000)
- `RelatedSection` (`LessonSection`: `Explanation` | `Example` | `CommonMistakes` | `Summary`)
- `RelatedExcerpt` (`string`, required, max 600, grounded in the saved `ConceptLesson`)
- `IsContested` (`bool`, default `false`), `CreatedAt` (`DateTimeOffset`)

### `QuizSession` (Entity — Persisted Session Lifecycle & Anti-Replay)
- `Id` (`Guid`), `UserId` (`Guid`, required, cascade delete), `StudyConceptId` (`Guid`, required, cascade delete), `ConceptLessonId` (`Guid`, required, cascade delete)
- `LessonVersion` (`int`, required)
- `Status` (`QuizSessionStatus`: `InProgress` | `Completed`, default `InProgress`)
- `Questions` (`List<QuizSessionQuestion>` join edges `(QuizSessionId, QuizQuestionId, OrderIndex)`)
- `CreatedAt` (`DateTimeOffset`), `CompletedAt` (`DateTimeOffset?`)

### `QuizAttempt` (Entity — Immutable Question-Level Trail)
- `Id` (`Guid`), `UserId` (`Guid`, cascade delete), `StudyConceptId` (`Guid`, cascade delete), `QuizQuestionId` (`Guid`, cascade delete)
- `QuizSessionId` (`Guid`, FK to `QuizSession`, cascade delete), `QuestionHash` (`string`), `SelectedOptionIndex` (`int?`, `0..3`)
- Unique constraint on `(QuizSessionId, QuizQuestionId)` — each question in a session can be answered or contested at most once
- `Outcome` (`QuizAttemptOutcome`: `Correct` | `Incorrect` | `DontKnow` | `Contested`)
- `ContestedReason` (`string?`, max 500)
- `PreviousMastery` (`double`), `NewMastery` (`double`)
- `AttemptDate` (`DateOnly`, UTC date from `TimeProvider`), `AttemptedAt` (`DateTimeOffset`)

### `ReviewLog` (Entity — Immutable Scheduling Audit Trail)
- `Id` (`Guid`), `UserId` (`Guid`, cascade delete), `StudyConceptId` (`Guid`, cascade delete), `QuizSessionId` (`Guid`)
- `MasteryProbability` (`double`), `DerivedQualityScore` (`int`, `0..5`), `IsMasteredAfter` (`bool`)
- `PreviousIntervalDays` (`int`), `NewIntervalDays` (`int`), `PreviousEaseFactor` (`double`), `NewEaseFactor` (`double`)
- `NextReviewDate` (`DateOnly`), `ReviewedAt` (`DateTimeOffset`)

### `AiUsageLog` (Entity — Spend & Quota Ledger, No Study Content)
- `Id` (`Guid`), `UserId` (`Guid?`, `SetNull` on account deletion)
- `Operation` (`AiOperationType`: `GeneratePlan` | `GenerateLesson` | `GenerateQuiz`)
- `Model` (`string`, required, max 100)
- `InputTokens` (`int`), `OutputTokens` (`int`), `EstimatedCostUsd` (`decimal`)
- `Status` (`AiCallStatus`: `Reserved` | `Completed` | `Failed` | `Rejected`)
- `UtcDate` (`DateOnly`), `CreatedAt` (`DateTimeOffset`), `CompletedAt` (`DateTimeOffset?`)

### `SystemSettings` (Singleton Entity, `Id = 1`)
Initial seed defaults (all editable via `PUT /api/admin/limits`):
- `IsAiGenerationPaused` (`bool`, default `false`), `AiPauseReason` (`string?`, max 300)
- `GlobalDailySpendCapUsd` (`decimal`, default `5.00m`)
- `DefaultUserDailyTokenLimit` (`int`, default `50_000`), `DefaultUserDailyAiRequestLimit` (`int`, default `40`)
- `DefaultUserMaxConcurrentAiCalls` (`int`, default `1`), `GlobalMaxConcurrentAiCalls` (`int`, default `10`)
- `IpRequestsPerMinuteLimit` (`int`, default `60`), `UserRequestsPerMinuteLimit` (`int`, default `30`), `UserQuizAttemptsPerMinuteLimit` (`int`, default `20`)
- `UpdatedAt` (`DateTimeOffset`), `UpdatedByUserId` (`Guid?`, `SetNull`)

### `AdminAuditLog` (Entity — Immutable Administrative Trail)
- `Id` (`Guid`), `AdminUserId` (`Guid?`, `SetNull`)
- `Action` (`string`, required, max 80): `InviteCreated`, `InviteRevoked`, `UserBlocked`, `UserUnblocked`, `UserLimitsUpdated`, `GlobalLimitsUpdated`, `AiGenerationPaused`, `AiGenerationResumed`
- `TargetType` (`string`, required, max 50), `TargetId` (`string`, required, max 100)
- `DetailsJson` (`string`, required, max 2000, non-sensitive metadata only)
- `CreatedAt` (`DateTimeOffset`)

### AI Draft Value Objects
- `GeneratedConceptDraft(string Title, string Description, int EstimatedMinutes, IReadOnlyList<int> PrerequisiteIndices)`
- `GeneratedLessonDraft(string Explanation, string Example, IReadOnlyList<string> CommonMistakes, string Summary)`
- `GeneratedQuizQuestionDraft(string QuestionText, IReadOnlyList<string> Options, int CorrectOptionIndex, string Explanation, LessonSection RelatedSection, string RelatedExcerpt)`
- `AiGenerationResult<T>(T Data, int InputTokens, int OutputTokens, string Model)`

## 2. Business Rules

### Rule 1: Editable Study Plan & Prerequisite DAG (`PrerequisiteGraphValidator`)
- Each user may hold at most `20` active `StudyPlan`s.
- A plan contains `1..20` concepts.
- Every prerequisite edge must reference another concept inside the same `StudyPlan`, with no self-loops and no cycles (strictly acyclic DAG).
- 1-based `OrderIndex` must satisfy `Prerequisite.OrderIndex < Concept.OrderIndex` for every edge.
- Removing a concept that is still referenced as a prerequisite by a retained concept in the same edit payload fails with `400 ValidationProblem`.
- Editing a plan (renaming, adding, removing, reordering, or editing prerequisite links) preserves existing BKT/SM-2 state, saved `ConceptLesson` records, and `QuizAttempt`/`ReviewLog` history on retained concepts, even when `Title` or `Description` is updated. Learners may optionally trigger explicit lesson regeneration (subject to AI limits).

### Rule 2: Bayesian Knowledge Tracing — BKT (`BktMasteryCalculator`)
Configurable server-side `BktOptions` with defaults:
- `InitialMastery` $P(L_0) = 0.50$
- `GuessProbability` $P(G) = 0.25$
- `SlipProbability` $P(S) = 0.10$
- `TransitProbability` $P(T) = 0.10$

Parameter invariants: `0 < L0 < 1`, `0 <= G < 0.5`, `0 <= S < 0.5`, `G + S < 1`, `0 <= T <= 1`.

Given current mastery $L$:
1. **Posterior update:**
   - On `Correct`: $L_{post} = \frac{L \cdot (1 - S)}{L \cdot (1 - S) + (1 - L) \cdot G}$
   - On `Incorrect` or `DontKnow`: $L_{post} = \frac{L \cdot S}{L \cdot S + (1 - L) \cdot (1 - G)}$
2. **Learning transition:** $L' = L_{post} + (1 - L_{post}) \cdot T$
3. Clamp $L'$ to `[0.0, 1.0]` and round to 4 decimal places (`Math.Round(value, 4, MidpointRounding.AwayFromZero)`).
4. On `Contested`: no-op ($L' = L$).

### Rule 3: Mastery-to-SM-2 Mapping & Classic SM-2 Scheduling (`Sm2Scheduler`)
Derive SM-2 `QualityScore` `q` (`0..5`) solely from the concept's server-computed `MasteryProbability`:
- `>= 0.95` -> `5`
- `>= 0.80` -> `4`
- `>= 0.60` -> `3`
- `>= 0.40` -> `2`
- `>= 0.20` -> `1`
- `< 0.20` -> `0`

Classic SM-2 calculation:
1. Ease Factor: `EF' = EF + (0.1 - (5 - q) * (0.08 + (5 - q) * 0.02))`. Floor at `1.3`. Round to 2 decimal places (`Math.Round(ef, 2, MidpointRounding.AwayFromZero)`).
2. Interval & Repetitions:
   - If `q < 3`: `Repetitions = 0`, `IntervalDays = 1`.
   - If `q >= 3`:
     - `Repetitions == 0` -> `IntervalDays = 1`
     - `Repetitions == 1` -> `IntervalDays = 6`
     - `Repetitions >= 2` -> `IntervalDays = (int)Math.Round(PreviousIntervalDays * EF', MidpointRounding.AwayFromZero)`
     - `Repetitions = PreviousRepetitions + 1`
3. `NextReviewDate = today.AddDays(IntervalDays)` with **no deadline clamping**.
4. Runs at quiz session completion only when at least 1 non-contested answer exists in the session.

### Rule 4: Concept Mastery Criterion — "Mastered" (`MasteryEvaluator`)
A concept is **Mastered** (`IsMastered == true`) if and only if:
1. `MasteryProbability >= 0.95`, **AND**
2. Among non-contested `Correct` `QuizAttempt` records for that concept, there exist at least two attempts `a1`, `a2` with `a1.AttemptDate != a2.AttemptDate` **AND** `a1.QuestionHash != a2.QuestionHash`.

Re-evaluate on every non-contested quiz update; `IsMastered` reverts to `false` if `MasteryProbability` later drops below `0.95`.

### Rule 5: Quiz Session Integrity, Outcomes, Related Excerpt & Contested Protection
- The server grades all quiz answers (`CorrectOptionIndex` is never sent before answering).
- Submitting an answer requires an `InProgress` `QuizSession` owned by the authenticated user that contains the target `QuizQuestionId`. Attempting to answer or contest the same `(QuizSessionId, QuizQuestionId)` more than once returns `409 Conflict` (anti-replay).
- `Correct`: updates BKT as correct observation and returns confirmation plus `Explanation`.
- `Incorrect` and `DontKnow`: update BKT as incorrect observations and return `CorrectOptionIndex`, `Explanation`, `RelatedSection`, and `RelatedExcerpt` grounded in the saved `ConceptLesson`.
- `Contested` ("Question has an error"): flags `QuizQuestion.IsContested = true`, records the immutable `QuizAttempt` with optional `ContestedReason`, and **never** alters BKT mastery, SM-2 scheduling, or mastery day/question evidence.
- Completing a session (`/complete`) requires **100% of the session's questions** to have a recorded `QuizAttempt` (`Correct`, `Incorrect`, `DontKnow`, or `Contested`); otherwise returns `400 ValidationProblem`. Calling `/complete` on an already `Completed` session returns `409 Conflict`. If every question in the session is `Contested`, mark `QuizSession.Status = Completed` without modifying BKT mastery, SM-2 schedule, or writing a `ReviewLog`.
- **`RelatedExcerpt` Grounding Rule:** Validate `RelatedSection` against `LessonSection`. Verify whether `RelatedExcerpt` (whitespace-normalized, case-insensitive) is a literal substring of the saved `ConceptLesson`'s `RelatedSection` (for `CommonMistakes`, any single item or the joined list). If the AI paraphrased or omitted it, deterministically fall back on the server to extracting the leading excerpt (up to 400 characters, trimmed cleanly at a word or sentence boundary) from that validated `RelatedSection` of the saved `ConceptLesson`.

### Rule 6: "Today" Queue Prioritization (`TodayQueueSelector`)
`today` is always the canonical server UTC `DateOnly` from `TimeProvider.GetUtcNow()`. Given concepts, `DailyMinutes`, and `today`, without mutating any entity:
1. **Pending Reviews first:** Concepts with `NextReviewDate != null && NextReviewDate <= today` (including `IsMastered == true` concepts whose SM-2 maintenance review is due), sorted by `MasteryProbability` ASC, `NextReviewDate` ASC, `EaseFactor` ASC, `OrderIndex` ASC. Estimated review duration is `Math.Max(5, (int)Math.Ceiling(EstimatedMinutes * 0.5))`.
2. **New Content second:** Unstudied concepts (`NextReviewDate == null`) whose prerequisites have all been studied (`LastReviewedAt != null`) **AND** have reached `MasteryProbability >= 0.60` (equivalent to derived SM-2 quality `>= 3`; concepts with no prerequisites are immediately unlocked), sorted by `OrderIndex` ASC, using `EstimatedMinutes`.
3. Fill the `DailyMinutes` budget with pending reviews first, then unlocked new concepts (always including at least 1 highest-priority eligible item when the eligible list is non-empty).
4. **Multi-Plan Consolidation:** When evaluating "Today" without a `planId` filter across multiple active plans, run `TodayQueueSelector` independently per plan using each plan's own `DailyMinutes`, then consolidate all selected `DueReviews` first (sorted globally by the review tie-breakers above) followed by all selected `NewConcepts` (sorted by plan creation date ASC, then `OrderIndex` ASC).
5. Return `DueReviews`, `NewConcepts`, `TotalDueReviewsCount`, `DeferredReviewsCount`, `EstimatedTotalMinutes`, and `RemainingDailyMinutes`.

### Rule 7: On-Demand AI Generation, Validation & Sanitization (`IAiStudyProvider`)
- `GeneratePlanAsync(string subject, string goal, int dailyMinutes, CancellationToken ct)` -> `Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>>`
- `GenerateLessonAsync(string subject, string goal, string conceptTitle, string conceptDescription, CancellationToken ct)` -> `Task<AiGenerationResult<GeneratedLessonDraft>>`
- `GenerateQuizAsync(string conceptTitle, ConceptLesson lesson, int questionCount, IReadOnlyCollection<string> excludedQuestionHashes, CancellationToken ct)` -> `Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>>`

Rules:
- AI-generated study content (plans, lessons, and quizzes) is produced in the same language as the learner's input (`Subject` / `Goal`).
- Lessons are generated lazily on demand, strictly schema-validated (all 4 required sections: `Explanation`, `Example`, `CommonMistakes`, `Summary`), sanitized server-side (HTML/script tags and unsafe control characters stripped), and persisted so subsequent loads reuse them without calling AI.
- Explicit lesson regeneration (`regenerate: true`) updates the existing `ConceptLesson` row in place, increments `ConceptLesson.Version`, and preserves historical `QuizAttempt` and `ReviewLog` records while ensuring subsequent quizzes are generated against the new `LessonVersion`.
- Quiz questions must be grounded in the saved `ConceptLesson` (including validated `RelatedSection` and grounded `RelatedExcerpt` per Rule 5) and exclude previously answered, contested, or outdated-`LessonVersion` `QuestionHash` values whenever possible.
- Every AI output is bounded to field length limits before persistence.

### Rule 8: Atomic Quotas, Rate Limits, Concurrency & Global Daily Spend Cap
- Enforce the `64 KB` max HTTP request body size, input field length limits, per-IP requests/minute, per-user requests/minute, `UserQuizAttemptsPerMinuteLimit`, per-user daily token/request limits (respecting per-user overrides on `User`), per-user and global max concurrent AI calls, and `GlobalDailySpendCapUsd`.
- Before dispatching any AI call, execute an **atomic server-side reserve-then-reconcile** transaction (SQLite WAL + `BEGIN IMMEDIATE` / conditional update) reserving estimated tokens/cost and a concurrency slot; reconcile actual tokens and estimated USD cost on completion, or release slot and adjust on failure.
- **Conservative Token Estimation Fallback:** If the upstream AI provider omits `usage` token counts, estimate `Math.Ceiling(charCount / 4.0)` for prompt and completion tokens.
- **Stale Reservation TTL:** `Reserved` `AiUsageLog` leases automatically expire after `2 minutes` (exceeding the `60s` `HttpClient` timeout) and are marked `Failed` / excluded from active concurrency and daily budget sums so process crashes never permanently leak slots or spend budget.
- If `SystemSettings.IsAiGenerationPaused == true`, reject immediately with `503 Service Unavailable`.
- If any rate limit, attempt limit, token quota, concurrency cap, or global daily spend cap would be exceeded, reject immediately with `429 Too Many Requests`, a `Retry-After` header (seconds >= 1), and `ProblemDetails` containing `retryAfterSeconds`, `retryAt` (UTC ISO-8601), and `limitType` (`ip_rate_limit`, `user_rate_limit`, `quiz_attempt_rate_limit`, `user_daily_tokens`, `user_daily_requests`, `user_concurrency_limit`, `global_concurrency_limit`, `global_daily_spend_cap`).

### Rule 9: Access Control, Invite Lifecycle, Immediate Blocking & Account Deletion
- Only verified Google accounts (`email_verified == true`) matching a `Pending`/`Accepted` `BetaInvite` or server-configured `Auth:InitialAdminEmail` may sign in; uninvited users are rejected without creating a `User` or session.
- Existing `(OidcIssuer, OidcSubject)` users whose verified Google email changed update `User.Email` on sign-in without requiring a new `BetaInvite`.
- Revoking a `BetaInvite` is permitted **only** for `Pending` invites; attempting to revoke an `Accepted` invite returns `409 Conflict` (active users are managed via block/unblock).
- An admin cannot block their own account (`409 Conflict`).
- Blocking a user (`IsBlocked = true`) takes effect on the very next HTTP request (`403 Forbidden` with `code: "account_blocked"` on all study, AI, and admin routes) while preserving `POST /api/auth/logout` and `DELETE /api/account` for the blocked user; blocked users cannot start a new OIDC session.
- Self-service account deletion (`DELETE /api/account`) atomically deletes the `User` and cascades all owned study data (`StudyPlan`, `StudyConcept`, `ConceptLesson`, `QuizQuestion`, `QuizSession`, `QuizAttempt`, `ReviewLog`), detaches (`UserId = null`) aggregate `AiUsageLog`, `AdminAuditLog`, and `SystemSettings.UpdatedByUserId` references without retaining PII or study content, and marks the user's `Accepted` `BetaInvite` as `Revoked` (clearing `AcceptedByUserId`) so re-entry requires a **new** admin invite (unless matching server-configured `Auth:InitialAdminEmail`).
