# 聊天记录（ChatWatch）

按角色记录 FFXIV 的私聊收发（`/tell`），切角色、重登、换号之后仍然可以回看。

## 功能

- 只记录私聊：收到（`TellIncoming`）和发出（`TellOutgoing`），不记录小队/部队/说话/系统刷屏。
- 每条记录包含：时间、本角色（名字@世界）、方向、对方（名字@世界）、内容。
- 同一台机器上同时登录的多个客户端共享数据：任一客户端打开窗口，都能看到所有角色的私聊。
- 窗口支持：按角色筛选、只看收到、时间范围（全部/今天/7 天/30 天）、关键词搜索、复制单条。
- 不弹窗、不提示音、不往聊天栏打字，需要时手动打开回看。

## 使用

- 命令：`/chatwatch` 打开或关闭窗口。
- 也可以从 Dalamud 插件列表的“打开主界面/设置”进入。
- 存储目录：`%APPDATA%\XIVLauncherCN\ChatWatch\`，每个角色一个 `tells-<ContentId>.jsonl`。
- 窗口里的“打开文件夹”可以直接定位到存储目录。

## 数据与隐私

- 数据只写在本机，不联网、不上传。
- 只保存私聊文本和收发双方的角色名/世界；不保存物品、位置、战斗等其他信息。
- 删除 `%APPDATA%\XIVLauncherCN\ChatWatch\` 下的文件即可清空记录。
- 单个角色文件超过 8 MB 时会轮转为 `.jsonl.1`，只保留一份旧文件。

## 已知限制

- 游戏关闭期间不会有离线私聊，因此也不会产生记录。
- 对方名字依赖游戏聊天事件提供的 `PlayerPayload`；极少数情况下取不到名字时显示“（对方）”。
- 只记录安装了本插件并处于登录状态的客户端；未登录的角色不会有新记录。

## 构建

```powershell
dotnet build plugins/ChatWatch/ChatWatch.csproj -c Release -p:DalamudLibPath=<Dalamud API 15 目录>
dotnet run --project tests/ChatWatch.Tests/ChatWatch.Tests.csproj -c Release
```
