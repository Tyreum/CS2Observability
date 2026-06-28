namespace CS2Observability.Models;

public static class PluginConstants
{
    public const string MetricPrefix = "cs2_";
    public const int DefaultHttpPort = 9101;
    public const string DefaultBindAddress = "*";
    public const int DefaultRefreshIntervalSeconds = 1;
    public const int DefaultMaxEventHistory = 100;
    public const string ConfigFileName = "CS2Observability.json";
    public const string ModuleVersion = "1.0.0";
}
