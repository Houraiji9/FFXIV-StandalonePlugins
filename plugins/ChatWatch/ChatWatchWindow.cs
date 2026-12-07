using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace ChatWatch;

public sealed class ChatWatchWindow
{
    private const int MaxRows = 2000;

    private readonly Configuration config;
    private readonly Action save;
    private readonly Action openFolder;
    private readonly List<TellRecord> records = [];
    private DateTime nextReload = DateTime.MinValue;
    private string search = string.Empty;
    private string? selectedCharacter;
    private bool open;
    private string status = "尚未读取。";

    public ChatWatchWindow(Configuration config, Action save, Action openFolder)
    {
        this.config = config;
        this.save = save;
        this.openFolder = openFolder;
    }

    public void Toggle()
    {
        this.open = !this.open;
        if (this.open)
            this.nextReload = DateTime.MinValue;
    }

    public void Open()
    {
        this.open = true;
        this.nextReload = DateTime.MinValue;
    }

    public void Draw()
    {
        if (!this.open)
            return;

        ImGui.SetNextWindowSize(new Vector2(1040f, 660f), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(760f, 420f), new Vector2(float.MaxValue, float.MaxValue));
        if (!ImGui.Begin("聊天记录###ChatWatch", ref this.open))
        {
            ImGui.End();
            return;
        }

        this.ReloadIfDue();
        var filtered = this.BuildFiltered();

        this.DrawToolbar();
        ImGui.TextDisabled($"{this.status} · 显示 {filtered.Count} 条");
        ImGui.Separator();
        this.DrawContent(filtered);

        ImGui.End();
    }

    private void DrawToolbar()
    {
        ImGui.TextUnformatted("搜索");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(280f);
        ImGui.InputText("##search", ref this.search, 200);

        ImGui.SameLine();
        var incomingOnly = this.config.IncomingOnly;
        if (ImGui.Checkbox("只看收到", ref incomingOnly))
        {
            this.config.IncomingOnly = incomingOnly;
            this.save();
        }

        ImGui.SameLine();
        this.RangeButton("全部", 0);
        ImGui.SameLine();
        this.RangeButton("今天", 1);
        ImGui.SameLine();
        this.RangeButton("7天", 7);
        ImGui.SameLine();
        this.RangeButton("30天", 30);

        ImGui.SameLine();
        if (ImGui.Button("刷新"))
            this.nextReload = DateTime.MinValue;

        ImGui.SameLine();
        if (ImGui.Button("打开文件夹"))
            this.openFolder();

        ImGui.SameLine();
        ImGui.TextDisabled($"范围：{RangeLabel(this.config.RangeDays)}");
    }

    private void RangeButton(string label, int days)
    {
        if (!ImGui.Button(label))
            return;
        this.config.RangeDays = days;
        this.save();
    }

    private void DrawContent(IReadOnlyList<TellRecord> filtered)
    {
        ImGui.BeginChild("##characters", new Vector2(250f, 0f), true, ImGuiWindowFlags.None);
        this.DrawCharacterList();
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("##tells", new Vector2(0f, 0f), true, ImGuiWindowFlags.None);
        DrawTable(filtered);
        ImGui.EndChild();
    }

    private void DrawCharacterList()
    {
        if (ImGui.Selectable($"全部角色  ({this.records.Count})", this.selectedCharacter is null, ImGuiSelectableFlags.None, new Vector2(0f, 0f)))
            this.selectedCharacter = null;

        var groups = this.records
            .GroupBy(record => record.CharacterId)
            .Select(group => new CharacterSummary(
                group.Key,
                group.Last().CharacterName,
                group.Last().CharacterWorld,
                group.Count(),
                group.Max(record => record.TimestampMs)))
            .OrderByDescending(summary => summary.LastMs)
            .ToList();

        foreach (var group in groups)
        {
            var name = string.IsNullOrEmpty(group.World) ? group.Name : $"{group.Name}@{group.World}";
            if (ImGui.Selectable($"{name}  ({group.Count})", this.selectedCharacter == group.Id, ImGuiSelectableFlags.None, new Vector2(0f, 0f)))
                this.selectedCharacter = group.Id;
            ImGui.TextDisabled("  " + DateTimeOffset.FromUnixTimeMilliseconds(group.LastMs).ToLocalTime().ToString("MM-dd HH:mm"));
        }
    }

    private static void DrawTable(IReadOnlyList<TellRecord> filtered)
    {
        if (!ImGui.BeginTable(
                "##tellTable",
                4,
                ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.Resizable | ImGuiTableFlags.ScrollY,
                new Vector2(0f, 0f),
                0f))
        {
            return;
        }

        ImGui.TableSetupColumn("时间", ImGuiTableColumnFlags.WidthFixed, 132f, 0u);
        ImGui.TableSetupColumn("方向", ImGuiTableColumnFlags.WidthFixed, 52f, 0u);
        ImGui.TableSetupColumn("对方", ImGuiTableColumnFlags.WidthFixed, 200f, 0u);
        ImGui.TableSetupColumn("内容", ImGuiTableColumnFlags.WidthStretch, 1f, 0u);
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();

        for (var index = 0; index < filtered.Count; index++)
        {
            var record = filtered[index];
            ImGui.PushID(index.ToString(CultureInfo.InvariantCulture));
            ImGui.TableNextRow();

            ImGui.TableSetColumnIndex(0);
            ImGui.TextDisabled(record.Time.ToString("MM-dd HH:mm:ss"));

            ImGui.TableSetColumnIndex(1);
            ImGui.TextColored(record.Incoming ? 0xFF90EE90u : 0xFFB0C4DEu, record.Incoming ? "← 收" : "→ 发");

            ImGui.TableSetColumnIndex(2);
            ImGui.TextUnformatted(string.IsNullOrEmpty(record.Peer) ? "（对方）" : record.Peer);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(record.Peer);

            ImGui.TableSetColumnIndex(3);
            ImGui.TextWrapped(record.Text);
            if (ImGui.BeginPopupContextItem("##copy", ImGuiPopupFlags.None))
            {
                if (ImGui.MenuItem("复制这条", string.Empty, false, true))
                    ImGui.SetClipboardText($"{record.Time:yyyy-MM-dd HH:mm:ss} {(record.Incoming ? "←" : "→")} {record.Peer}: {record.Text}");
                ImGui.EndPopup();
            }

            ImGui.PopID();
        }

        ImGui.EndTable();
    }

    private List<TellRecord> BuildFiltered()
    {
        var since = TellQuery.Since(this.config.RangeDays, DateTimeOffset.Now);
        var result = new List<TellRecord>();
        for (var index = this.records.Count - 1; index >= 0 && result.Count < MaxRows; index--)
        {
            var record = this.records[index];
            if (TellQuery.Matches(record, this.selectedCharacter, this.config.IncomingOnly, this.search, since))
                result.Add(record);
        }

        return result;
    }

    private void ReloadIfDue()
    {
        var now = DateTime.UtcNow;
        if (now < this.nextReload)
            return;
        this.nextReload = now.AddSeconds(1);

        try
        {
            var loaded = TellStore.LoadAll();
            this.records.Clear();
            this.records.AddRange(loaded);
            this.status = $"共 {this.records.Count} 条私聊，存储于 {TellStore.RootDirectory}";
        }
        catch (Exception ex)
        {
            this.status = "读取失败：" + ex.Message;
        }
    }

    private static string RangeLabel(int days) => days switch
    {
        0 => "全部",
        1 => "今天",
        _ => $"最近 {days} 天",
    };

    private readonly record struct CharacterSummary(string Id, string Name, string World, int Count, long LastMs);
}
