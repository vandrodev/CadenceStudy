namespace CadenceStudy.Api.Domain.Learning;

public sealed class BktOptions
{
    public const string SectionName = "Bkt";

    public double InitialMastery { get; set; } = 0.50;
    public double GuessProbability { get; set; } = 0.25;
    public double SlipProbability { get; set; } = 0.10;
    public double TransitProbability { get; set; } = 0.10;

    public static BktOptions Default => new();

    public void Validate()
    {
        if (InitialMastery is <= 0.0 or >= 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(InitialMastery),
                InitialMastery,
                "InitialMastery (P(L0)) must be strictly between 0 and 1.");
        }

        if (GuessProbability is < 0.0 or >= 0.5)
        {
            throw new ArgumentOutOfRangeException(
                nameof(GuessProbability),
                GuessProbability,
                "GuessProbability (P(G)) must be in [0, 0.5).");
        }

        if (SlipProbability is < 0.0 or >= 0.5)
        {
            throw new ArgumentOutOfRangeException(
                nameof(SlipProbability),
                SlipProbability,
                "SlipProbability (P(S)) must be in [0, 0.5).");
        }

        if (GuessProbability + SlipProbability >= 1.0)
        {
            throw new ArgumentException("GuessProbability + SlipProbability must be strictly less than 1.");
        }

        if (TransitProbability is < 0.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(TransitProbability),
                TransitProbability,
                "TransitProbability (P(T)) must be in [0, 1].");
        }
    }
}
