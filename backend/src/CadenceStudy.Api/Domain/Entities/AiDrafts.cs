namespace CadenceStudy.Api.Domain.Entities;

public sealed record GeneratedConceptDraft(
    string Title,
    string Description,
    int EstimatedMinutes,
    IReadOnlyList<int> PrerequisiteIndices);

public sealed record GeneratedLessonDraft(
    string Explanation,
    string Example,
    IReadOnlyList<string> CommonMistakes,
    string Summary);

public sealed record GeneratedQuizQuestionDraft(
    string QuestionText,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    string Explanation,
    LessonSection RelatedSection,
    string RelatedExcerpt);

public sealed record AiGenerationResult<T>(
    T Data,
    int InputTokens,
    int OutputTokens,
    string Model);
