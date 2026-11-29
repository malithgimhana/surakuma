using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Surakuma.Application;
using Surakuma.Domain;
using Surakuma.Infrastructure;

internal static class AssessmentHealth
{
    internal static async Task<int> CheckAsync(IServiceProvider services, IConfiguration config)
    {
        var db = services.GetRequiredService<CrisisDbContext>();
        if (!await db.Database.CanConnectAsync()) return ReportFailure("Database connection", "Run Start-Surakuma.ps1 -Setup for the selected database.");
        Report("PASS", "Database connection");
        if (!await AssessmentInstallation.IsOwnedAsync(db) || (await db.Database.GetPendingMigrationsAsync()).Any())
            return ReportFailure("Database migrations", "Run Start-Surakuma.ps1 -Setup against an assessment database.");
        Report("PASS", "Database migrations");

        var synthetic = AssessmentInstallation.SyntheticAccounts();
        var real = AssessmentInstallation.ReadRealAccounts(config);
        var syntheticReady = await CheckAccountsAsync(services, synthetic, "Synthetic account seeding and authentication");
        var realReady = await CheckAccountsAsync(services, real, "Real email account seeding and authentication");

        var operationCountries = await db.Set<Crisis>().Where(c => c.Active && c.PrimaryOrganisationId != null &&
            db.Set<AssistanceRequest>().Any(r => r.CrisisId == c.Id) && db.Set<Shelter>().Any(s => s.CountryCode == c.CountryCode && s.Open) &&
            db.Set<Resource>().Any(r => r.CountryCode == c.CountryCode) && db.Set<VolunteerProfile>().Any(v => v.CountryCode == c.CountryCode) &&
            db.Set<FundingCampaign>().Any(f => f.CountryCode == c.CountryCode && f.Open))
            .Select(c => c.CountryCode).Distinct().ToListAsync();
        bool operationsReady = AssessmentInstallation.Countries.All(operationCountries.Contains);
        Report(operationsReady ? "PASS" : "WARNING", "Operational data", operationsReady
            ? "Active cases, inventory, shelters, volunteers and funding in Sri Lanka, India and Nepal."
            : "One or more countries are missing active exercise records. Setup preserves changes to existing scenarios.");

        var providerChecks = await Task.WhenAll(CheckAiAsync(services, config), CheckBrevoAsync(services, config), CheckMappingAsync(services, config));
        Report("NOT TESTED", "Brevo inbox delivery", "Startup sends no emails. Use -TestEmail with an authorised real demonstration address.");
        return syntheticReady && realReady && operationsReady && providerChecks.All(result => result) ? 0 : 2;
    }

    private static async Task<bool> CheckAccountsAsync(IServiceProvider services, AssessmentAccount[] accounts, string label)
    {
        if (accounts.Length == 0)
        {
            Report("NOT CONFIGURED", label, "The approved real-account list is empty.");
            return false;
        }

        var users = services.GetRequiredService<UserManager<AppUser>>();
        var db = services.GetRequiredService<CrisisDbContext>();
        int authenticated = 0;
        foreach (var account in accounts)
        {
            var user = await users.FindByEmailAsync(account.Email);
            if (user is null || user.Disabled || !user.EmailConfirmed || await users.IsLockedOutAsync(user) ||
                user.PasswordHash is null || users.PasswordHasher.VerifyHashedPassword(user, user.PasswordHash, account.Password) == PasswordVerificationResult.Failed ||
                !await users.IsInRoleAsync(user, account.Role)) continue;

            if (account.Role == Roles.Administrator && !user.IsSystemAdministrator) continue;
            if (account.Role is not (Roles.Administrator or Roles.Citizen or Roles.Donor) &&
                !await db.Set<Membership>().AnyAsync(m => m.UserId == user.Id && m.Role == account.Role && m.CountryCode == account.CountryCode && !m.Suspended)) continue;
            authenticated++;
        }
        bool ready = authenticated == accounts.Length;
        Report(ready ? "PASS" : "WARNING", label, $"{authenticated}/{accounts.Length} configured identities passed password, role and scope checks. Existing account changes are preserved.");
        return ready;
    }

    private static async Task<bool> CheckAiAsync(IServiceProvider services, IConfiguration config)
    {
        bool configured = !string.IsNullOrWhiteSpace(config["Ai:OpenAiApiKey"] ?? config["OPENAI_API_KEY"]);
        Report(configured ? "PASS" : "NOT CONFIGURED", "OpenAI configuration", configured ? null : "Ask the assessment owner for current provider configuration.");
        if (!configured)
        {
            Report("NOT TESTED", "OpenAI live connectivity", "Local decision support remains available.");
            return false;
        }

        var ai = services.GetRequiredService<IAiProvider>();
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(75));
        var ct = budget.Token;
        try
        {
            var triage = await ai.RecommendAsync(new AssistanceRequest { Description = "Exercise household requires food and drinking water.",
                Category = AidCategory.FoodWater }, ct);
            if (triage.Fallback)
            {
                Report("FAIL", "OpenAI live triage", triage.Explanation);
                Report("NOT TESTED", "OpenAI embeddings and drafts", "Resolve the triage failure before retrying.");
                return false;
            }
            Report("PASS", "OpenAI live triage", triage.Model);
            var structured = await ai.RecommendAsync(new AssistanceRequest { Category = AidCategory.FoodWater, Priority = Priority.High,
                IntakeJson = JsonSerializer.Serialize(new CitizenIntake(Need: "DryRations", Timing: "WithinDay")) }, ct);
            Report(!structured.Fallback ? "PASS" : "FAIL", "OpenAI structured citizen intake", structured.Fallback ? structured.Explanation : structured.Model);
            // Probe the actual task adapters with fictional data so per-task model overrides are exercised.
            var embedding = await ai.EmbedAsync(AidCategory.FoodWater, ["food", "drinking water"], ct);
            var intake = await ai.SuggestCategoryAsync([new IntakeCategoryClue("food", AidCategory.FoodWater)], ct);
            var briefing = await ai.DraftBriefingAsync(new BriefingCounts(8, 2, 6, 1, 30, 5, 2, 3, 1), ct);
            var forecast = await ai.InterpretForecastAsync(new ForecastSummary("FoodWater", "Weekly baseline", 10, 8, 12, "Low", 14), ct);
            var translation = await ai.DraftTranslationAsync("Exercise only. The community hall is open.", "ne", ct);
            var citizen = await ai.DraftCitizenCopyAsync("Approved", "ta", ct);
            var guidance = await ai.ExplainPortalGuidanceAsync("Choose the service that matches the help you need.", "si", ct);
            var skill = await ai.ExtractTaskSkillAsync("Distribute food packs", ["distribution", "first aid"], ct);
            bool passed = !structured.Fallback && embedding != null && intake != null && briefing != null && forecast != null && translation != null &&
                citizen != null && guidance != null && skill != null;
            Report(embedding != null ? "PASS" : "FAIL", "OpenAI embeddings", embedding?.Model);
            foreach (var (label, result) in new[] { ("Intake classification", intake != null), ("Crisis briefing", briefing != null),
                ("Forecast interpretation", forecast != null), ("Public translation", translation != null), ("Citizen copy", citizen != null),
                ("Portal guidance", guidance != null), ("Volunteer skill extraction", skill != null) })
                Report(result ? "PASS" : "FAIL", "OpenAI " + label, result ? null : "Check the task setting, model permissions and provider quota.");
            return passed;
        }
        catch (OperationCanceledException)
        {
            Report("FAIL", "OpenAI live checks", "Probe timed out. Check provider connectivity and quota.");
            return false;
        }
    }

    private static async Task<bool> CheckBrevoAsync(IServiceProvider services, IConfiguration config)
    {
        var key = config["Email:ApiKey"];
        var sender = config["Email:Sender"];
        if (config["Email:Provider"] != "Brevo" || string.IsNullOrWhiteSpace(key) || !EmailProvider.IsPublicAddress(sender))
        {
            Report("NOT CONFIGURED", "Brevo configuration", "Requires an API key and active sender in the approved assessment profile.");
            Report("NOT TESTED", "Brevo live connectivity");
            return false;
        }
        if (key.Any(char.IsControl))
        {
            Report("FAIL", "Brevo configuration", "The API key format is invalid.");
            return false;
        }
        Report("PASS", "Brevo configuration");
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        try
        {
            var result = await services.GetRequiredService<EmailProvider>().ProbeAsync(budget.Token);
            bool accepted = result.State == "SandboxAccepted";
            Report(accepted ? "PASS" : "FAIL", "Brevo live connectivity", accepted
                ? $"Brevo accepted the transactional sandbox request (HTTP {result.ProviderStatus}). No email was sent."
                : $"{result.Error} Check transactional email permissions and the sender identity.");
            return accepted;
        }
        catch (OperationCanceledException)
        {
            Report("FAIL", "Brevo live connectivity", "The transactional sandbox check timed out.");
            return false;
        }
    }

    private static async Task<bool> CheckMappingAsync(IServiceProvider services, IConfiguration config)
    {
        if (string.IsNullOrWhiteSpace(config["Mapping:ApiKey"]))
        {
            Report("NOT CONFIGURED", "Online mapping services", "The approved profile needs a mapping key. Bundled places remain available.");
            return false;
        }
        var mapping = services.GetRequiredService<IMappingProvider>();
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(50));
        try
        {
            bool passed = true;
            foreach (var (country, iso3, city, latitude, longitude) in new[] { ("LK", "LKA", "Colombo Fort Railway Station", 6.934, 79.85),
                ("IN", "IND", "Chennai Central Railway Station", 13.0837, 80.2754), ("NP", "NPL", "Kathmandu", 27.7172, 85.3240) })
            {
                var search = await mapping.GeocodeAsync(city, budget.Token, country);
                var reverse = await mapping.ReverseGeocodeAsync(latitude, longitude, budget.Token, country);
                var route = await mapping.RouteAsync(latitude, longitude, latitude + 0.003, longitude + 0.003, budget.Token);
                bool Locality(object? payload) => FeatureProperties(payload).Any(p =>
                    p.TryGetProperty("country_a", out var code) && code.ValueKind == JsonValueKind.String &&
                    string.Equals(code.GetString(), iso3, StringComparison.OrdinalIgnoreCase));
                bool searchMatches = Locality(search);
                bool reverseMatches = Locality(reverse);
                bool distance = FeatureProperties(route).Any(p => p.TryGetProperty("summary", out var summary) &&
                    summary.ValueKind == JsonValueKind.Object && summary.TryGetProperty("distance", out var value) &&
                    value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double metres) && metres > 0);
                bool ok = searchMatches && reverseMatches && distance;
                Report(ok ? "PASS" : "FAIL", "Online location services " + country,
                    $"Search: {searchMatches}, reverse geocoding: {reverseMatches}, driving distance: {distance}.");
                passed &= ok;
            }
            return passed;
        }
        catch (OperationCanceledException)
        {
            Report("FAIL", "Online mapping services", "Probe timed out. Verify the HeiGIT key, internet access and request quota.");
            return false;
        }
    }

    private static IEnumerable<JsonElement> FeatureProperties(object? payload)
    {
        if (payload is not JsonElement { ValueKind: JsonValueKind.Object } json ||
            !json.TryGetProperty("features", out var list) || list.ValueKind != JsonValueKind.Array) yield break;
        foreach (var feature in list.EnumerateArray())
            if (feature.ValueKind == JsonValueKind.Object && feature.TryGetProperty("properties", out var properties) &&
                properties.ValueKind == JsonValueKind.Object) yield return properties;
    }

    internal static async Task<int> TestEmailAsync(IServiceProvider services, IConfiguration config)
    {
        var recipient = config["Assessment:EmailTestRecipient"]?.Trim();
        if (!AssessmentInstallation.ReadRealAccounts(config).Any(a => string.Equals(a.Email, recipient, StringComparison.OrdinalIgnoreCase)))
            return ReportFailure("Brevo test email", "Choose an authorised address from the real demonstration account list.");
        if (!await CheckBrevoAsync(services, config))
            return ReportFailure("Brevo test email", "Active Brevo transactional email configuration is required.");
        var email = services.GetRequiredService<EmailProvider>();
        var result = await email.SendAsync(recipient!, new CitizenEmailUpdate("Delivery check for the Surakuma exercise."), Guid.NewGuid(), default);
        Report(result.State == "Sent" ? "PASS" : "FAIL", "Brevo acceptance",
            result.State == "Sent" ? $"HTTP {result.ProviderStatus}. Brevo message ID {result.Reference}. Confirm receipt in the recipient inbox." : result.Error);
        return result.State == "Sent" ? 0 : 2;
    }

    internal static async Task<int> VerifyEmailAsync(IServiceProvider services, IConfiguration config)
    {
        var id = config["Assessment:DeliveryMessageId"];
        var key = config["Email:ApiKey"];
        if (string.IsNullOrWhiteSpace(id) || id.Length > 400 || id.Any(char.IsWhiteSpace) ||
            string.IsNullOrWhiteSpace(key) || key.Any(char.IsControl) || config["Email:Provider"] != "Brevo")
            return ReportFailure("Brevo delivery events", "Supply a Brevo message ID and valid assessment email configuration.");

        try
        {
            using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(SecurityEmailWorker.ClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get,
                "https://api.brevo.com/v3/smtp/statistics/events?days=30&limit=100&messageId=" + Uri.EscapeDataString(id));
            request.Headers.Add("api-key", key);
            using var response = await client.SendAsync(request);
            if (!response.IsSuccessStatusCode)
                return ReportFailure("Brevo delivery events", $"Brevo returned HTTP {(int)response.StatusCode}.");

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var events = document.RootElement.GetProperty("events").EnumerateArray()
                .Where(e => e.GetProperty("messageId").GetString()?.Trim('<', '>') == id.Trim('<', '>'))
                .Select(e => e.GetProperty("event").GetString()).ToArray();
            if (events.Contains("delivered"))
            {
                Report("PASS", "Brevo delivery events", "Brevo reports a delivered event for this message. Check the inbox for its contents.");
                return 0;
            }
            if (events.Any(e => e is "hardBounces" or "hardBounce" or "blocked" or "invalid" or "error"))
                return ReportFailure("Brevo delivery events", "Brevo reports a delivery failure. Inspect the provider log before retrying.");
            Report("WARNING", "Brevo delivery events", "Delivery is pending or unconfirmed in the provider log.");
            return 2;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return ReportFailure("Brevo delivery events", "The check timed out or Brevo returned an unexpected response.");
        }
    }

    private static int ReportFailure(string label, string detail)
    {
        Report("FAIL", label, detail);
        return 1;
    }

    private static void Report(string state, string label, string? detail = null) =>
        Console.WriteLine($"[{state}] {label}{(detail is null ? "" : " — " + detail)}");
}
