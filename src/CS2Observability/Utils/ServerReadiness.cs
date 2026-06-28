using CounterStrikeSharp.API;
using CounterStrikeSharp.API.Core;

namespace CS2Observability.Utils;

public static class ServerReadiness
{
    public static bool IsGameReady()
    {
        try
        {
            _ = Server.MaxPlayers;
            return true;
        }
        catch (NativeException)
        {
            return false;
        }
    }
}
