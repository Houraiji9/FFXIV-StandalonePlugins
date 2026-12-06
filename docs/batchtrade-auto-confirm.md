# BatchTrade 0.1.10：接收方自动确认

记录日期：2026-12-06。静态复核与离线测试；没有在两个账号之间执行真实交易。默认关闭，首次启用默认进入演练模式。

## 范围

只用于**自己的两个账号之间单向转移道具**：

- 发送方继续使用正常批量交易。
- 接收方启用自动确认，且必须先把发送方角色设为白名单对象。
- 本方（接收方）必须不放物品、不放金币；对方不能放金币。
- 不接受双向互赠、非白名单角色或交易中途被修改的内容。

## 原生依据

来自国服 `2026.11.25.0000.0000` 客户端 PE、FFXIVClientStructs `7.58.1.9731` 元数据和游戏 Addon 表：

| 项目 | 值 |
| --- | --- |
| `InventoryManager.TradeLocalState` | `+0x217C` |
| `InventoryManager.TradeRemoteState` | `+0x2180` |
| `InventoryManager.TradePartnerEntityId` | `+0x21A4` |
| `InventoryManager.TradeItemsLocal` | `+0x1E18`（6 × `0x48`） |
| `InventoryManager.TradeItemsRemote` | `+0x1FC8`（6 × `0x48`） |
| `TradeState.TradeRequestPending` | `2` |
| `TradeState.SelectingTradeGoods` | `3` |
| `TradeState.LockedIn` | `4` |
| `TradeState.WaitingForConfirmation` | `5` |
| 交易请求提示 | Addon 文本行 `53`（“申请交易”） |
| 最终确认提示 | Addon 文本行 `102223`（“以该条件进行交易吗？”） |
| 最终确认接收者 | `InventoryManager + 0x36E8`，事件种类 `0`（沿用 0.1.9 已核对值） |
| 交易按钮 | Trade Addon 组件 `33`（沿用发送方已核对值） |

Addon 行号由本机 `game/sqpack` 的 Addon 表只读提取，未修改游戏数据。

## 流程与门槛

1. **接受请求**：`SelectYesno` 可见、`TradeLocalState == 2`、提示文本包含 Addon 53、`TradePartnerEntityId` 对应的玩家名称与世界都与白名单完全匹配；同一窗口稳定等待 `AutoAcceptDelayMs` 后再次核对，才点击“确定”。
2. **等待窗口**：只接受本次接受请求后出现的新 `Trade` 窗口；窗口指针或生命周期代次变化即停止。
3. **锁定交易**：必须 `TradeLocalState == 3` 且 `TradeRemoteState >= 4`（对方先点击）；本方物品和金币为空、对方金币为 0、对方物品非空；稳定等待 `AutoLockDelayMs` 后再次核对，才点击本方交易按钮。
4. **最终确认**：`SelectYesno` 可见、提示为 Addon 102223、回调接收者为 `InventoryManager + 0x36E8`、事件种类 0、本方仍为空、对方物品与锁定前完全一致；等待 `FinalConfirmDelayMs` 后点击“确定”。
5. **结算**：交易窗口结束后等待库存稳定，要求背包中对方提供的每个物品正好增加对应数量，且没有其他物品减少；不一致只报告，不重试。

## 停止与演练

- `/batchtrade stopauto` 立即关闭自动确认；若自己的最终确认窗仍在，则提交一次取消。
- 插件卸载只撤销后续动作，不补点确认。
- “演练模式”默认开启：只记录将执行的动作，不点击接受、交易按钮或最终确认。首次使用建议先看界面状态和 Dalamud 日志，确认识别正确后再关闭演练。

## 验证边界

- 已完成：四个插件 Release 构建 0 警告 0 错误，BatchTrade 243 项离线规则检查通过（新增 25 项自动确认门槛测试）。
- 未完成：真实双账号交易。请求提示行 53、`TradeRequestPending` 状态和对方锁定状态的组合仍需首次实机演练确认；如果提示文本或窗口归属不符，插件会拒绝操作而不是猜测。
- 不把本文当作游戏内验收；客户端再次更新后必须重新复核原生状态和提示。
