using Dalamud.Configuration;

namespace ChatWatch;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    /// <summary>Only show tells this character received.</summary>
    public bool IncomingOnly { get; set; }

    /// <summary>0 = all time, otherwise number of days back.</summary>
    public int RangeDays { get; set; } = 7;
}
