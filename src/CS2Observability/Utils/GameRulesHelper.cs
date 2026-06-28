using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;

namespace CS2Observability.Utils;

public static class GameRulesHelper
{
    public static CCSGameRules? GetGameRules()
    {
        var proxy = Utilities
            .FindAllEntitiesByDesignerName<CCSGameRulesProxy>("cs_gamerules")
            .FirstOrDefault();

        return proxy?.GameRules;
    }

    public static int GetCurrentRound()
    {
        return GetGameRules()?.TotalRoundsPlayed ?? 0;
    }

    public static (int ScoreCt, int ScoreT) GetTeamScores()
    {
        var scoreCt = 0;
        var scoreT = 0;

        foreach (var team in Utilities.FindAllEntitiesByDesignerName<CCSTeam>("cs_team_manager"))
        {
            if (team is null || !team.IsValid)
            {
                continue;
            }

            switch (team.TeamNum)
            {
                case (int)CsTeam.CounterTerrorist:
                    scoreCt = team.Score;
                    break;
                case (int)CsTeam.Terrorist:
                    scoreT = team.Score;
                    break;
            }
        }

        return (scoreCt, scoreT);
    }
}
