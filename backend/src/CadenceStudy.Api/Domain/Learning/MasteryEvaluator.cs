using System.Security.Cryptography;
using System.Text;
using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Domain.Learning;

public static class MasteryEvaluator
{
    public const double MasteredThreshold = 0.95;
    public const double PrerequisiteUnlockThreshold = 0.60;

    public static bool IsMastered(
        double masteryProbability,
        IEnumerable<QuizAttempt> attempts)
    {
        ArgumentNullException.ThrowIfNull(attempts);

        if (masteryProbability < MasteredThreshold)
        {
            return false;
        }

        var correctAttempts = attempts
            .Where(a => a.Outcome == QuizAttemptOutcome.Correct && !string.IsNullOrWhiteSpace(a.QuestionHash))
            .Select(a => (a.AttemptDate, Hash: a.QuestionHash.Trim().ToLowerInvariant()))
            .Distinct()
            .ToList();

        for (var i = 0; i < correctAttempts.Count; i++)
        {
            for (var j = i + 1; j < correctAttempts.Count; j++)
            {
                if (correctAttempts[i].AttemptDate != correctAttempts[j].AttemptDate &&
                    correctAttempts[i].Hash != correctAttempts[j].Hash)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static string ComputeQuestionHash(string questionText)
    {
        var normalized = NormalizeWhitespace(questionText).ToLowerInvariant();
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexStringLower(hashBytes);
    }

    internal static string NormalizeWhitespace(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        var previousWasWhitespace = false;

        foreach (var ch in value.Trim())
        {
            if (char.IsWhiteSpace(ch))
            {
                if (!previousWasWhitespace)
                {
                    builder.Append(' ');
                    previousWasWhitespace = true;
                }
            }
            else
            {
                builder.Append(ch);
                previousWasWhitespace = false;
            }
        }

        return builder.ToString();
    }
}
