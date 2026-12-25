using ChaosSurvivors;

internal static class ExchangeAndUpdaterChecks
{
    public static void Run()
    {
        const string expectedNexusPage = "https://www.nexusmods.com/granbluefantasyrelink/mods/932";
        const string expectedManifestUrl = "https://gist.githubusercontent.com/Grid487/b45186277b3578cab36b462e3fc78d07/raw/version.json";

        Require(UpdateChecker.DefaultManifestUrl == expectedManifestUrl,
            $"DefaultManifestUrl must stay pointed at the JSON manifest, got '{UpdateChecker.DefaultManifestUrl}'.");
        Require(UpdateChecker.DefaultNexusPageUrl == expectedNexusPage,
            $"DefaultNexusPageUrl mismatch: got '{UpdateChecker.DefaultNexusPageUrl}', expected '{expectedNexusPage}'.");
        Require(UpdateChecker.IsNexusPage(UpdateChecker.DefaultNexusPageUrl),
            "DefaultNexusPageUrl must pass IsNexusPage validation.");

        // Missing, plain-text, or rejected URLs fall back to the real Nexus Mods page.
        foreach (var payload in new[]
        {
            "",
            "1.0.1",
            "v1.2.0\n",
            "{}",
            "{\"version\":\"1.0.1\"}",
            "{\"version\":\"1.0.1\",\"url\":\"\"}",
            "{\"version\":\"1.0.1\",\"url\":null}",
            "{\"version\":\"1.0.1\",\"url\":\"http://www.nexusmods.com/granbluefantasyrelink/mods/932\"}",
            "{\"version\":\"1.0.1\",\"url\":\"https://example.com/nexusmods.com\"}",
            "{\"version\":\"1.0.1\",\"url\":\"https://nexusmods.com.example.com/mods/932\"}",
            "{\"version\":\"1.0.1\",\"url\":\"https://www.nexusmods.com:8443/granbluefantasyrelink/mods/932\"}",
            "{\"version\":\"1.0.1\",\"url\":\"https://user@www.nexusmods.com/granbluefantasyrelink/mods/932\"}",
            "{\"version\":\"1.0.1\",\"url\":\"nxm://granbluefantasyrelink/mods/932\"}",
            "{bad json"
        })
        {
            Require(!UpdateChecker.TryParseManifestPage(payload, out _),
                $"TryParseManifestPage must stay strict and reject '{payload}'.");
            Require(UpdateChecker.ResolveUpdatePage(payload) == expectedNexusPage,
                $"ResolveUpdatePage must fall back to {expectedNexusPage} for '{payload}'.");
        }

        // Valid HTTPS nexusmods.com overrides are still respected.
        const string overridePage = "https://www.nexusmods.com/granbluefantasyrelink/mods/932?tab=files";
        string overridePayload = $"{{\"version\":\"1.0.2\",\"url\":\"{overridePage}\"}}";
        Require(UpdateChecker.TryParseManifestPage(overridePayload, out var parsedOverride) && parsedOverride == overridePage,
            $"TryParseManifestPage failed to accept valid override '{overridePage}'.");
        Require(UpdateChecker.ResolveUpdatePage(overridePayload) == overridePage,
            $"ResolveUpdatePage must preserve valid override '{overridePage}'.");

        // Offline exchange catalog sanity: every exchangeable offer has a native sprite name, cost, and positive yield.
        var catalog = ExchangeCatalog.Load(null);
        Require(catalog.Length >= 2, "ExchangeCatalog fallback must include at least Rupies and MSP.");
        Require(catalog.Any(x => x.Kind == ExchangeKind.Rupies && x.SpriteName == "cmn_icitm_35_0000"),
            "Rupies offer must expose cmn_icitm_35_0000.");
        Require(catalog.Any(x => x.Kind == ExchangeKind.Msp && x.SpriteName == "cmn_icitm_35_1000"),
            "MSP offer must expose cmn_icitm_35_1000.");
        foreach (var item in catalog)
        {
            Require(item.GoldCostPerUnit > 0 && item.YieldPerUnit > 0,
                $"Exchange item '{item.Name}' must have positive cost and yield.");
            Require(!string.IsNullOrWhiteSpace(item.SpriteName) && item.SpriteName.StartsWith("cmn_icitm_", StringComparison.Ordinal),
                $"Exchange item '{item.Name}' must specify a cmn_icitm_ sprite.");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
