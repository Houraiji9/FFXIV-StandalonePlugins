# 国服 2026.11.25 兼容性复核

复核日期：2026-12-06。范围仅限四个插件的原生兼容闸门和内存布局常量；没有启动游戏、没有调用游戏 IPC、没有修改游戏目录或已安装插件。本文是静态复核记录，不等于实机验收。

## 样本与环境

- 客户端 `ffxivgame.ver`：`2026.11.25.0000.0000`。
- `ffxiv_dx11.exe` SHA-256：`15A24E8E26491B0CD0CB210897B8CC3540B786CF9D982E4102F6681FEFDB3FB4`。
- PE 映像基址：`0x140000000`；以下地址均为 RVA。
- Dalamud：`26-12-02-02`（Core `26-12-02-02`，API 15，`Dalamud.dll` 15.0.4.2）。
- FFXIVClientStructs：`7.58.1.9731`。旧记录中的 `87d51a…` 提交对应 7.57，仅作为历史来源保留。
- 方法：读取磁盘 PE，使用 `.pdata` 函数边界配合 Capstone 反汇编；结构大小与字段偏移从 `FFXIVClientStructs.dll` 的元数据 FieldLayout 表读取。

## 结构大小

新旧 SDK 的以下类型大小完全一致，因此生产代码中的 `sizeof` 守卫无需改值：

| 类型 | 大小 |
| --- | ---: |
| `InventoryManager` | `0x3730` |
| `InventoryItem` | `0x48` |
| `AgentRetainer` | `0x68D0` |
| `RetainerManager` | `0x310` |
| `ShopEventHandler` | `0x3298` |
| `ShopEventHandler.YesNoProxy` | `0x30` |
| `RecipeNote` | `0xB40` |

`YesNoProxy` 的元数据字段偏移：`AtkEventInterface` 在 `+0x0`（虚表指针）、`Handler` 在 `+0x10`、`AddonId` 在 `+0x18`。这与客户端静态对象布局一致。

## BatchTrade：交易回调接收者

- `InventoryManager` 构造函数：`0x895400`–`0x895713`。
- `0x89568D` 取虚表 `0x21941E0`，`0x895694` 写入 `[this + 0x36E8]`（最终交易确认）。
- `0x8956A9` 取虚表 `0x2194210`，`0x8956B0` 写入 `[this + 0x3708]`（物品数量窗口）。
- 数量路径：`0x86D1F3` 使用 `[manager + 0x3708]` 作为接收者，事件种类 `0`。
- 最终确认路径：`0x87CE17` 使用 `[manager + 0x36E8]`，`0x87CE2E` 以 Addon `0x21`（SelectYesno）打开窗口；`0x87CD84`、`0x87CDB1`、`0x87CDDC` 分别加载文本 `102223`、`102224`、`102225`。

结论：两个接收者偏移仍为 `+0x36E8` 和 `+0x3708`，无需改值；只更新版本闸门。

## RetainerVendorSweep：直售确认代理

- 全局 `YesNoProxy` 单例：RVA `0x28C7F00`，文件内 `+0x0` 为指向虚表 `0x22CF738` 的指针。
- 虚表 `0x22CF738` 第一项（`ReceiveEvent`）为 `0x176FC50`，读取 `[proxy + 0x10]`（Handler）并在空处理器时返回。
- 出售路径在 `0x175E0FF`、`0x175E6FD` 写 `[proxy + 0x10] = ShopEventHandler`；`0x175EAF6` 等把 SelectYesno 的 AddonId 写入 `[proxy + 0x18]`。
- 打开窗口时以 `lea rcx, [module + 0x28C7F00]` 作为 receiver，例如 `0x175EAC6`。

结论：`SaleConfirmationReceiver` 从 `0x28C6F30` 更新为 `0x28C7F00`，接收者虚表从 `0x22CFA90` 更新为 `0x22CF738`。模块大小守卫相应改为 `> 0x28C7F60`。

## RetainerCraftBridge：简易制作进度接收者

- `SynthesisSimple`（Addon `90 / 0x5A`）创建路径使用全局 receiver：
  - `0xEA3930`：`lea rcx, [module + 0x28B7760]`，`0xEA394F` 传入 Addon `0x5A`；
  - `0xE9F05D`：取消/关闭路径使用同一 receiver。
- 该对象文件内 `+0x0` 为虚表 `0x21DC1C0`，其余字段与 `AtkEventInterface` 单例一致。

结论：`QuickReceiverRva` 从 `0x28B6760` 更新为 `0x28B7760`。

## 变更摘要

| 插件 | 旧值 | 新值 |
| --- | --- | --- |
| BatchTrade | 版本 `2026.10.06` | 版本 `2026.11.25`；接收者偏移不变 |
| RetainerVendorSweep | `0x28C6F30` / `0x22CFA90` / SHA `958B78E2…` | `0x28C7F00` / `0x22CF738` / SHA `15A24E8E…` |
| RetainerCraftBridge | `0x28B6760` | `0x28B7760` |
| 全部 | 固定 SDK `26-11-03-01`（FFCS 7.57） | 固定 SDK `26-12-02-02`（FFCS 7.58） |

## 验证边界

- 已完成：上述 PE 静态路径、结构大小/字段偏移、旧 SDK 与新 SDK 的四个插件编译、全部离线检查。
- 未完成：真实游戏中的交易、收取、制作、直售、停止与多角色流程。游戏内行为仍需用户实机验收。
- 本文不证明其他未被引用的原生行为仍然兼容；后续客户端更新必须重新复核，不能只放宽版本字符串。
