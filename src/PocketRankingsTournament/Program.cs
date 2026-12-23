using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using PocketRankingsTournament.Controllers;
using PocketRankingsTournament.Security;
using PocketRankingsTournament.Services;

namespace PocketRankingsTournament;

public class Program
{
    public static async Task Main(string[] args)
    {
        if (args is ["--migrate-database"])
        {
            await DatabaseRoleSecurity.MigrateAsync(connection => PostgresSchemaInitializer.ApplyAsync(connection, AppContext.BaseDirectory, CancellationToken.None));
            return;
        }
        var builder = WebApplication.CreateBuilder(args);
        ProductionHostingSecurity.AddSecretFiles(builder.Configuration);
        using var hostingSecurity = ProductionHostingSecurity.Configure(builder, "pocketrankings-tournament");
        if (!builder.Environment.IsDevelopment())
        {
            ProductionHostingSecurity.RequireHashKey(builder.Configuration, "Privacy:SuppressionHashKey");
            if (builder.Configuration.GetValue<bool>("PlayerAccess:Enabled"))
                ProductionHostingSecurity.RequireDistinctHashKeys(builder.Configuration, "Privacy:SuppressionHashKey", "PlayerAccess:HashKey");
            if (builder.Configuration.GetValue<bool>("PrivacyReceiver:Enabled") || builder.Configuration.GetValue<bool>("PlayerAccess:Enabled"))
                ProductionHostingSecurity.RequireRsaKey(builder.Configuration, "AccountIdentity:PublicKeyPem", privateKey: false);
            if (builder.Configuration.GetValue<bool>("PlayerProfileProjection:Enabled"))
                ProductionHostingSecurity.RequireRsaKey(builder.Configuration, "PlayerProfileProjection:PrivateKeyPem", privateKey: true);
            builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
        }

        builder.Services.AddControllersWithViews();
        builder.Services.AddSingleton<TournamentPlayerAccessOptions>();
        builder.Services.AddSingleton<TournamentPlayerAccessSecurity>();
        builder.Services.AddSingleton<TournamentPlayerIdentityVerifier>();
        builder.Services.AddSingleton<TournamentOrganizerAccessOptions>();
        builder.Services.AddSingleton<OrganizerAccessSecurity>();
        builder.Services.AddSingleton<TournamentOrganizerIdentityVerifier>();
        builder.Services.AddSingleton<OrganizerAccessClient>();
        builder.Services.AddHttpClient("OrganizerAccess", client => client.Timeout = TimeSpan.FromSeconds(4))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        builder.Logging.AddFilter("System.Net.Http.HttpClient.OrganizerAccess", LogLevel.Warning);
        builder.Services.AddSingleton<TournamentProfileProjectionOptions>();
        builder.Services.AddSingleton<TournamentProfileProjectionSigner>();
        builder.Services.AddHttpClient("PlayerProfileProjection", client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = builder.Environment.IsDevelopment()
                    ? "PocketRankingsTournament.Development"
                    : "__Host-PocketRankingsTournament";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = false;
                options.LoginPath = builder.Environment.IsDevelopment() && !builder.Configuration.GetValue<bool>("OrganizerAccess:Enabled")
                    ? "/development/access" : "/organizer-access";
                options.AccessDeniedPath = "/access-denied";
                options.Events.OnValidatePrincipal = OrganizerCookieValidation.ValidateAsync;
            });
        builder.Services.AddAntiforgery(options =>
        {
            options.Cookie.Name = builder.Environment.IsDevelopment()
                ? "PocketRankingsTournament.Development.CSRF"
                : "__Host-PocketRankingsTournament-CSRF";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest
                : CookieSecurePolicy.Always;
        });
        builder.Services.AddAuthorization(options => TournamentAuthorization.Configure(options));
        builder.Services.AddSingleton<BracketBuilder>();
        builder.Services.AddSingleton<LiveLinkRevealStore>();
        var privacyKey = builder.Configuration["Privacy:SuppressionHashKey"];
        var accountPublicKey = builder.Configuration["AccountIdentity:PublicKeyPem"];
        var installationKey = builder.Configuration["Installation:Key"];
        var privacyReceiverEnabled = builder.Configuration.GetValue<bool>("PrivacyReceiver:Enabled");
        if (!builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(privacyKey))
            throw new InvalidOperationException("Privacy:SuppressionHashKey is required outside Development.");
        if (privacyReceiverEnabled && (string.IsNullOrWhiteSpace(accountPublicKey) || string.IsNullOrWhiteSpace(installationKey)))
            throw new InvalidOperationException("AccountIdentity:PublicKeyPem and Installation:Key are required when the privacy receiver is enabled.");
        builder.Services.AddSingleton(new TournamentPrivacy(privacyKey ?? "development-only-tournament-privacy-key"));
        builder.Services.AddSingleton<PrivacyDirectiveVerifier>();
        builder.Services.AddSingleton<PrivacyReceiptSigner>();
        builder.Services.AddHealthChecks();

        var connectionString = builder.Configuration.GetConnectionString("TournamentDatabase");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            // One data source owns the connection pool; repositories must not create per-request pools.
            builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));
            if (builder.Environment.IsDevelopment()) builder.Services.AddHostedService<PostgresSchemaInitializer>();
            builder.Services.AddScoped<ITournamentStore, PostgresTournamentStore>();
            builder.Services.AddScoped<IPlayerRegistrationStore, PostgresPlayerRegistrationStore>();
            builder.Services.AddScoped<OrganizerSessionStore>();
            builder.Services.AddScoped<IProfileProjectionStore, PostgresProfileProjectionStore>();
            builder.Services.AddHostedService<ProfileProjectionDeliveryWorker>();
            builder.Services.AddHealthChecks().AddCheck<TournamentReadinessCheck>("tournament_database", tags: new[] { "ready" }, timeout: TimeSpan.FromSeconds(3));
        }
        else if (builder.Environment.IsDevelopment())
        {
            // The fictional store keeps local design and automated work usable without pretending to be Production persistence.
            builder.Services.AddSingleton<ITournamentStore, DevelopmentTournamentStore>();
            builder.Services.AddSingleton<IPlayerRegistrationStore, DisabledPlayerRegistrationStore>();
            builder.Services.AddSingleton<IProfileProjectionStore, DisabledProfileProjectionStore>();
        }
        else
        {
            // A deployed installation must never appear healthy while silently serving fictional in-memory data.
            throw new InvalidOperationException("ConnectionStrings:TournamentDatabase is required outside Development.");
        }

        var organizerOptions = new TournamentOrganizerAccessOptions(builder.Configuration, builder.Environment);
        if (organizerOptions.ValidationError is { } organizerError) throw new InvalidOperationException(organizerError);
        if (organizerOptions.Enabled)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new InvalidOperationException("Organizer access requires the isolated Tournament PostgreSQL database.");
            ProductionHostingSecurity.RequireHashKey(builder.Configuration, "OrganizerAccess:HashKey");
            ProductionHostingSecurity.RequireRsaKey(builder.Configuration, "AccountIdentity:PublicKeyPem", privateKey: false);
            ProductionHostingSecurity.RequireRsaKey(builder.Configuration, "OrganizerAccess:PrivateKeyPem", privateKey: true);
            if (!builder.Environment.IsDevelopment() || !string.IsNullOrWhiteSpace(privacyKey))
                ProductionHostingSecurity.RequireDistinctHashKeys(builder.Configuration, "Privacy:SuppressionHashKey", "OrganizerAccess:HashKey");
            if (builder.Configuration.GetValue<bool>("PlayerAccess:Enabled"))
                ProductionHostingSecurity.RequireDistinctHashKeys(builder.Configuration, "PlayerAccess:HashKey", "OrganizerAccess:HashKey");
            using var organizerKey = System.Security.Cryptography.RSA.Create();
            using var identityKey = System.Security.Cryptography.RSA.Create();
            organizerKey.ImportFromPem(organizerOptions.PrivateKeyPem);
            identityKey.ImportFromPem(organizerOptions.PublicKeyPem);
            if (organizerKey.ExportSubjectPublicKeyInfo().SequenceEqual(identityKey.ExportSubjectPublicKeyInfo()))
                throw new InvalidOperationException("The installation signing key must be distinct from Account's identity key.");
            if (builder.Configuration.GetValue<bool>("PlayerProfileProjection:Enabled"))
            {
                using var projectionKey = System.Security.Cryptography.RSA.Create();
                projectionKey.ImportFromPem(builder.Configuration["PlayerProfileProjection:PrivateKeyPem"]!);
                if (organizerKey.ExportSubjectPublicKeyInfo().SequenceEqual(projectionKey.ExportSubjectPublicKeyInfo()))
                    throw new InvalidOperationException("Organizer and Profile projection signing keys must be distinct.");
            }
        }

        if (privacyReceiverEnabled && string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Privacy receiving requires the isolated Tournament PostgreSQL database.");
        if (!builder.Environment.IsDevelopment())
            await DatabaseRoleSecurity.VerifyRuntimeAsync(connectionString!);
        var app = builder.Build();
        _ = app.Services.GetRequiredService<PrivacyReceiptSigner>();
        if (hostingSecurity is not null) ProductionHostingSecurity.VerifyKeyRing(app.Services);
        var playerAccess = app.Services.GetRequiredService<TournamentPlayerAccessOptions>();
        if (playerAccess.ValidationError is { } playerAccessError) throw new InvalidOperationException(playerAccessError);
        if (playerAccess.Enabled && string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Player registration requires the isolated Tournament PostgreSQL database.");
        var profileProjection = app.Services.GetRequiredService<TournamentProfileProjectionOptions>();
        if (profileProjection.ValidationError is { } profileProjectionError) throw new InvalidOperationException(profileProjectionError);
        if (profileProjection.Enabled && string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Player Profile projection requires the isolated Tournament PostgreSQL database.");

        // Configure the HTTP request pipeline.
        app.UseForwardedHeaders();
        if (!app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler("/Home/Error");
            // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
            app.UseHsts();
            // Local Compose is intentionally HTTP-only; a future approved Caddy phase terminates public TLS.
            app.UseHttpsRedirection();
        }
        app.Use(async (context, next) =>
        {
            // These headers keep organizer data out of embedding/referrer channels without weakening the public bracket surface.
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            // Chromium applies form-action to POST redirects. Permit only the registered Account origin
            // from the public registration or Organizer sign-in pages that initiate a handoff.
            var formActions = "'self'";
            if (organizerOptions.Enabled && context.Request.Path.Equals("/organizer-access", StringComparison.OrdinalIgnoreCase))
                formActions += " " + new Uri(organizerOptions.ConnectUrl).GetLeftPart(UriPartial.Authority);
            if (playerAccess.Enabled && context.Request.Path.StartsWithSegments("/tournaments"))
                formActions += " " + new Uri(playerAccess.AccountConnectUrl).GetLeftPart(UriPartial.Authority);
            context.Response.Headers["Content-Security-Policy"] = $"default-src 'self'; img-src 'self' data:; style-src 'self'; script-src 'self'; form-action {formActions}; frame-ancestors 'none'; base-uri 'self'";
            await next();
        });

        app.UseStaticFiles();
        app.UseRouting();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Home}/{action=Index}/{id?}");

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = WriteHealthAsync
        });
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = WriteHealthAsync
        });
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = WriteHealthAsync
        });

        app.Run();
    }

    // Returns a bounded product-local health document without exception or connection-string details.
    private static Task WriteHealthAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsJsonAsync(new
        {
            status = report.Status == HealthStatus.Healthy ? "healthy" : "unhealthy",
            product = "tournament"
        });
    }
}
