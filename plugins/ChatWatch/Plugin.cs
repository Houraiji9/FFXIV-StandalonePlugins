using System.Globalization;
using Dalamud.Game.Chat;
using Dalamud.Game.Command;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace ChatWatch;

public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/chatwatch";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commands;
    private readonly IChatGui chat;
    private readonly IPlayerState playerState;
    private readonly IDataManager data;
    private readonly IPluginLog log;
    private readonly ChatWatchWindow window;
    private readonly Configuration config;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commands,
        IChatGui chat,
        IPlayerState playerState,
        IDataManager data,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commands = commands;
        this.chat = chat;
        this.playerState = playerState;
        this.data = data;
        this.log = log;
        this.config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        this.window = new ChatWatchWindow(this.config, this.SaveConfig, this.OpenStoreFolder);

        this.chat.ChatMessage += this.OnChatMessage;
        this.commands.AddHandler(CommandName, new CommandInfo(this.OnCommand)
        {
            HelpMessage = "打开或关闭聊天记录窗口。",
        });
        this.pluginInterface.UiBuilder.Draw += this.window.Draw;
        this.pluginInterface.UiBuilder.OpenConfigUi += this.window.Open;
        this.pluginInterface.UiBuilder.OpenMainUi += this.window.Open;
    }

    public void Dispose()
    {
        this.chat.ChatMessage -= this.OnChatMessage;
        this.pluginInterface.UiBuilder.Draw -= this.window.Draw;
        this.pluginInterface.UiBuilder.OpenConfigUi -= this.window.Open;
        this.pluginInterface.UiBuilder.OpenMainUi -= this.window.Open;
        this.commands.RemoveHandler(CommandName);
    }

    private void OnCommand(string command, string arguments) => this.window.Toggle();

    private void SaveConfig() => this.pluginInterface.SavePluginConfig(this.config);

    private void OpenStoreFolder()
    {
        try
        {
            Directory.CreateDirectory(TellStore.RootDirectory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = TellStore.RootDirectory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            this.log.Warning(ex, "ChatWatch 无法打开存储目录");
        }
    }

    private void OnChatMessage(IHandleableChatMessage message)
    {
        try
        {
            if (message.LogKind is not (XivChatType.TellIncoming or XivChatType.TellOutgoing))
                return;
            if (!this.playerState.IsLoaded)
                return;

            var contentId = this.playerState.ContentId;
            if (contentId == 0)
                return;

            var incoming = message.LogKind == XivChatType.TellIncoming;
            var self = this.playerState.CharacterName;
            var peer = ResolvePeer(message, incoming, self);
            var text = TextRules.CleanMessage(peer, message.Message.TextValue);
            if (text.Length == 0)
                return;

            var timestamp = message.Timestamp;
            var timestampMs = timestamp is > 1_600_000_000 and < 2_000_000_000
                ? DateTimeOffset.FromUnixTimeSeconds(timestamp).ToUnixTimeMilliseconds()
                : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            TellStore.Append(new TellRecord
            {
                TimestampMs = timestampMs,
                CharacterId = contentId.ToString("X16", CultureInfo.InvariantCulture),
                CharacterName = self,
                CharacterWorld = this.WorldName(this.playerState.HomeWorld.RowId),
                Incoming = incoming,
                Peer = peer,
                Text = text,
            });
        }
        catch (Exception ex)
        {
            this.log.Warning(ex, "ChatWatch 记录私聊失败");
        }
    }

    private static string ResolvePeer(IChatMessage message, bool incoming, string self)
    {
        var fromSender = FirstPlayer(message.Sender);
        if (incoming)
            return fromSender ?? message.Sender.TextValue.Trim();

        if (!string.IsNullOrEmpty(fromSender) && !string.Equals(fromSender, self, StringComparison.Ordinal))
            return fromSender;

        var fromMessage = FirstPlayer(message.Message);
        if (!string.IsNullOrEmpty(fromMessage) && !string.Equals(fromMessage, self, StringComparison.Ordinal))
            return fromMessage;

        var senderText = message.Sender.TextValue.Trim();
        if (senderText.Length > 0 && !string.Equals(senderText, self, StringComparison.Ordinal))
            return senderText;

        return string.Empty;
    }

    private static string? FirstPlayer(SeString value)
        => value.Payloads.OfType<PlayerPayload>().FirstOrDefault()?.DisplayedName;

    private string WorldName(uint rowId)
    {
        if (rowId == 0)
            return string.Empty;
        try
        {
            var row = this.data.GetExcelSheet<World>().GetRowOrDefault(rowId);
            return row is { } world
                ? world.Name.ToString()
                : rowId.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            this.log.Debug(ex, "ChatWatch 读取世界名称失败");
            return rowId.ToString(CultureInfo.InvariantCulture);
        }
    }
}
