namespace CadenceStudy.Api.Domain.Entities;

public sealed record QuizQuestion(
    string Question,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    string Explanation);
