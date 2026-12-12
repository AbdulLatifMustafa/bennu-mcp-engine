namespace CodexEngine.Learning;

/// <summary>
/// Represents a Beta-Binomial distribution tracking developer choices and preferences over time.
///
/// Cold-Start Strategy — Hierarchical Bayesian Prior Transfer:
///   New developers start from Beta(1,1) = uniform uncertainty (Confidence = 2).
///   With a global community prior (kappa pseudo-observations), they start from
///   Beta(μ·κ, (1-μ)·κ) where μ = global mean and κ = prior strength.
///   This halves the observations needed to cross the noise threshold.
///
/// Design rationale: Beta-Binomial distribution tracks preferences using two numbers
/// (Alpha, Beta), eliminating neural networks/ML overhead while keeping RAM usage minimal.
/// </summary>
public class BetaTendency
{
    public double Alpha { get; set; } = 1.0;
    public double Beta  { get; set; } = 1.0;

    /// <summary>True if this tendency was seeded from a global hierarchical prior.</summary>
    public bool SeedFromGlobalPrior { get; private set; } = false;

    /// <summary>Kappa value used when seeded from global prior (pseudo-observation count).</summary>
    public double PriorKappa { get; private set; } = 0.0;

    /// <summary>
    /// Mean expected probability calculated as Alpha / (Alpha + Beta).
    /// </summary>
    public double Probability => Alpha / (Alpha + Beta);

    /// <summary>
    /// Total sample evidence weight calculated as Alpha + Beta.
    /// When SeedFromGlobalPrior=true, Confidence starts at PriorKappa instead of 2.
    /// Confidence < 20 indicates statistical noise.
    /// </summary>
    public double Confidence => Alpha + Beta;

    /// <summary>
    /// True if this tendency has crossed the noise threshold (Confidence >= 20).
    /// Indicates the pattern is statistically reliable and ready for recommendations.
    /// </summary>
    public bool IsWarm => Confidence >= 20.0;

    /// <summary>
    /// Remaining real observations needed to cross the noise threshold.
    /// When SeedFromGlobalPrior=true, this is reduced by PriorKappa pseudo-observations.
    /// </summary>
    public double ObservationsToWarm => Math.Max(0.0, 20.0 - Confidence);

    public BetaTendency() { }

    public BetaTendency(double alpha, double beta)
    {
        Alpha = Math.Max(0.1, alpha);
        Beta  = Math.Max(0.1, beta);
    }

    /// <summary>
    /// Hierarchical Bayesian Prior constructor — Cold Start solution.
    ///
    /// Seeds this tendency from a global community prior instead of uniform Beta(1,1).
    /// Formula:
    ///   Alpha = globalMean * kappa
    ///   Beta  = (1 - globalMean) * kappa
    ///
    /// A new developer with kappa=10 and globalMean=0.6 starts at:
    ///   Alpha=6.0, Beta=4.0 → Confidence=10 → needs only 10 more real observations
    ///   instead of 18 to cross the noise threshold of 20.
    /// </summary>
    /// <param name="globalMean">Community mean probability for this dimension (0.0–1.0).</param>
    /// <param name="kappa">Prior strength (pseudo-observation count). Recommended: 8–12.</param>
    public static BetaTendency FromGlobalPrior(double globalMean, double kappa = 10.0)
    {
        globalMean = Math.Clamp(globalMean, 0.05, 0.95);
        kappa      = Math.Max(2.0, kappa);

        return new BetaTendency
        {
            Alpha             = globalMean * kappa,
            Beta              = (1.0 - globalMean) * kappa,
            SeedFromGlobalPrior = true,
            PriorKappa        = kappa
        };
    }

    /// <summary>
    /// Updates the distribution with a new real observation.
    /// Design rationale: Bayesian updating increments Alpha on acceptance and Beta on
    /// rejection for fast, stable statistical inference.
    /// </summary>
    public void Observe(bool accepted) => Observe(accepted, 1.0);

    public void Observe(bool accepted, double weight)
    {
        double w = Math.Max(0.1, weight);
        if (accepted)
            Alpha += w;
        else
            Beta  += w;
    }
}
