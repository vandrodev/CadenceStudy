using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Learning;

namespace CadenceStudy.Tests.Domain;

public class LessonExcerptGrounderTests
{
    private static readonly ConceptLesson SampleLesson = new()
    {
        Id = Guid.NewGuid(),
        StudyConceptId = Guid.NewGuid(),
        Version = 1,
        Explanation = "Bayesian Knowledge Tracing models latent mastery as a binary variable. It updates after every observed answer using guess and slip probabilities.",
        Example = "Starting at 0.50 mastery, a correct answer increases mastery to 0.8043 with default parameters.",
        CommonMistakes =
        [
            "Confusing guess probability with slip probability.",
            "Ignoring the learning transition step after updating the posterior."
        ],
        Summary = "BKT combines evidence from answers with a transition probability to track learning over time."
    };

    [Fact]
    public void GroundExcerpt_LiteralSubstringWithDifferentWhitespaceAndCase_ReturnsCandidate()
    {
        var excerpt = LessonExcerptGrounder.GroundExcerpt(
            SampleLesson,
            LessonSection.Explanation,
            "  latent mastery   as a BINARY variable ");

        Assert.Equal("latent mastery as a BINARY variable", excerpt);
    }

    [Fact]
    public void GroundExcerpt_ParaphrasedCandidate_FallsBackToLeadingSectionExcerpt()
    {
        var excerpt = LessonExcerptGrounder.GroundExcerpt(
            SampleLesson,
            LessonSection.Example,
            "This text was completely paraphrased by the LLM and is not literal.");

        Assert.Equal(SampleLesson.Example, excerpt);
    }

    [Fact]
    public void GroundExcerpt_CommonMistakesItemMatch_ReturnsMatchedCandidate()
    {
        var excerpt = LessonExcerptGrounder.GroundExcerpt(
            SampleLesson,
            LessonSection.CommonMistakes,
            "Ignoring the learning transition step");

        Assert.Equal("Ignoring the learning transition step", excerpt);
    }

    [Fact]
    public void GroundExcerpt_LongSectionFallback_TrimsWithinLimit()
    {
        var longText = string.Join(" ", Enumerable.Repeat("Sentence one provides clear detail about the concept.", 15));
        var lesson = new ConceptLesson
        {
            Explanation = longText,
            Example = "Example",
            CommonMistakes = ["Mistake 1", "Mistake 2"],
            Summary = "Summary"
        };

        var excerpt = LessonExcerptGrounder.GroundExcerpt(lesson, LessonSection.Explanation, null);

        Assert.True(excerpt.Length <= LessonExcerptGrounder.FallbackExcerptMaxLength);
        Assert.False(string.IsNullOrWhiteSpace(excerpt));
    }
}
