using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace PocketRankingsTournament.Services;

// Distinguishes a live web process from a Tournament installation that can actually reach its durable database.
public sealed class TournamentReadinessCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    // Executes the smallest possible database round trip without returning connection details or schema data.
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT EXISTS (SELECT 1 FROM core.schema_migrations WHERE migration_name='008_player_profile_projection')");
            command.CommandTimeout = 2;
            return await command.ExecuteScalarAsync(cancellationToken) is true
                ? HealthCheckResult.Healthy("Tournament database is reachable.")
                : HealthCheckResult.Unhealthy("Tournament schema is unavailable.");
        }
        catch (Exception exception) when (exception is NpgsqlException or TimeoutException or OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy("Tournament database is unavailable.");
        }
    }
}
