using CadenceStudy.Api.Domain.Learning;

namespace CadenceStudy.Tests.Domain;

public class PrerequisiteGraphValidatorTests
{
    [Fact]
    public void Validate_ValidOrderedDag_ReturnsNoErrors()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();
        var c3 = Guid.NewGuid();

        var errors = PrerequisiteGraphValidator.Validate(
        [
            new ConceptGraphNode(c1, 1, []),
            new ConceptGraphNode(c2, 2, [c1]),
            new ConceptGraphNode(c3, 3, [c1, c2])
        ]);

        Assert.Empty(errors);
    }

    [Fact]
    public void Validate_EmptyOrTooManyConcepts_ReturnsError()
    {
        Assert.NotEmpty(PrerequisiteGraphValidator.Validate([]));

        var tooMany = Enumerable.Range(1, PrerequisiteGraphValidator.MaxConceptsPerPlan + 1)
            .Select(i => new ConceptGraphNode(Guid.NewGuid(), i, []))
            .ToList();

        Assert.NotEmpty(PrerequisiteGraphValidator.Validate(tooMany));
    }

    [Fact]
    public void Validate_SelfLoop_ReturnsError()
    {
        var c1 = Guid.NewGuid();

        var errors = PrerequisiteGraphValidator.Validate(
        [
            new ConceptGraphNode(c1, 1, [c1])
        ]);

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void Validate_MissingPrerequisite_ReturnsError()
    {
        var c1 = Guid.NewGuid();
        var missing = Guid.NewGuid();

        var errors = PrerequisiteGraphValidator.Validate(
        [
            new ConceptGraphNode(c1, 1, [missing])
        ]);

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void Validate_PrerequisiteAfterDependent_ReturnsError()
    {
        var c1 = Guid.NewGuid();
        var c2 = Guid.NewGuid();

        var errors = PrerequisiteGraphValidator.Validate(
        [
            new ConceptGraphNode(c1, 1, [c2]),
            new ConceptGraphNode(c2, 2, [])
        ]);

        Assert.NotEmpty(errors);
    }

    [Fact]
    public void Validate_DuplicateOrderIndex_ReturnsError()
    {
        var errors = PrerequisiteGraphValidator.Validate(
        [
            new ConceptGraphNode(Guid.NewGuid(), 1, []),
            new ConceptGraphNode(Guid.NewGuid(), 1, [])
        ]);

        Assert.NotEmpty(errors);
    }
}
