using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using System.Text.RegularExpressions;
using PocketRankingsTournament.Models;
using PocketRankingsTournament.Security;
using PocketRankingsTournament.Services;

namespace PocketRankingsTournament.Controllers;

public sealed class PlayerAccessController : Controller
{
    public const string PlayerSessionClaim = "pocketrankings:tournament:player_session";
    private readonly TournamentPlayerAccessOptions options;
    private readonly TournamentPlayerIdentityVerifier verifier;
    private readonly IPlayerRegistrationStore registrations;
    private readonly ILogger<PlayerAccessController> logger;

    // Keeps player sign-in and registration separate from every organizer authorization policy.
    public PlayerAccessController(TournamentPlayerAccessOptions options, TournamentPlayerIdentityVerifier verifier, IPlayerRegistrationStore registrations, ILogger<PlayerAccessController> logger)
    {
        this.options = options;
        this.verifier = verifier;
        this.registrations = registrations;
        this.logger = logger;
    }

    [HttpPost("/tournaments/{eventId:guid}/competitions/{competitionId:guid}/register")]
    [ValidateAntiForgeryToken]
    // Starts with a server-owned event/competition state so Account never chooses a registration target.
    public async Task<IActionResult> Start(Guid eventId, Guid competitionId, CancellationToken cancellationToken)
    {
        if (!options.Enabled || options.ValidationError is not null) return NotFound();
        var result = await registrations.StartAsync(eventId, competitionId, cancellationToken);
        if (!result.Succeeded || result.State is null)
        {
            TempData["RegistrationError"] = result.Message;
            return RedirectToAction("Details", "Tournaments", new { id = eventId, competitionId });
        }
        var destination = QueryHelpers.AddQueryString(options.AccountConnectUrl, new Dictionary<string, string?>
        {
            ["product"] = "tournament",
            ["installation"] = options.InstallationKey,
            ["state"] = result.State
        });
        return Redirect(destination);
    }

    [HttpPost("/player-access/complete")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    // Trusts no browser identity fields: the Account signature and one-time local state supply every binding.
    public async Task<IActionResult> Complete(PlayerRegistrationCallbackInput input, CancellationToken cancellationToken)
    {
        var token = input.Token.Trim();
        var state = input.State.Trim();
        if (!Regex.IsMatch(state, "^[A-Za-z0-9_-]{43}$", RegexOptions.CultureInvariant)
            || !verifier.TryVerify(token, DateTimeOffset.UtcNow, out var identity))
        {
            logger.LogWarning("Tournament player registration rejected an invalid Account proof.");
            return View("Problem");
        }
        var result = await registrations.CompleteAsync(identity, state, cancellationToken);
        if (!result.Succeeded || result.PersonId is null || result.SessionHandle is null || result.DisplayName is null)
        {
            logger.LogWarning("Tournament player registration could not commit: {Reason}", result.Message);
            return View("Problem");
        }
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, result.PersonId.Value.ToString()),
            new Claim(ClaimTypes.Name, result.DisplayName),
            new Claim(PlayerSessionClaim, result.SessionHandle),
            new Claim("identity_source", "pocketrankings-account")
        };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        TempData["RegistrationNotice"] = result.Message;
        return RedirectToAction(nameof(MyRegistrations));
    }

    [Authorize(Policy = TournamentPolicies.PlayerAccess)]
    [HttpGet("/player/registrations")]
    // Shows only rows reachable through the current product-local session hash.
    public async Task<IActionResult> MyRegistrations(CancellationToken cancellationToken)
    {
        var handle = User.FindFirstValue(PlayerSessionClaim);
        if (string.IsNullOrWhiteSpace(handle)) return Challenge();
        return View(await registrations.GetRegistrationsAsync(handle, cancellationToken));
    }

    [Authorize(Policy = TournamentPolicies.PlayerAccess)]
    [HttpPost("/player/logout")]
    [ValidateAntiForgeryToken]
    // Revokes Tournament's session without changing the person's shared Account session.
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var handle = User.FindFirstValue(PlayerSessionClaim);
        if (!string.IsNullOrWhiteSpace(handle)) await registrations.RevokeSessionAsync(handle, cancellationToken);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Tournaments");
    }
}
