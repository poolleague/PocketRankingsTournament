using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PocketRankingsTournament.Security;
using PocketRankingsTournament.Services;

namespace PocketRankingsTournament.Controllers;

// Gives Owners visibility and an audited exception recovery path without making normal delivery manual.
[Authorize(Policy = TournamentPolicies.ManageAccess)]
[Route("organizer/integrations/player-profile")]
public sealed class ProfileProjectionController(IProfileProjectionStore projections) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await projections.GetStatusAsync(cancellationToken));

    [HttpPost("requeue")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Requeue(string reason, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
        {
            TempData["Error"] = "A reason of 1–500 characters is required to requeue deliveries.";
            return RedirectToAction(nameof(Index));
        }
        var count = await projections.RequeueNeedsAttentionAsync(User.Identity?.Name ?? TournamentRoles.Owner, reason, cancellationToken);
        TempData["Notice"] = count == 0 ? "No deliveries needed attention." : $"{count} deliveries were requeued.";
        return RedirectToAction(nameof(Index));
    }
}
