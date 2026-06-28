namespace CS2Observability.Utils;

public static class HttpListenerHelper
{
    /// <summary>
    /// Builds an HttpListener prefix. On Linux, 0.0.0.0 is not supported — use * for all interfaces.
    /// </summary>
    public static string BuildPrefix(string bindAddress, int port)
    {
        var host = bindAddress.Trim();

        if (host is "" or "0.0.0.0" or "::" or "::0")
        {
            host = "*";
        }

        return $"http://{host}:{port}/";
    }
}
