using System.Globalization;
using System.Reflection;
using Xunit.Sdk;

// The pinned upstream suite uses CulturedFact. Preserve its per-test culture
// when running the upstream assertions with xUnit 2.
[AttributeUsage(AttributeTargets.Method)]
public sealed class ReviewCultureAttribute(string name) : BeforeAfterTestAttribute
{
    private CultureInfo? _previous;
    private CultureInfo? _previousUi;

    public override void Before(MethodInfo methodUnderTest)
    {
        _previous = CultureInfo.CurrentCulture;
        _previousUi = CultureInfo.CurrentUICulture;
        var culture = CultureInfo.GetCultureInfo(name);
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    public override void After(MethodInfo methodUnderTest)
    {
        CultureInfo.CurrentCulture = _previous!;
        CultureInfo.CurrentUICulture = _previousUi!;
    }
}
