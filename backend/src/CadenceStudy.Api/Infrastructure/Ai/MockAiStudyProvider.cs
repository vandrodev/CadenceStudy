using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;

namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed class MockAiStudyProvider : IAiStudyProvider
{
    private static readonly (string Stage, string Focus)[] TopicTemplates =
    [
        ("Core Foundations", "Understand the fundamental terminology, mental models, and primary building blocks."),
        ("Key Principles & Architecture", "Explore the core rules, structure, and relationships that govern how components work together."),
        ("Practical Workflows", "Walk through common step-by-step patterns and how concepts are applied in realistic scenarios."),
        ("Edge Cases & Pitfalls", "Identify frequent mistakes, trade-offs, and constraints to watch out for during application."),
        ("Synthesis & Mastery", "Connect previous topics into a cohesive whole and verify retention through active recall."),
        ("Advanced Patterns", "Examine optimization techniques, scalability considerations, and deeper design decisions."),
        ("Integration & Tooling", "Review how this subject interacts with adjacent concepts, standards, and workflows."),
        ("Real-World Case Studies", "Analyze concrete examples to reinforce transfer from theory to practical problem-solving.")
    ];

    public Task<IReadOnlyList<GeneratedTopic>> GenerateTopicsAsync(
        string subjectPrompt,
        DateOnly targetDeadline,
        int maxTopics,
        CancellationToken ct = default)
    {
        var count = Math.Clamp(maxTopics, 1, 20);
        var subject = string.IsNullOrWhiteSpace(subjectPrompt) ? "General Study" : subjectPrompt.Trim();
        var subjectLabel = Truncate(subject, 80);

        var topics = new List<GeneratedTopic>(count);
        for (var i = 0; i < count; i++)
        {
            var template = TopicTemplates[i % TopicTemplates.Length];
            var suffix = i >= TopicTemplates.Length ? $" (Part {(i / TopicTemplates.Length) + 1})" : string.Empty;

            var title = Truncate($"{i + 1}. {template.Stage}{suffix}: {subjectLabel}", StudyTopic.MaxTitleLength);
            var summary = Truncate(
                $"{template.Focus} Tailored for \"{subject}\" with a target deadline of {targetDeadline:yyyy-MM-dd}.",
                StudyTopic.MaxSummaryLength);

            topics.Add(new GeneratedTopic(title, summary));
        }

        return Task.FromResult<IReadOnlyList<GeneratedTopic>>(topics);
    }

    public Task<IReadOnlyList<QuizQuestion>> GenerateQuizAsync(
        string topicTitle,
        string topicSummary,
        int questionCount,
        CancellationToken ct = default)
    {
        var count = Math.Clamp(questionCount, 1, 10);
        var title = string.IsNullOrWhiteSpace(topicTitle) ? "this topic" : topicTitle.Trim();
        var summary = string.IsNullOrWhiteSpace(topicSummary)
            ? "the core principles and practical application of the concept"
            : topicSummary.Trim();

        var questions = new List<QuizQuestion>(count);
        for (var i = 0; i < count; i++)
        {
            var correctIndex = i % 4;
            var options = new string[4];

            var correctOption = i % 2 == 0
                ? $"Applying the core principle described as: {Truncate(summary, 110)}"
                : $"Connecting the foundational rules of \"{Truncate(title, 60)}\" directly to real scenarios";

            string[] distractors =
            [
                "Memorizing isolated terms without understanding how they interact",
                "Skipping validation of edge cases and trade-offs during practice",
                "Assuming every problem has an identical solution regardless of context"
            ];

            var distractorIdx = 0;
            for (var opt = 0; opt < 4; opt++)
            {
                if (opt == correctIndex)
                {
                    options[opt] = correctOption;
                }
                else
                {
                    options[opt] = distractors[distractorIdx++];
                }
            }

            var questionText = i switch
            {
                0 => $"What best captures the primary objective of \"{title}\"?",
                1 => $"Which study approach is most effective when reviewing \"{title}\"?",
                _ => $"Question {i + 1}: When mastering \"{title}\", which statement is most accurate?"
            };

            var explanation =
                $"This option reflects the core intent of \"{title}\": {Truncate(summary, 200)}";

            questions.Add(new QuizQuestion(questionText, options, correctIndex, explanation));
        }

        return Task.FromResult<IReadOnlyList<QuizQuestion>>(questions);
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
