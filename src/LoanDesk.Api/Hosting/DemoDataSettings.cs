namespace LoanDesk.Api.Hosting;

/// <summary>When the fictional demo users and applications are seeded at startup.</summary>
public static class DemoDataSettings
{
    public const string EnabledSetting = "DemoData:Enabled";

    /// <summary>
    /// Always in Development. Elsewhere only when DemoData:Enabled is true, which is set only in
    /// the Azure demo app's settings: the site then runs as Production with the demo data for UAT.
    /// </summary>
    public static bool ShouldSeed(IHostEnvironment environment, IConfiguration configuration) =>
        environment.IsDevelopment() || configuration.GetValue<bool>(EnabledSetting);
}
