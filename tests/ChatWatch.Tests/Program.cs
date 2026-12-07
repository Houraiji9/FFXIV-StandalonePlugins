using System.Text.Json;
using ChatWatch;

var checks = 0;
void Check(bool ok, string name)
{
    if (!ok)
        throw new Exception(name);
    checks++;
}

var sampleTime = new DateTimeOffset(2026, 12, 6, 5, 15, 0, TimeSpan.FromHours(8));
var incoming = new TellRecord
{
    TimestampMs = sampleTime.ToUnixTimeMilliseconds(),
    CharacterId = "00400012DC14B8AD",
    CharacterName = "·符华·",
    CharacterWorld = "太阳海岸",
    Incoming = true,
    Peer = "卡特莉丝@太阳海岸",
    Text = "还有多少水？",
};

var outgoing = incoming with
{
    TimestampMs = incoming.TimestampMs + 1_000,
    Incoming = false,
    Peer = "卡特莉丝@太阳海岸",
    Text = "还有 12 组",
};

var otherCharacter = incoming with
{
    CharacterId = "00400012DC143380",
    CharacterName = "另一个号",
};

var line = JsonSerializer.Serialize(incoming);
var parsed = TellStore.ParseLine(line);
Check(parsed is not null, "json parse");
Check(parsed!.Peer == incoming.Peer && parsed.Incoming && parsed.CharacterId == incoming.CharacterId, "json roundtrip");
Check(parsed.DedupKey == incoming.DedupKey, "dedup key stable");
Check(TellStore.ParseLine(string.Empty) is null, "empty line rejected");
Check(TellStore.ParseLine("not json") is null, "invalid line rejected");

Check(TextRules.CleanMessage(incoming.Peer, "卡特莉丝@太阳海岸: 你好") == "你好", "strip peer colon");
Check(TextRules.CleanMessage(incoming.Peer, "卡特莉丝@太阳海岸 >> 你好") == "你好", "strip peer tell marker");
Check(TextRules.CleanMessage(string.Empty, "  你好  ") == "你好", "trim only without peer");
Check(TextRules.CleanMessage(incoming.Peer, "你好") == "你好", "do not strip normal text");

Check(TellQuery.Matches(incoming, null, false, null, 0), "match all");
Check(TellQuery.Matches(incoming, null, true, null, 0), "incoming passes incoming-only");
Check(!TellQuery.Matches(outgoing, null, true, null, 0), "outgoing rejected by incoming-only");
Check(TellQuery.Matches(incoming, incoming.CharacterId, false, null, 0), "character match");
Check(!TellQuery.Matches(incoming, otherCharacter.CharacterId, false, null, 0), "character mismatch");
Check(TellQuery.Matches(incoming, null, false, "卡特", 0), "search peer");
Check(TellQuery.Matches(incoming, null, false, "多少", 0), "search text");
Check(!TellQuery.Matches(incoming, null, false, "不存在", 0), "search miss");
Check(!TellQuery.Matches(incoming, null, false, null, incoming.TimestampMs + 1), "since excludes old records");
Check(TellQuery.Since(0, DateTimeOffset.Now) == 0, "all-time range");

var since7 = TellQuery.Since(7, new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.FromHours(8)));
Check(since7 <= incoming.TimestampMs, "seven-day range includes the sample");

Check(Path.GetFileName(TellStore.FilePath("00400012DC14B8AD")) == "tells-00400012DC14B8AD.jsonl", "file name");
Check(!TellStore.FilePath("../x").Contains(".."), "file name sanitized");

var directory = Path.Combine(Path.GetTempPath(), "chatwatch-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
try
{
    File.WriteAllText(
        Path.Combine(directory, "tells-A.jsonl"),
        JsonSerializer.Serialize(incoming) + Environment.NewLine + JsonSerializer.Serialize(outgoing) + Environment.NewLine);
    File.WriteAllText(
        Path.Combine(directory, "tells-B.jsonl"),
        JsonSerializer.Serialize(otherCharacter) + Environment.NewLine + JsonSerializer.Serialize(incoming) + Environment.NewLine);

    var all = TellStore.LoadAll(directory);
    Check(all.Count == 3, "duplicate records collapse across files");
    Check(all[0].TimestampMs <= all[^1].TimestampMs, "merged records are sorted");
    Check(all.Count(record => record.CharacterId == incoming.CharacterId) == 2, "both records of one character kept");
}
finally
{
    Directory.Delete(directory, true);
}

Console.WriteLine($"ChatWatch checks passed: {checks}");
