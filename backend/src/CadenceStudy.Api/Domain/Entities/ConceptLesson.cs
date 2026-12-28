namespace CadenceStudy.Api.Domain.Entities;

public class ConceptLesson
{
    public const int MaxExplanationLength = 4000;
    public const int MaxExampleLength = 2500;
    public const int MinCommonMistakesCount = 2;
    public const int MaxCommonMistakesCount = 5;
    public const int MaxCommonMistakesTotalLength = 2000;
    public const int MaxSummaryLength = 1000;
    public const int MaxModelUsedLength = 100;

    public Guid Id { get; set; }
    public Guid StudyConceptId { get; set; }
    public int Version { get; set; } = 1;
    public string Explanation { get; set; } = string.Empty;
    public string Example { get; set; } = string.Empty;
    public List<string> CommonMistakes { get; set; } = [];
    public string Summary { get; set; } = string.Empty;
    public string ModelUsed { get; set; } = string.Empty;
    public DateTimeOffset GeneratedAt { get; set; }
}
