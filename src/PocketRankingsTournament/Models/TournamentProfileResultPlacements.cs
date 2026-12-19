namespace PocketRankingsTournament.Models;

// Extends podium placements to every eliminated entrant without changing the existing public podium view.
public static class TournamentProfileResultPlacements
{
    public static IReadOnlyList<CompetitionPlacement> Calculate(Competition competition)
    {
        var podium = TournamentPlacements.Calculate(competition);
        if (competition.Format == CompetitionFormat.RoundRobin || podium.Count == 0)
            return podium;

        var placements = podium.Take(2).ToList();
        var placed = placements.Select(item => item.Entrant.Id).ToHashSet();
        var eliminationBracket = competition.Format == CompetitionFormat.DoubleElimination ? "Elimination" : "Winners";
        var rounds = competition.Rounds.SelectMany(round => round.Matches)
            .Where(match => match.Bracket == eliminationBracket && match.Status == MatchStatus.Complete
                && match.EntrantOne is not null && match.EntrantTwo is not null && match.WinnerId.HasValue)
            .GroupBy(match => match.Round)
            .OrderByDescending(round => round.Key);

        foreach (var round in rounds)
        {
            // Entrants eliminated at the same stage share a place, e.g. two semifinal losers share third.
            var place = placements.Count + 1;
            foreach (var match in round)
            {
                var loser = match.WinnerId == match.EntrantOne!.Id ? match.EntrantTwo! : match.EntrantOne;
                if (placed.Add(loser.Id))
                    placements.Add(new CompetitionPlacement(place, loser, $"Place {place}"));
            }
        }

        return placements;
    }
}
