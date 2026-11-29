using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Surakuma.Domain;
using Surakuma.Infrastructure;

internal sealed record AssessmentAccount(string Email, string DisplayName, string Role, string CountryCode, string Password, bool PartnerOrganisation = false);

internal static class AssessmentInstallation
{
    private const string OwnerProperty = "SurakumaFullIntegration";
    private const string SeedAction = "AssessmentScenarioInitialised";
    private const string RealAccountsAction = "AssessmentRealAccountsInitialised";
    private const string Password = "Surakuma@123";
    internal static readonly string[] Countries = ["LK", "IN", "NP"];
    internal static readonly (string Name, string Role)[] RolesForDemo =
    [
        ("admin", Roles.Administrator), ("country-admin", Roles.CountryAdministrator), ("case", Roles.CaseManager),
        ("coordinator", Roles.Coordinator), ("logistics", Roles.Logistics), ("shelter", Roles.ShelterAdmin),
        ("volunteers", Roles.VolunteerCoordinator), ("volunteer", Roles.Volunteer), ("volunteer2", Roles.Volunteer),
        ("citizen", Roles.Citizen), ("funding", Roles.FundingOfficer), ("donor", Roles.Donor), ("partner", Roles.Partner)
    ];

    internal static AssessmentAccount[] SyntheticAccounts() =>
        (from country in Countries
         from account in RolesForDemo
         where country == "LK" || account.Role != Roles.Administrator
         let suffix = country == "LK" ? "" : "-" + country.ToLowerInvariant()
         select new AssessmentAccount(account.Name + suffix + "@surakuma.test", $"Assessment {account.Name} ({country})",
             account.Role, country, Password)).ToArray();

    internal static AssessmentAccount[] ReadRealAccounts(IConfiguration config)
    {
        var accounts = config.GetSection("Assessment:RealAccounts").Get<AssessmentAccount[]>() ?? [];
        if (accounts.Any(a => !EmailProvider.IsPublicAddress(a.Email) || string.IsNullOrWhiteSpace(a.DisplayName) ||
            !Roles.All.Contains(a.Role) || !Countries.Contains(a.CountryCode) || string.IsNullOrWhiteSpace(a.Password)) ||
            accounts.Select(a => a.Email).Distinct(StringComparer.OrdinalIgnoreCase).Count() != accounts.Length)
            throw new InvalidOperationException("The approved assessment account list contains an invalid or duplicate entry.");
        return accounts;
    }

    internal static async Task SetupAsync(IServiceProvider services, IConfiguration config)
    {
        var real = ReadRealAccounts(config);
        var db = services.GetRequiredService<CrisisDbContext>();
        var target = new SqlConnectionStringBuilder(db.Database.GetConnectionString());
        if (!target.IntegratedSecurity || !target.DataSource.StartsWith(@"(localdb)\", StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrEmpty(target.AttachDBFilename) || string.IsNullOrWhiteSpace(target.InitialCatalog) ||
            new[] { "master", "model", "msdb", "tempdb" }.Contains(target.InitialCatalog, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Assessment setup requires a named LocalDB database with Windows authentication.");

        // Hold a session lock in master across database creation, migrations and both seed transactions.
        var master = new SqlConnectionStringBuilder(target.ConnectionString) { InitialCatalog = "master", Pooling = false };
        await using var gate = new SqlConnection(master.ConnectionString);
        await gate.OpenAsync();
        await using var command = gate.CreateCommand();
        command.CommandTimeout = 125;
        command.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock @Resource = @name, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 120000; SELECT @result;";
        command.Parameters.AddWithValue("@name", "Surakuma full integration " + target.InitialCatalog.ToUpperInvariant());
        if ((int)(await command.ExecuteScalarAsync())! < 0)
            throw new InvalidOperationException("Another assessment setup is still running against this database. Wait for it to finish and retry.");

        var creator = db.GetService<IRelationalDatabaseCreator>();
        if (!await creator.ExistsAsync())
        {
            await creator.CreateAsync();
            await MarkAsync(db, OwnerProperty);
        }
        else if (!await IsOwnedAsync(db))
            throw new InvalidOperationException("The selected database belongs to another setup. Use a new database name. Existing records were left intact.");

        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
        await db.Database.MigrateAsync();
        Console.WriteLine("[PASS] Database connection and migrations");

        var users = services.GetRequiredService<UserManager<AppUser>>();
        if (!await HasStampAsync(db, SeedAction))
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            await SeedData.EnsureRoles(services.GetRequiredService<RoleManager<IdentityRole>>());
            await AssessmentScenario.SeedAsync(db, users, SyntheticAccounts());
            db.Add(new AuditEvent { ActorId = "assessment-setup", Action = SeedAction, EntityType = "Assessment", Detail = "Fictional three-country exercise" });
            await db.SaveChangesAsync();
            await MarkAsync(db, SeedAction);
            await transaction.CommitAsync();
        }

        if (real.Length > 0 && !await HasStampAsync(db, RealAccountsAction))
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            await AssessmentScenario.AddRealAccountsAsync(db, users, real);
            db.Add(new AuditEvent { ActorId = "assessment-setup", Action = RealAccountsAction, EntityType = "Assessment", Detail = "Approved demonstration accounts" });
            await db.SaveChangesAsync();
            await MarkAsync(db, RealAccountsAction);
            await transaction.CommitAsync();
        }
    }

    internal static Task<bool> IsOwnedAsync(CrisisDbContext db) => HasStampAsync(db, OwnerProperty);

    private static async Task<bool> HasStampAsync(CrisisDbContext db, string name) =>
        (await db.Database.SqlQuery<int>($"SELECT CONVERT(int, COUNT(*)) AS [Value] FROM sys.extended_properties WHERE class = 0 AND name = {name}")
            .SingleAsync()) == 1;

    private static Task MarkAsync(CrisisDbContext db, string name) =>
        db.Database.ExecuteSqlInterpolatedAsync($"EXEC sys.sp_addextendedproperty @name = {name}, @value = N'1';");
}
