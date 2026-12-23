using Npgsql;

namespace PocketRankingsTournament.Services;

public sealed class PostgresSchemaInitializer : IHostedService
{
    private readonly NpgsqlDataSource _dataSource;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<PostgresSchemaInitializer> _logger;

    // Applies the checked-in schema through the one-shot migration command or the Development hosted initializer.
    public PostgresSchemaInitializer(
        NpgsqlDataSource dataSource,
        IWebHostEnvironment environment,
        ILogger<PostgresSchemaInitializer> logger)
    {
        _dataSource = dataSource;
        _environment = environment;
        _logger = logger;
    }

    internal static async Task ApplyAsync(string connectionString,string contentRoot,CancellationToken cancellationToken)
    {
        await using var source = NpgsqlDataSource.Create(connectionString);
        await ApplyFilesAsync(source,contentRoot,cancellationToken);
    }

    // Applies every checked-in contract in stable order before any request can use a partially upgraded database.
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var count = await ApplyFilesAsync(_dataSource,_environment.ContentRootPath,cancellationToken);
        _logger.LogInformation("Tournament PostgreSQL schema contract is ready at {MigrationCount} migrations", count);
    }

    private static async Task<int> ApplyFilesAsync(NpgsqlDataSource source,string contentRoot,CancellationToken cancellationToken)
    {
        var databasePath = Path.Combine(contentRoot, "Database");
        var migrationPaths = Directory.GetFiles(databasePath, "*.sql").OrderBy(path => path, StringComparer.Ordinal).ToArray();
        foreach (var path in migrationPaths)
        {
            // Checked-in migrations are idempotent and ordered by filename so a new client can safely initialize from zero.
            var sql = await File.ReadAllTextAsync(path, cancellationToken);
            await using var command = source.CreateCommand(sql);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        return migrationPaths.Length;
    }

    // The initializer owns no background work after startup, so shutdown intentionally has nothing to drain.
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
