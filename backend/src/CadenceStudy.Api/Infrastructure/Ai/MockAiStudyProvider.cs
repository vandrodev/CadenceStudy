using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;

namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed class MockAiStudyProvider : IAiStudyProvider
{
    public Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>> GeneratePlanAsync(
        string subject,
        string goal,
        int dailyMinutes,
        CancellationToken ct = default)
    {
        var subj = string.IsNullOrWhiteSpace(subject) ? "General Study" : subject.Trim();
        var studyGoal = string.IsNullOrWhiteSpace(goal) ? "Build lasting mastery" : goal.Trim();
        var clampedMinutes = Math.Clamp(dailyMinutes, StudyPlan.MinDailyMinutes, StudyPlan.MaxDailyMinutes);
        var defaultConceptMinutes = Math.Clamp(clampedMinutes / 2, StudyConcept.MinEstimatedMinutes, 30);

        var drafts = new List<GeneratedConceptDraft>
        {
            new(
                Title: Truncate($"{subj}: Core Foundations", StudyConcept.MaxTitleLength),
                Description: Truncate($"Understand the fundamental terminology and mental models of {subj}.", StudyConcept.MaxDescriptionLength),
                EstimatedMinutes: defaultConceptMinutes,
                PrerequisiteIndices: []),
            new(
                Title: Truncate($"{subj}: Key Principles", StudyConcept.MaxTitleLength),
                Description: Truncate($"Explore the core rules and relationships governing {subj}.", StudyConcept.MaxDescriptionLength),
                EstimatedMinutes: defaultConceptMinutes,
                PrerequisiteIndices: [0]),
            new(
                Title: Truncate($"{subj}: Practical Workflows", StudyConcept.MaxTitleLength),
                Description: Truncate($"Apply {subj} step by step to achieve: {studyGoal}.", StudyConcept.MaxDescriptionLength),
                EstimatedMinutes: Math.Clamp(defaultConceptMinutes + 5, StudyConcept.MinEstimatedMinutes, StudyConcept.MaxEstimatedMinutes),
                PrerequisiteIndices: [1]),
            new(
                Title: Truncate($"{subj}: Edge Cases & Pitfalls", StudyConcept.MaxTitleLength),
                Description: Truncate($"Identify common mistakes, trade-offs, and constraints when using {subj}.", StudyConcept.MaxDescriptionLength),
                EstimatedMinutes: defaultConceptMinutes,
                PrerequisiteIndices: [1]),
            new(
                Title: Truncate($"{subj}: Synthesis & Mastery", StudyConcept.MaxTitleLength),
                Description: Truncate($"Connect concepts together to demonstrate mastery toward: {studyGoal}.", StudyConcept.MaxDescriptionLength),
                EstimatedMinutes: Math.Clamp(defaultConceptMinutes + 5, StudyConcept.MinEstimatedMinutes, StudyConcept.MaxEstimatedMinutes),
                PrerequisiteIndices: [2, 3])
        };

        var inputTokens = EstimateTokens(subj.Length + studyGoal.Length + 120);
        var outputTokens = EstimateTokens(drafts.Sum(d => d.Title.Length + d.Description.Length + 24));
        return Task.FromResult(new AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>(
            drafts, inputTokens, outputTokens, "mock-study-v1"));
    }

    public Task<AiGenerationResult<GeneratedLessonDraft>> GenerateLessonAsync(
        string subject,
        string goal,
        string conceptTitle,
        string conceptDescription,
        CancellationToken ct = default)
    {
        var title = string.IsNullOrWhiteSpace(conceptTitle) ? "Core Concept" : conceptTitle.Trim();
        var description = string.IsNullOrWhiteSpace(conceptDescription)
            ? "Understand the essential mechanics and practical usage."
            : conceptDescription.Trim();
        var subj = string.IsNullOrWhiteSpace(subject) ? "General Study" : subject.Trim();
        var studyGoal = string.IsNullOrWhiteSpace(goal) ? "Build lasting mastery" : goal.Trim();

        var draft = new GeneratedLessonDraft(
            Explanation: Truncate(
                $"{title} is a key building block within {subj}. {description} Mastering it supports your goal: {studyGoal}. Focus on the underlying mechanism first, then connect it to adjacent concepts.",
                ConceptLesson.MaxExplanationLength),
            Example: Truncate(
                $"Practical example for {title}: start with a minimal scenario in {subj}, trace the input step by step, apply the core rule of {title}, and verify the expected output against your assumptions.",
                ConceptLesson.MaxExampleLength),
            CommonMistakes:
            [
                Truncate($"Skipping the foundational rule of {title} and jumping straight to memorizing surface steps.", 500),
                Truncate($"Ignoring boundary conditions and trade-offs when applying {title} to a new context.", 500),
                Truncate($"Confusing {title} with unrelated topics inside {subj} instead of checking prerequisites.", 500)
            ],
            Summary: Truncate(
                $"To retain {title}: explain the core principle in your own words, trace one worked example, and watch for common pitfalls during practice.",
                ConceptLesson.MaxSummaryLength));

        var inputTokens = EstimateTokens(subj.Length + studyGoal.Length + title.Length + description.Length + 120);
        var outputTokens = EstimateTokens(draft.Explanation.Length + draft.Example.Length + draft.Summary.Length + draft.CommonMistakes.Sum(m => m.Length));

        return Task.FromResult(new AiGenerationResult<GeneratedLessonDraft>(draft, inputTokens, outputTokens, "mock-study-v1"));
    }

    public Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>> GenerateGroundedQuizAsync(
        string conceptTitle,
        ConceptLesson lesson,
        int questionCount,
        IReadOnlyCollection<string> excludedQuestionHashes,
        CancellationToken ct = default)
    {
        var count = Math.Clamp(questionCount, 1, 5);
        var title = string.IsNullOrWhiteSpace(conceptTitle) ? "this concept" : conceptTitle.Trim();
        var excluded = new HashSet<string>(excludedQuestionHashes ?? [], StringComparer.OrdinalIgnoreCase);

        var sectionExcerpts = new (LessonSection Section, string Excerpt)[]
        {
            (LessonSection.Explanation, FirstChunk(lesson.Explanation, 220)),
            (LessonSection.Example, FirstChunk(lesson.Example, 220)),
            (LessonSection.CommonMistakes, lesson.CommonMistakes.Count > 0 ? FirstChunk(lesson.CommonMistakes[0], 220) : FirstChunk(lesson.Summary, 220)),
            (LessonSection.Summary, FirstChunk(lesson.Summary, 220))
        };

        var questions = new List<GeneratedQuizQuestionDraft>(count);
        var attempt = 0;
        while (questions.Count < count && attempt < count + 12)
        {
            var idx = attempt++;
            var (section, excerpt) = sectionExcerpts[idx % sectionExcerpts.Length];
            var questionText = section switch
            {
                LessonSection.Explanation => $"According to the lesson explanation for \"{title}\", which statement is accurate? (#{idx + 1})",
                LessonSection.Example => $"Based on the worked example for \"{title}\", what is the recommended step? (#{idx + 1})",
                LessonSection.CommonMistakes => $"Which pitfall does the lesson warn against when applying \"{title}\"? (#{idx + 1})",
                _ => $"Which takeaway best summarizes \"{title}\" according to the lesson? (#{idx + 1})"
            };

            var hash = Domain.Learning.MasteryEvaluator.ComputeQuestionHash(questionText);
            if (excluded.Contains(hash))
            {
                continue;
            }

            var correctIndex = idx % 4;
            var options = new string[4];
            var correctText = Truncate(
                section == LessonSection.CommonMistakes
                    ? $"Avoiding this error: {excerpt}"
                    : $"Following the lesson guidance: {excerpt}",
                ConceptQuizQuestion.MaxOptionLength);

            string[] distractors =
            [
                "Memorizing isolated terms without verifying how they apply in context",
                "Skipping prerequisite checks and ignoring boundary conditions entirely",
                "Assuming every scenario behaves identically without tracing the mechanism"
            ];

            var distractorIdx = 0;
            for (var opt = 0; opt < 4; opt++)
            {
                options[opt] = opt == correctIndex ? correctText : distractors[distractorIdx++];
            }

            questions.Add(new GeneratedQuizQuestionDraft(
                QuestionText: Truncate(questionText, ConceptQuizQuestion.MaxQuestionTextLength),
                Options: options,
                CorrectOptionIndex: correctIndex,
                Explanation: Truncate($"This answer is directly supported by the {section} section of the lesson for \"{title}\".", ConceptQuizQuestion.MaxExplanationLength),
                RelatedSection: section,
                RelatedExcerpt: excerpt));
        }

        var inputTokens = EstimateTokens(title.Length + lesson.Explanation.Length + lesson.Example.Length + lesson.Summary.Length + 160);
        var outputTokens = EstimateTokens(questions.Sum(q => q.QuestionText.Length + q.Explanation.Length + q.RelatedExcerpt.Length + q.Options.Sum(o => o.Length)));

        return Task.FromResult(new AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>(questions, inputTokens, outputTokens, "mock-study-v1"));
    }

    private static int EstimateTokens(int charCount) =>
        Math.Max(1, (int)Math.Ceiling(charCount / 4.0));

    private static string FirstChunk(string text, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "Core concept guidance.";
        }
        var normalized = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return normalized.Length <= maxLength ? normalized : normalized[..maxLength].TrimEnd();
    }

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        return maxLength <= 3 ? value[..maxLength] : string.Concat(value.AsSpan(0, maxLength - 3), "...");
    }
}
