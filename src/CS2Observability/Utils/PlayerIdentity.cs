using CounterStrikeSharp.API.Core;
using CounterStrikeSharp.API.Modules.Utils;
using CS2Observability.Models;
using CsTeam = CS2Observability.Models.CsTeam;

namespace CS2Observability.Utils;

public static class PlayerIdentity
{
    public static ulong ResolveSteamId(CCSPlayerController controller)
    {
        var steamId = controller.SteamID;
        if (steamId == 0)
        {
            steamId = (ulong)(controller.UserId ?? 0);
        }

        return steamId;
    }

    public static CsTeam MapTeam(CounterStrikeSharp.API.Modules.Utils.CsTeam team) => team switch
    {
        CounterStrikeSharp.API.Modules.Utils.CsTeam.Spectator => CsTeam.Spectator,
        CounterStrikeSharp.API.Modules.Utils.CsTeam.Terrorist => CsTeam.Terrorist,
        CounterStrikeSharp.API.Modules.Utils.CsTeam.CounterTerrorist => CsTeam.CounterTerrorist,
        _ => CsTeam.Unknown
    };

    public static string TeamLabel(CsTeam team) => team switch
    {
        CsTeam.CounterTerrorist => "CT",
        CsTeam.Terrorist => "T",
        CsTeam.Spectator => "Spectator",
        _ => "Unknown"
    };
}
