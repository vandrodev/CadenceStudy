namespace CadenceStudy.Api.Domain.Entities;

public class ConceptQuizQuestion
{
    public const int MaxQuestionTextLength = 500;
    public const int MaxOptionLength = 300;
    public const int RequiredOptionsCount = 4;
    public const int MaxExplanationLength = 1000;
    public const int MaxRelatedExcerptLength = 600;

    public Guid Id { get; set; }
    public Guid StudyConceptId { get; set; }
    public Guid ConceptLessonId { get; set; }
    public int LessonVersion { get; set; }
    public string QuestionText { get; set; } = string.Empty;
    public string QuestionHash { get; set; } = string.Empty;
    public List<string> Options { get; set; } = [];
    public int CorrectOptionIndex { get; set; }
    public string Explanation { get; set; } = string.Empty;
    public LessonSection RelatedSection { get; set; }
    public string RelatedExcerpt { get; set; } = string.Empty;
    public bool IsContested { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class QuizSessionQuestion
{
    public Guid QuizSessionId { get; set; }
    public Guid QuizQuestionId { get; set; }
    public int OrderIndex { get; set; }
}

public class QuizSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid StudyConceptId { get; set; }
    public Guid ConceptLessonId { get; set; }
    public int LessonVersion { get; set; }
    public QuizSessionStatus Status { get; set; } = QuizSessionStatus.InProgress;
    public List<QuizSessionQuestion> Questions { get; set; } = [];
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public class QuizAttempt
{
    public const int MaxContestedReasonLength = 500;

    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public Guid StudyConceptId { get; init; }
    public Guid QuizQuestionId { get; init; }
    public Guid QuizSessionId { get; init; }
    public string QuestionHash { get; init; } = string.Empty;
    public int? SelectedOptionIndex { get; init; }
    public QuizAttemptOutcome Outcome { get; init; }
    public string? ContestedReason { get; init; }
    public double PreviousMastery { get; init; }
    public double NewMastery { get; init; }
    public DateOnly AttemptDate { get; init; }
    public DateTimeOffset AttemptedAt { get; init; }
}
