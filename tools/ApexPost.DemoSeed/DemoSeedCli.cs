using StaffEntity = ApexPost.Domain.Entities.Staff;
using System.Data.Common;
using ApexPost.Application;
using ApexPost.Application.Abstractions.Repositories;
using ApexPost.Application.Abstractions.Security;
using ApexPost.Application.Services.Staff;
using ApexPost.Domain.Entities;
using ApexPost.Infrastructure.Persistence;
using ApexPost.Infrastructure.Persistence.Repositories;
using ApexPost.Infrastructure.Security;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ApexPost.DemoSeed;

/// <summary>Command-line commands of the demo seeding tool. <see cref="RunAsync"/> returns the process exit code.</summary>
internal static class DemoSeedCli
{
    private const string Usage =
        "Usage: dotnet run --project tools/ApexPost.DemoSeed -- --provision-local-test-accounts | --data-directory <existing-empty-directory> | --demo-json-200 --data-directory <existing-empty-directory> | --import-preview --data-directory <read-only-json-directory> | --import-json --data-directory <read-only-json-directory> | --import-audit-jsonl --data-directory <read-only-json-directory> | --query-diagnostics | --sql-report-smoke";

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Length == 1 && args[0] == "--provision-local-test-accounts")
        {
            return await GuardAsync(
                () => ProvisionLocalTestAccountsAsync(BuildConfiguration()),
                typeof(ArgumentException), typeof(InvalidOperationException), typeof(DbException));
        }

        if (args.Length == 1 && args[0] == "--query-diagnostics")
        {
            return await QueryDiagnosticsAsync();
        }

        if (args.Length == 1 && args[0] == "--sql-report-smoke")
        {
            return await SqlReportSmokeAsync();
        }

        if (args.Length == 2 && string.Equals(args[0], "--data-directory", StringComparison.Ordinal))
        {
            return await GuardAsync(
                () => ProvisionDemoDataAsync(args[1], transactionCount: null),
                typeof(ArgumentException), typeof(InvalidOperationException), typeof(IOException));
        }

        if (args.Length == 3 && args[0] == "--demo-json-200" && args[1] == "--data-directory")
        {
            return await GuardAsync(
                () => ProvisionDemoDataAsync(args[2], transactionCount: 200),
                typeof(ArgumentException), typeof(InvalidOperationException), typeof(IOException));
        }

        if (args.Length == 3 &&
            (args[0] is "--import-preview" or "--import-json" or "--import-audit-jsonl") &&
            args[1] == "--data-directory")
        {
            return await GuardAsync(
                () => ImportAsync(args[0], args[2]),
                typeof(ArgumentException), typeof(InvalidOperationException), typeof(IOException), typeof(DbException));
        }

        await Console.Error.WriteLineAsync(Usage);
        return 2;
    }

    /// <summary>Runs a command and turns the listed exception types into a message on stderr and exit code 1.</summary>
    private static async Task<int> GuardAsync(Func<Task> command, params Type[] expected)
    {
        try
        {
            await command();
            return 0;
        }
        catch (Exception exception) when (expected.Any(type => type.IsInstanceOfType(exception)))
        {
            await Console.Error.WriteLineAsync(exception.Message);
            return 1;
        }
    }

    private static ApexPostDbContext OpenDbContext()
    {
        var options = new DbContextOptionsBuilder<ApexPostDbContext>().UseSqlServer(GetSqlConnectionString()).Options;
        return new ApexPostDbContext(options);
    }

    private static async Task<int> QueryDiagnosticsAsync()
    {
        await using var db = OpenDbContext();
        foreach (var (name, sql) in SqlQueryDiagnostics.Capture(db))
        {
            await Console.Out.WriteLineAsync($"-- {name}\n{sql}\n");
        }

        return 0;
    }

    private static async Task<int> SqlReportSmokeAsync()
    {
        await using var db = OpenDbContext();
        var reports = new SqlReportDataSource(db);
        var transactions = await reports.GetTransactionsAsync();
        var inventory = await reports.GetInventoryAsync();
        var shipments = await reports.GetShipmentsAsync();
        var moneyOrders = await reports.GetMoneyOrdersAsync();
        var identityChecks = await reports.GetIdentityVerificationsAsync();
        await Console.Out.WriteLineAsync($"SQL report reads succeeded: transactionRows={transactions.Count}, inventoryRows={inventory.Count}, shipmentRows={shipments.Count}, moneyOrderRows={moneyOrders.Count}, identityRows={identityChecks.Count}.");
        return 0;
    }

    private static async Task ProvisionDemoDataAsync(string directory, int? transactionCount)
    {
        var provisioner = new DemoDataProvisioner();
        var result = transactionCount is null
            ? await provisioner.ProvisionAsync(directory, GetDemoDataPassword())
            : await provisioner.ProvisionAsync(directory, GetDemoDataPassword(), transactionCount: transactionCount.Value);
        var already = result == DemoDataProvisioningResult.AlreadyProvisioned;
        var message = transactionCount is null
            ? (already
                ? "Verified the existing ApexPost demo dataset; no files were changed."
                : "Provisioned the ApexPost demo dataset in the explicitly selected directory.")
            : (already
                ? "Verified the existing synthetic 200-sale demo dataset; no files were changed."
                : "Provisioned explicitly synthetic demo JSON with 200 dated sales. Use --import-preview before the separate SQL import command.");
        await Console.Out.WriteLineAsync(message);
    }

    private static async Task ImportAsync(string mode, string directory)
    {
        var services = new ServiceCollection();
        services.AddSqlInfrastructure(BuildConfiguration());
        await using var provider = services.BuildServiceProvider();
        var importer = new JsonDataImporter(provider.GetRequiredService<IDbContextFactory<ApexPostDbContext>>());
        if (mode == "--import-preview")
        {
            var preview = await importer.PreviewAsync(directory);
            await Console.Out.WriteLineAsync($"Preview only. Fingerprint: {preview.Fingerprint}. Counts: {string.Join(", ", preview.SourceCounts.Select(item => $"{item.Key}={item.Value}"))}. No database changes made.");
            return;
        }

        var result = mode == "--import-audit-jsonl"
            ? await importer.ImportAuditLogAsync(directory)
            : await importer.ImportAsync(directory);
        await Console.Out.WriteLineAsync(
            $"Import complete. Already imported: {result.AlreadyImported}. Counts: {string.Join(", ", result.ImportedCounts.Select(item => $"{item.Key}={item.Value}"))}.");
    }

    private static IConfiguration BuildConfiguration() =>
        new ConfigurationBuilder()
            .AddUserSecrets("ApexPost.CounterPlatform-Development")
            .AddEnvironmentVariables()
            .Build();

    private static string GetSqlConnectionString(IConfiguration? configuration = null)
    {
        configuration ??= BuildConfiguration();
        var connectionString = Environment.GetEnvironmentVariable("APEXPOST_SQL_CONNECTION")
            ?? configuration.GetConnectionString("ApexPost");
        return !string.IsNullOrWhiteSpace(connectionString)
            ? connectionString
            : throw new InvalidOperationException(
                "The SQL Server connection string is not configured. Set ConnectionStrings:ApexPost with user-secrets or APEXPOST_SQL_CONNECTION.");
    }

    private static string GetDemoDataPassword()
    {
        var password = BuildConfiguration()["DemoData:Password"]
            ?? Environment.GetEnvironmentVariable("APEXPOST_DEMO_DATA_PASSWORD");
        return !string.IsNullOrWhiteSpace(password)
            ? password
            : throw new InvalidOperationException(
                "The local demo password is not configured. Set DemoData:Password with user-secrets or APEXPOST_DEMO_DATA_PASSWORD.");
    }

    private sealed record TestAccount(string Id, string Email, string Name, StaffRole Role, string Password);

    private static void EnsureLocalDevelopmentTarget(string connectionString)
    {
        var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT")
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        if (!string.Equals(environment, "Development", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Local test accounts can only be provisioned when the environment is Development.");
        }

        var connection = new SqlConnectionStringBuilder(connectionString);
        var developmentCatalog = string.Equals(connection.InitialCatalog, "ApexPostDb", StringComparison.OrdinalIgnoreCase)
            || connection.InitialCatalog.StartsWith("ApexPost_SqlIT_", StringComparison.OrdinalIgnoreCase);
        if (!string.Equals(connection.DataSource, @"(localdb)\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase)
            || !connection.IntegratedSecurity
            || !developmentCatalog)
        {
            throw new InvalidOperationException(
                "Local test accounts require Windows Authentication and the LocalDB instance (localdb)\\MSSQLLocalDB, using ApexPostDb or an ApexPost_SqlIT_* catalog.");
        }
    }

    private static TestAccount[] BuildTestAccounts(IConfiguration configuration)
    {
        TestAccount Create(string id, string email, string name, StaffRole role, string passwordKey)
        {
            var password = configuration[$"DevelopmentTestAccounts:{passwordKey}"];
            return !string.IsNullOrWhiteSpace(password)
                ? new TestAccount(id, email, name, role, password)
                : throw new InvalidOperationException(
                    $"Missing user-secret DevelopmentTestAccounts:{passwordKey}. Configure it with dotnet user-secrets for src/ApexPost.Web.");
        }

        return
        [
            Create("LOCALDEV-ADMIN", "local-admin@example.test", "Local development administrator", StaffRole.Administrator, "AdministratorPassword"),
            Create("LOCALDEV-MANAGER", "local-manager@example.test", "Local development branch manager", StaffRole.BranchManager, "BranchManagerPassword"),
            Create("LOCALDEV-AUDITOR", "local-auditor@example.test", "Local development auditor", StaffRole.Auditor, "AuditorPassword"),
            Create("LOCALDEV-CLERK", "local-clerk@example.test", "Local development counter clerk", StaffRole.CounterClerk, "CounterClerkPassword")
        ];
    }

    private static bool Matches(StaffEntity existing, TestAccount account, Branch branch) =>
        string.Equals(existing.Id, account.Id, StringComparison.OrdinalIgnoreCase)
        && string.Equals(existing.Email, account.Email, StringComparison.OrdinalIgnoreCase)
        && existing.Role == account.Role
        && existing.HomeBranchCode == branch.Code
        && existing.IsActive;

    private static async Task ProvisionLocalTestAccountsAsync(IConfiguration configuration)
    {
        EnsureLocalDevelopmentTarget(GetSqlConnectionString(configuration));

        var services = new ServiceCollection();
        services.AddApplication();
        services.AddSqlInfrastructure(configuration);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var branches = await scope.ServiceProvider.GetRequiredService<IBranchRepository>().GetAllAsync();
        var branch = branches
            .Where(candidate => candidate.IsActive)
            .OrderBy(candidate => candidate.Code.Value, StringComparer.Ordinal)
            .FirstOrDefault()
            ?? throw new InvalidOperationException("The migrated development database has no active branch.");
        var counters = await scope.ServiceProvider.GetRequiredService<ICounterRepository>()
            .GetByBranchAsync(branch.Code.Value);
        var counter = counters.OrderBy(candidate => candidate.Id, StringComparer.Ordinal).FirstOrDefault()
            ?? throw new InvalidOperationException($"The active branch {branch.Code.Value} has no counter.");

        foreach (var account in BuildTestAccounts(configuration))
        {
            await EnsureAccountAsync(scope.ServiceProvider, account, branch);
            await Console.Out.WriteLineAsync(
                $"Verified SQL-backed local test account: {account.Email} ({account.Role}), branch {branch.Code.Value}, counter {counter.Id}.");
        }
    }

    private static async Task EnsureAccountAsync(IServiceProvider services, TestAccount account, Branch branch)
    {
        var staffService = services.GetRequiredService<StaffService>();
        var authenticationService = services.GetRequiredService<StaffAuthenticationService>();
        var existing = (await staffService.GetAllAsync()).FirstOrDefault(member =>
            string.Equals(member.Id, account.Id, StringComparison.OrdinalIgnoreCase)
            || string.Equals(member.Email, account.Email, StringComparison.OrdinalIgnoreCase));
        if (existing is null)
        {
            await staffService.CreateAsync(account.Id, account.Name, account.Email, account.Role, branch.Code.Value, account.Password);
        }
        else if (!Matches(existing, account, branch))
        {
            throw new InvalidOperationException(
                $"The existing local account {account.Email} does not match the expected active test account; no credentials were changed.");
        }

        var authenticated = await authenticationService.AuthenticateAsync(account.Email, account.Password);
        if (authenticated is null && existing is not null)
        {
            await ResetCredentialAsync(services, account);
            authenticated = await authenticationService.AuthenticateAsync(account.Email, account.Password);
        }

        if (authenticated is null
            || authenticated.Role != account.Role
            || !string.Equals(authenticated.BranchCode, branch.Code.Value, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"SQL-backed authentication verification failed for {account.Email}; no existing credentials were changed.");
        }
    }

    private static async Task ResetCredentialAsync(IServiceProvider services, TestAccount account)
    {
        var db = services.GetRequiredService<ApexPostDbContext>();
        var hasher = services.GetRequiredService<IStaffPasswordHasher>();
        var credential = new StaffCredential(account.Id, hasher.HashPassword(account.Password));
        var current = await db.StaffCredentials.SingleOrDefaultAsync(item => item.StaffId == account.Id);
        if (current is null)
        {
            db.StaffCredentials.Add(credential);
        }
        else
        {
            db.StaffCredentials.Update(credential);
        }

        await db.SaveChangesAsync();
    }
}
