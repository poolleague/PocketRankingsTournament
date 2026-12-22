using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Npgsql;
using PocketRankingsTournament.Controllers;
using PocketRankingsTournament.Services;

namespace PocketRankingsTournament.Security;

// Cookie claims are rebuilt from the local session. An entitlement claim exists only for a freshly allowed protected request.
public static class OrganizerCookieValidation
{
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        var current = context.Principal;
        if (current is null) { context.RejectPrincipal(); return; }
        var services = context.HttpContext.RequestServices;
        var environment = services.GetRequiredService<IHostEnvironment>();
        if (environment.IsDevelopment() && current.HasClaim("identity_source", "fictional-development-only")) return;
        var cancellationToken = context.HttpContext.RequestAborted;
        var playerHandle = current.FindFirstValue(PlayerAccessController.PlayerSessionClaim);
        if (current.HasClaim("identity_source", "pocketrankings-account") && !string.IsNullOrWhiteSpace(playerHandle))
        {
            var registrations = services.GetRequiredService<IPlayerRegistrationStore>();
            var player = await registrations.ValidateSessionAsync(playerHandle, cancellationToken);
            if (player is not null)
            {
                // Rebuild the player claims as well, so even stale cookie claims cannot carry organizer authority.
                context.ReplacePrincipal(new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, player.PersonId.ToString("D")),
                    new Claim(ClaimTypes.Name, player.DisplayName),
                    new Claim(PlayerAccessController.PlayerSessionClaim, playerHandle),
                    new Claim("identity_source", "pocketrankings-account")
                }, CookieAuthenticationDefaults.AuthenticationScheme)));
                return;
            }
            await RejectAndClearAsync(context);
            return;
        }

        var handle = current.FindFirstValue(OrganizerAccessController.SessionClaim);
        if (!current.HasClaim("identity_source", OrganizerAccessController.IdentitySource) || string.IsNullOrWhiteSpace(handle) ||
            !services.GetRequiredService<TournamentOrganizerAccessOptions>().Enabled)
        {
            await RejectAndClearAsync(context);
            return;
        }
        try
        {
            var store = services.GetRequiredService<OrganizerSessionStore>();
            var session = await store.ValidateAsync(handle, cancellationToken);
            if (session is null) { await RejectAndClearAsync(context); return; }
            var policies = context.HttpContext.GetEndpoint()?.Metadata.GetOrderedMetadata<IAuthorizeData>() ?? [];
            var protectedOperation = policies.Any(item => item.Policy is TournamentPolicies.ViewOperations or TournamentPolicies.ManageTournaments
                or TournamentPolicies.RecordScores or TournamentPolicies.ManageAccess);
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier,session.PersonId.ToString("D")), new(ClaimTypes.Name,session.DisplayName),
                new(ClaimTypes.Role,TournamentRoles.Owner), new("identity_source",OrganizerAccessController.IdentitySource),
                new(OrganizerAccessController.SessionClaim,handle)
            };
            if (protectedOperation)
            {
                var access = services.GetRequiredService<OrganizerAccessClient>();
                var decision = await access.CheckAsync(session.PersonId, session.HandoffId, session.Generation, cancellationToken);
                if (decision == OrganizerDecision.Denied)
                {
                    await store.RevokeAsync(handle, cancellationToken);
                    await RejectAndClearAsync(context);
                    return;
                }
                if (decision != OrganizerDecision.Allowed)
                {
                    context.RejectPrincipal();
                    return;
                }
                claims.Add(new(TournamentClaimTypes.Entitlement, "active"));
                claims.Add(new(TournamentClaimTypes.EntitlementExpiresAt, DateTimeOffset.UtcNow.AddMinutes(1).ToString("O")));
            }
            context.ReplacePrincipal(new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        }
        catch (Exception exception) when (exception is NpgsqlException or TimeoutException or OperationCanceledException)
        {
            context.RejectPrincipal();
        }
    }

    private static async Task RejectAndClearAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
