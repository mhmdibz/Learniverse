using Learniverse.API;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Learniverse.IntegrationTests;

public sealed class ApiIntegrationTestFactory : WebApplicationFactory<Program>
{
    public const string TestPaymobHmacSecret =
        "integration-tests-paymob-hmac-secret";

    private const string DatabaseName = "Learniverse_IntegrationTests";
    private const string RedisConnectionString =
        "localhost:6379,defaultDatabase=15,abortConnect=false";

    private readonly string _connectionString = BuildConnectionString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = _connectionString,
                    ["ConnectionStrings:Redis"] = RedisConnectionString,
                    ["Jwt:SecretKey"] =
                        "Learniverse_Integration_Test_Signing_Key_123!",
                    ["Jwt:Issuer"] = "learniverse-integration-tests",
                    ["Jwt:Audience"] = "learniverse-integration-tests",
                    ["Jwt:ExpirationMinutes"] = "5",
                    ["BootstrapAdmin:Email"] =
                        "integration-admin@learniverse.invalid",
                    ["BootstrapAdmin:Password"] =
                        "IntegrationTest_Admin_123!",
                    ["Paymob:HmacSecret"] = TestPaymobHmacSecret
                });
        });
    }

    public async Task WaitForSqlServerAsync(
        CancellationToken cancellationToken = default)
    {
        var masterConnectionString =
            new SqlConnectionStringBuilder(_connectionString)
            {
                InitialCatalog = "master",
                ConnectTimeout = 1
            }.ConnectionString;

        const int attempts = 60;

        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                await using var connection =
                    new SqlConnection(masterConnectionString);

                await connection.OpenAsync(cancellationToken);
                return;
            }
            catch (SqlException)
            {
                if (attempt == attempts)
                {
                    break;
                }

                await Task.Delay(
                    TimeSpan.FromSeconds(1),
                    cancellationToken);
            }
        }

        throw new TimeoutException(
            "SQL Server did not become ready within two minutes. " +
            "Check the learniverse-sqlserver Docker container.");
    }

    private static string BuildConnectionString()
    {
        const string passwordEnvironmentVariable =
            "LEARNIVERSE_SQL_SA_PASSWORD";
        var password = Environment.GetEnvironmentVariable(
            passwordEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(password))
        {
            var repositoryRoot = FindRepositoryRoot();
            var envFilePath = Path.Combine(repositoryRoot, ".env");

            if (!File.Exists(envFilePath))
            {
                throw new FileNotFoundException(
                    "Set LEARNIVERSE_SQL_SA_PASSWORD or provide it in the local .env file.",
                    envFilePath);
            }

            const string passwordKey = "LEARNIVERSE_SQL_SA_PASSWORD=";
            var passwordLine = File.ReadLines(envFilePath)
                .FirstOrDefault(line => line.StartsWith(
                    passwordKey,
                    StringComparison.Ordinal));

            password = passwordLine?[passwordKey.Length..].Trim();
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "LEARNIVERSE_SQL_SA_PASSWORD is missing from the environment and local .env file.");
        }

        var connectionString = new SqlConnectionStringBuilder
        {
            DataSource = "127.0.0.1,14333",
            InitialCatalog = DatabaseName,
            UserID = "sa",
            Password = password,
            Encrypt = true,
            TrustServerCertificate = true,
            ConnectTimeout = 5
        };

        return connectionString.ConnectionString;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Learniverse.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not find the Learniverse repository root.");
    }
}
