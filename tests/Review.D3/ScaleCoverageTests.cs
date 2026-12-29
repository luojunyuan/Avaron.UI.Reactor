using Compatibility;
using Xunit;

public sealed class ScaleCoverageTests
{
    // The shared observations are also compared to the pinned WinUI values by
    // Compatibility. Running them here collects method-level coverage.
    [Fact]
    public void ContinuousScalesExerciseSharedObservations()
    {
        var observations = ReviewScales.Observe();
        Assert.Equal(14, observations.Length);
        Assert.Contains("linear-fluent:True/10,8/True/-7", observations);
        Assert.Contains("log-invalid:", observations);
    }

    [Fact]
    public void DiscreteAndPowerScalesExerciseSharedObservations()
    {
        var observations = ReviewScaleFamilies.Observe();
        Assert.Equal(18, observations.Length);
        Assert.Contains("ordinal-settings:True/False/True/-1,-1,3/x,y/x,y,z", observations);
        Assert.Contains("threshold-copy:1,2,30", observations);
    }

    [Fact]
    public void MathFunctionsExerciseSharedObservations()
    {
        Assert.Equal(37, ReviewD3Math.Ease().Length);
        Assert.Equal(9, ReviewD3Math.Statistics().Length);
        Assert.Equal(4, ReviewD3Math.Bisect().Length);
    }

    [Fact]
    public void ColorAndFormattingExerciseSharedObservations()
    {
        Assert.Equal(14, ReviewD3ColorFormat.Colors().Length);
        Assert.Equal(15, ReviewD3ColorFormat.Format().Length);
    }

    [Fact]
    public void ArrayAndGeometryFunctionsExerciseSharedObservations()
    {
        Assert.Equal(7, ReviewD3Arrays.Arrays().Length);
        Assert.Equal(8, ReviewD3Arrays.GeometryAndInterpolation().Length);
    }

    [Fact]
    public void RandomFunctionsRespectBoundsAndValidateParameters()
    {
        var checks = ReviewD3Random.Observe();
        Assert.Equal(17, checks.Length);
        Assert.All(checks.Take(15), check => Assert.EndsWith(":True", check));
    }
}
