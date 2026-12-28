namespace CadenceStudy.Api.Domain.Entities;

public enum UserRole
{
    Learner = 0,
    Admin = 1
}

public enum InviteStatus
{
    Pending = 0,
    Accepted = 1,
    Revoked = 2
}

public enum LessonSection
{
    Explanation = 0,
    Example = 1,
    CommonMistakes = 2,
    Summary = 3
}

public enum QuizSessionStatus
{
    InProgress = 0,
    Completed = 1
}

public enum QuizAttemptOutcome
{
    Correct = 0,
    Incorrect = 1,
    DontKnow = 2,
    Contested = 3
}

public enum AiOperationType
{
    GeneratePlan = 0,
    GenerateLesson = 1,
    GenerateQuiz = 2
}

public enum AiCallStatus
{
    Reserved = 0,
    Completed = 1,
    Failed = 2,
    Rejected = 3
}
