# 01 - Domain Rules & Ubiquitous Language: CadenceStudy

## 1. Ubiquitous Language (Core Entities & Value Objects)

### `StudyPlan` (Aggregate Root)
- `Id` (`Guid`), `Title` (`string`, required, max 120), `SubjectPrompt` (`string`, required, max 500)
- `TargetDeadline` (`DateOnly`, required, must be in the future on creation)
- `DailyReviewCap` (`int`, range `1..50`, default `10`)
- `CreatedAt` (`DateTimeOffset`), `Topics` (`List<StudyTopic>`)

### `StudyTopic` (Entity)
- `Id` (`Guid`), `StudyPlanId` (`Guid`), `Title` (`string`, required, max 150), `Summary` (`string`, required, max 1000), `OrderIndex` (`int`, 1-based)
- `Repetitions` (`int`, default `0`), `IntervalDays` (`int`, default `0`), `EaseFactor` (`double`, default `2.5`, min `1.3`)
- `NextReviewDate` (`DateOnly`, default: creation date), `LastReviewedAt` (`DateTimeOffset?`)

### `ReviewLog` (Entity — Immutable Audit Trail)
- `Id` (`Guid`), `StudyTopicId` (`Guid`), `QualityScore` (`int`, `0..5`), `ReviewedAt` (`DateTimeOffset`)
- `PreviousIntervalDays` (`int`), `NewIntervalDays` (`int`), `PreviousEaseFactor` (`double`), `NewEaseFactor` (`double`)

### `QuizQuestion` (Value Object)
- `Question` (`string`), `Options` (`IReadOnlyList<string>`, exactly 4), `CorrectOptionIndex` (`int`, `0..3`), `Explanation` (`string`)

### `GeneratedTopic` (Value Object)
- `Title` (`string`), `Summary` (`string`)

## 2. Business Rules

### Rule 1: Classic SM-2 Algorithm (Scale 0 to 5)
Given `QualityScore` q in 0..5:
1. Ease Factor: `EF' = EF + (0.1 - (5 - q) * (0.08 + (5 - q) * 0.02))`. Floor at `1.3`. Round to 2 decimal places (`Math.Round(ef, 2, MidpointRounding.AwayFromZero)`).
2. Interval & Repetitions:
   - If `q < 3`: `Repetitions = 0`, `IntervalDays = 1`.
   - If `q >= 3`:
     - `Repetitions == 0` -> `IntervalDays = 1`
     - `Repetitions == 1` -> `IntervalDays = 6`
     - `Repetitions >= 2` -> `IntervalDays = (int)Math.Round(PreviousIntervalDays * EF', MidpointRounding.AwayFromZero)`
     - `Repetitions = PreviousRepetitions + 1`

### Rule 2: Deadline Clamping (`TargetDeadline`)
- `rawNextDate = today.AddDays(IntervalDays)`.
- If `today < TargetDeadline` AND `rawNextDate > TargetDeadline`: clamp `NextReviewDate = TargetDeadline` (`WasClampedToDeadline = true`).
- If `today >= TargetDeadline` (Maintenance Mode): do not clamp (`NextReviewDate = rawNextDate`, `WasClampedToDeadline = false`).

### Rule 3: Daily Review Cap & Backlog Prioritization (`DailyReviewCap`)
Given a list of topics, `dailyReviewCap`, and `today`:
1. Filter `NextReviewDate <= today`.
2. Do NOT mutate any topic.
3. Sort by: `EaseFactor` ASC, then `NextReviewDate` ASC, then `OrderIndex` ASC.
4. Return at most `dailyReviewCap` items, plus `TotalDueCount` and `DeferredCount` (`Math.Max(0, TotalDueCount - dailyReviewCap)`).

### Rule 4: AI Provider Abstraction (`IAiStudyProvider`)
- `GenerateTopicsAsync(string subjectPrompt, DateOnly targetDeadline, int maxTopics, CancellationToken ct)` -> `Task<IReadOnlyList<GeneratedTopic>>`
- `GenerateQuizAsync(string topicTitle, string topicSummary, int questionCount, CancellationToken ct)` -> `Task<IReadOnlyList<QuizQuestion>>`
