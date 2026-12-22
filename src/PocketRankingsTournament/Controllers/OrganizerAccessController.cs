using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Npgsql;
using PocketRankingsTournament.Security;
using PocketRankingsTournament.Services;

namespace PocketRankingsTournament.Controllers;

// A browser-bound challenge prevents login CSRF without placing a usable state or proof in a redirect URL.
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class OrganizerAccessController(TournamentOrganizerAccessOptions options,
    TournamentOrganizerIdentityVerifier verifier, OrganizerAccessClient access, IServiceProvider services) : Controller
{
    public const string SessionClaim = "pocketrankings:tournament:organizer_session";
    public const string IdentitySource = "pocketrankings-account-organizer";
    private string StateCookie => options.Development ? "PocketRankingsOrganizer.State" : "__Host-PocketRankingsOrganizer-State";

    [AllowAnonymous]
    [HttpGet("/organizer-access")]
    public IActionResult Index() => View(options.Enabled);

    [AllowAnonymous]
    [HttpPost("/organizer-access/start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(CancellationToken cancellationToken)
    {
        if (!options.Enabled) return NotFound();
        var store = services.GetRequiredService<OrganizerSessionStore>();
        var secret = await store.StartAsync(cancellationToken);
        Response.Cookies.Append(StateCookie, secret, StateCookieOptions());
        return Redirect(QueryHelpers.AddQueryString(options.ConnectUrl, new Dictionary<string,string?>
        {
            ["installation"] = options.Installation,
            ["state"] = OrganizerAccessSecurity.Challenge(secret)
        }));
    }

    [AllowAnonymous]
    [HttpPost("/organizer-access/complete")]
    [RequestSizeLimit(16384)]
    public async Task<IActionResult> Complete([FromForm] string token, [FromForm] string state, CancellationToken cancellationToken)
    {
        if (!options.Enabled) return NotFound();
        var secret = Request.Cookies[StateCookie] ?? "";
        Response.Cookies.Delete(StateCookie, StateCookieOptions());
        if (!OrganizerAccessSecurity.MatchesChallenge(secret, state) ||
            !verifier.TryVerify(token ?? "", state, DateTimeOffset.UtcNow, out var identity)) return View("Unavailable");
        if (await access.CheckAsync(identity.PersonId, identity.HandoffId, identity.Generation, cancellationToken) != OrganizerDecision.Allowed)
            return View("Unavailable");
        var store = services.GetRequiredService<OrganizerSessionStore>();
        var handle = await store.CompleteAsync(identity, secret, cancellationToken);
        if (handle is null) return View("Unavailable");
        var claims = new[] { new Claim(SessionClaim,handle), new Claim("identity_source",IdentitySource) };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims,CookieAuthenticationDefaults.AuthenticationScheme)),
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8) });
        return RedirectToAction("Index", "Organizer");
    }

    // SameSite=Lax is sufficient for sibling HTTPS installations on the approved parent domain.
    private CookieOptions StateCookieOptions() => new()
    {
        Path = "/", HttpOnly = true, Secure = !options.Development || Request.IsHttps,
        SameSite = SameSiteMode.Lax, MaxAge = TimeSpan.FromMinutes(10), IsEssential = true
    };
}
