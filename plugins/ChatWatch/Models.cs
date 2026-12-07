using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChatWatch;

/// <summary>A single /tell record, stored one JSON object per line.</summary>
public sealed record TellRecord
{
    public const int CurrentVersion = 1;

    [JsonPropertyName("v")]
    public int Version { get; init; } = CurrentVersion;

    [JsonPropertyName("ts")]
    public long TimestampMs { get; init; }

    [JsonPropertyName("cid")]
    public string CharacterId { get; init; } = string.Empty;

    [JsonPropertyName("cn")]
    public string CharacterName { get; init; } = string.Empty;

    [JsonPropertyName("cw")]
    public string CharacterWorld { get; init; } = string.Empty;

    [JsonPropertyName("in")]
    public bool Incoming { get; init; }

    [JsonPropertyName("p")]
    public string Peer { get; init; } = string.Empty;

    [JsonPropertyName("t")]
    public string Text { get; init; } = string.Empty;

    [JsonIgnore]
    public DateTimeOffset Time => DateTimeOffset.FromUnixTimeMilliseconds(this.TimestampMs).ToLocalTime();

    [JsonIgnore]
    public string DedupKey => string.Concat(
        this.CharacterId, "|",
        this.TimestampMs.ToString(CultureInfo.InvariantCulture), "|",
        this.Incoming ? "1" : "0", "|",
        this.Peer, "|",
        this.Text);
}

/// <summary>Per-character JSONL storage shared by every game client on this machine.</summary>
public static class TellStore
{
    private const long RotateBytes = 8L * 1024 * 1024;
    private static readonly object WriteLock = new();

    public static string RootDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "XIVLauncherCN",
        "ChatWatch");

    public static string FilePath(string characterId)
    {
        var safe = new string(characterId.Where(char.IsLetterOrDigit).ToArray());
        if (safe.Length == 0)
            safe = "unknown";
        return Path.Combine(RootDirectory, $"tells-{safe}.jsonl");
    }

    public static void Append(TellRecord record)
    {
        var path = FilePath(record.CharacterId);
        var line = JsonSerializer.Serialize(record);
        lock (WriteLock)
        {
            Directory.CreateDirectory(RootDirectory);
            RotateIfNeeded(path);
            using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
            using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            writer.WriteLine(line);
        }
    }

    public static IReadOnlyList<TellRecord> LoadAll(string? root = null)
    {
        root ??= RootDirectory;
        if (!Directory.Exists(root))
            return Array.Empty<TellRecord>();

        var map = new Dictionary<string, TellRecord>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(root, "tells-*.jsonl*"))
        {
            foreach (var record in LoadFile(path))
                map[record.DedupKey] = record;
        }

        var list = map.Values.ToList();
        list.Sort(static (a, b) => a.TimestampMs.CompareTo(b.TimestampMs));
        return list;
    }

    public static IEnumerable<TellRecord> LoadFile(string path)
    {
        FileStream? stream = null;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        }
        catch (IOException)
        {
            yield break;
        }
        catch (UnauthorizedAccessException)
        {
            yield break;
        }

        if (stream is null)
            yield break;

        using (stream)
        using (var reader = new StreamReader(stream, Encoding.UTF8, true))
        {
            while (reader.ReadLine() is { } line)
            {
                if (ParseLine(line) is { } record)
                    yield return record;
            }
        }
    }

    public static TellRecord? ParseLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;
        try
        {
            return JsonSerializer.Deserialize<TellRecord>(line);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void RotateIfNeeded(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists || info.Length < RotateBytes)
            return;
        var backup = path + ".1";
        if (File.Exists(backup))
            File.Delete(backup);
        File.Move(path, backup);
    }
}

/// <summary>Pure filtering used by both the window and the tests.</summary>
public static class TellQuery
{
    public static long Since(int days, DateTimeOffset now) =>
        days <= 0 ? 0 : now.AddDays(-days).ToUnixTimeMilliseconds();

    public static bool Matches(TellRecord record, string? characterId, bool incomingOnly, string? search, long sinceMs)
    {
        if (!string.IsNullOrEmpty(characterId) &&
            !string.Equals(record.CharacterId, characterId, StringComparison.OrdinalIgnoreCase))
            return false;
        if (incomingOnly && !record.Incoming)
            return false;
        if (record.TimestampMs < sinceMs)
            return false;
        if (string.IsNullOrWhiteSpace(search))
            return true;

        var needle = search.Trim();
        return record.Peer.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || record.Text.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || record.CharacterName.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Text clean-up helpers kept free of Dalamud so they can be tested.</summary>
public static class TextRules
{
    public static string CleanMessage(string peer, string text)
    {
        var value = (text ?? string.Empty).Trim();
        if (peer.Length == 0 || !value.StartsWith(peer, StringComparison.Ordinal))
            return value;

        var rest = value[peer.Length..].TrimStart();
        if (rest.StartsWith("：", StringComparison.Ordinal)
            || rest.StartsWith(":", StringComparison.Ordinal)
            || rest.StartsWith(">>", StringComparison.Ordinal))
        {
            return rest.TrimStart(':', '：', '>', ' ', '\u3000');
        }

        return value;
    }
}
