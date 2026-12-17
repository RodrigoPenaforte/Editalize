using Editalize.Shared.Kernel;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Editalize.Api.Health;

public sealed class SqlServerHealthCheck : IHealthCheck
{
    private readonly string? _connectionString;
    private readonly ILogger<SqlServerHealthCheck> _logger;

    public SqlServerHealthCheck(IConfiguration configuration, ILogger<SqlServerHealthCheck> logger)
    {
        _connectionString = configuration.GetConnectionString(ConnectionStrings.EditalizeDb);
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_connectionString))
        {
            return HealthCheckResult.Unhealthy("A connection string EditalizeDb não está configurada.");
        }

        try
        {
            await using var connection = new SqlConnection(_connectionString);
            await connection.OpenAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Falha ao conectar no SQL Server.");
            return HealthCheckResult.Unhealthy("Não foi possível conectar ao SQL Server.");
        }
    }
}
