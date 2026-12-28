using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Domain.Learning;

public static class LessonExcerptGrounder
{
    public const int FallbackExcerptMaxLength = 400;

    public static string GroundExcerpt(
        ConceptLesson lesson,
        LessonSection section,
        string? candidateExcerpt)
    {
        ArgumentNullException.ThrowIfNull(lesson);

        var sectionText = GetSectionText(lesson, section);
        var normalizedCandidate = MasteryEvaluator.NormalizeWhitespace(candidateExcerpt ?? string.Empty);

        if (normalizedCandidate.Length > 0 && IsLiteralMatch(lesson, section, normalizedCandidate))
        {
            return normalizedCandidate.Length <= ConceptQuizQuestion.MaxRelatedExcerptLength
                ? normalizedCandidate
                : TrimAtBoundary(normalizedCandidate, ConceptQuizQuestion.MaxRelatedExcerptLength);
        }

        return TrimAtBoundary(
            MasteryEvaluator.NormalizeWhitespace(sectionText),
            FallbackExcerptMaxLength);
    }

    private static bool IsLiteralMatch(
        ConceptLesson lesson,
        LessonSection section,
        string normalizedCandidate)
    {
        if (section == LessonSection.CommonMistakes)
        {
            foreach (var item in lesson.CommonMistakes)
            {
                var normalizedItem = MasteryEvaluator.NormalizeWhitespace(item);
                if (normalizedItem.Contains(normalizedCandidate, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        var normalizedFull = MasteryEvaluator.NormalizeWhitespace(GetSectionText(lesson, section));
        return normalizedFull.Contains(normalizedCandidate, StringComparison.OrdinalIgnoreCase);
    }

    private static string GetSectionText(ConceptLesson lesson, LessonSection section) =>
        section switch
        {
            LessonSection.Explanation => lesson.Explanation,
            LessonSection.Example => lesson.Example,
            LessonSection.CommonMistakes => string.Join(" ", lesson.CommonMistakes),
            LessonSection.Summary => lesson.Summary,
            _ => lesson.Explanation
        };

    private static string TrimAtBoundary(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        var slice = text[..maxLength];
        var lastSentenceEnd = Math.Max(
            slice.LastIndexOf(". ", StringComparison.Ordinal),
            Math.Max(
                slice.LastIndexOf("! ", StringComparison.Ordinal),
                slice.LastIndexOf("? ", StringComparison.Ordinal)));

        if (lastSentenceEnd >= maxLength / 2)
        {
            return slice[..(lastSentenceEnd + 1)].TrimEnd();
        }

        var lastSpace = slice.LastIndexOf(' ');
        if (lastSpace > 0)
        {
            return string.Concat(slice[..lastSpace].TrimEnd(), "...");
        }

        return slice;
    }
}
