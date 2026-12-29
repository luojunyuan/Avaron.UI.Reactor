namespace Compatibility;

internal static class ReviewD3Random
{
    private static string Error(Action action)
    {
        try { action(); return "none"; }
        catch (ArgumentException ex) { return ex.GetType().Name + ":" + ex.ParamName; }
    }

    internal static string[] Observe()
    {
        var uniform = D3Random.Uniform();
        var integer = D3Random.Int(2, 5);
        var normal = D3Random.Normal();
        var logNormal = D3Random.LogNormal();
        var exponential = D3Random.Exponential(2);
        var bernoulli = D3Random.Bernoulli();
        var binomial = D3Random.Binomial(5);
        var geometric = D3Random.Geometric();
        var poisson = D3Random.Poisson();
        var pareto = D3Random.Pareto();
        var cauchy = D3Random.Cauchy();
        var weibull = D3Random.Weibull();
        var irwinHall = D3Random.IrwinHall(3);
        var bates = D3Random.Bates(3);
        var checks = new List<string>();
        static bool Sample(Func<bool> check) => Enumerable.Range(0, 64).All(_ => check());
        checks.Add("uniform:" + Sample(() => uniform() is >= 0 and < 1));
        checks.Add("int:" + Sample(() => integer() is >= 2 and < 5));
        checks.Add("normal:" + Sample(() => double.IsFinite(normal())));
        checks.Add("log-normal:" + Sample(() => logNormal() > 0));
        checks.Add("exponential:" + Sample(() => exponential() >= 0));
        checks.Add("bernoulli:" + Sample(() => bernoulli() is 0 or 1));
        checks.Add("binomial:" + Sample(() => binomial() is >= 0 and <= 5));
        checks.Add("geometric:" + Sample(() => geometric() >= 0));
        checks.Add("poisson:" + Sample(() => poisson() >= 0));
        checks.Add("pareto:" + Sample(() => pareto() >= 1));
        checks.Add("cauchy:" + Sample(() => double.IsFinite(cauchy())));
        checks.Add("weibull:" + Sample(() => weibull() >= 0));
        checks.Add("irwin-hall:" + Sample(() => irwinHall() is >= 0 and < 3));
        checks.Add("bates:" + Sample(() => bates() is >= 0 and < 1));
        checks.Add("constant:" + (D3Random.Uniform(2, 2)() == 2 && D3Random.Int(4, 5)() == 4 &&
            D3Random.Normal(2, 0)() == 2 && D3Random.Bernoulli(0)() == 0 &&
            D3Random.Binomial(3, 1)() == 3 && D3Random.IrwinHall(0)() == 0));
        checks.Add("invalid:" + string.Join("/", Error(() => D3Random.Exponential(0)),
            Error(() => D3Random.Geometric(0)), Error(() => D3Random.Geometric(2)),
            Error(() => D3Random.Poisson(0)), Error(() => D3Random.Pareto(0)),
            Error(() => D3Random.Weibull(0, 1)), Error(() => D3Random.Weibull(1, 0))));
        checks.Add("zero-bates:" + double.IsNaN(D3Random.Bates(0)()));
        return checks.ToArray();
    }
}
