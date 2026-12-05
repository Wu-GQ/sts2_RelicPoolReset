# Relic Pool Reset: No More Circlets

**简体中文** | [English](README.md)

遗物池里明明还有没见过的东西，却已经开始发头环？

当遗物队列抽空时，这个《杀戮尖塔 2》模组改为循环本局遗物池，而不是发头环。奖励、商店和共用宝箱会继续抽出真正的遗物，直到你已经拥有剩下的全部。共用宝箱则要等到这一局里所有人都没有了。

**[在 Steam 创意工坊订阅](https://steamcommunity.com/sharedfiles/filedetails/?id=3851130810)** · 版本 2.0.3 · [更新记录](CHANGELOG.md)

**功能：**
- **不再过早出现头环。** 队列抽空后，从本局遗物池补货，并跳过你已经拥有的。
- **掷出的稀有度仍然优先。** 只有该稀有度已经没有新遗物时，才改从其它稀有度补。
- **宝箱和商店同样生效。** 单人共用宝箱也会循环。商店刷新可以让你跳过的遗物再次出现。
- **同一屏不重复。** 一次宝箱或遗物奖励不会出现两件相同的遗物。

远古遗物、事件遗物、稀有度概率，以及其它来源的头环（例如 Touch of Orobas）保持原版。没有设置，启用即可。旧存档和联机都能用，不写额外存档，也不发额外网络消息。

**前置：** 《杀戮尖塔 2》`0.111.1`+（正式版与 public-beta）。不依赖其它模组。Harmony 使用游戏自带的那份。

欢迎提交 issue 与 pull request。反馈崩溃或联机分歧时请附上 `godot.log`（游戏内按 `~`，输入 `open logs`）。

## 安装

**从创意工坊安装（推荐）：** 订阅 [创意工坊上的 Relic Pool Reset](https://steamcommunity.com/sharedfiles/filedetails/?id=3851130810)，然后在游戏内模组列表中启用 `Relic Pool Reset: No More Circlets`。

**从本地构建安装：**
1. 关闭《杀戮尖塔 2》。
2. 在 Steam 中，右键 `Slay the Spire 2` → `属性` → `已安装文件` → `浏览`。
3. 如果游戏目录下还没有 `mods` 文件夹，请先创建。
4. 编译本仓库（见下文），将 `dist/RelicPoolReset` 复制到 `mods/RelicPoolReset`。
5. 确认包含这些文件：
   - `RelicPoolReset.dll`
   - `RelicPoolReset.json`
   - `RelicPoolReset.pck`（模组列表图标）
6. 启动游戏。如果提示启用模组，请接受并重新启动。
7. 在模组列表中启用 `Relic Pool Reset: No More Circlets`。

## 兼容性

- 《杀戮尖塔 2》正式版 `v0.111.1`（`public`）与 `0.114.0`（`public-beta`）。`min_game_version` 为 `0.111.1`。
- 不写额外存档，也不发额外网络消息。循环顺序由本局种子、模型库和当前拥有情况重新计算，因此读档和联机两端自然一致。

个人队列是被**提供**消耗的，不是被购买消耗的。某个稀有度可能在你只拥有一小部分时就已经耗尽，这正是本模组补上的场合。

## 许可证

MIT，见 [LICENSE](LICENSE)。

## 开发说明

需要 .NET 9 SDK 与本机《杀戮尖塔 2》（本仓库在正式版 `v0.111.1` 上验证；`0.114.0` 使用同一组补丁签名）。

单元测试、API 探测和 Harmony 补丁检查都会从游戏目录加载 `sts2.dll`。这些程序集受版权保护，不在本仓库中，因此 GitHub 托管的 CI 无法编译或运行它们。请在已安装游戏的机器上构建和测试。

```bash
cp .env.example .env      # 把 STS2_INSTALL_DIR 指向你的游戏目录
./scripts/bash/install_to_game.sh
```

Windows 上没有 Bash 时：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/tools/install_mod.ps1
```

两个脚本都会跑单元测试、编译 `Release`、产出 `dist/RelicPoolReset/`，并复制到 `mods/RelicPoolReset`。
`mod_manifest.json` 与 `RelicPoolReset.json` 内容保持一致；暂存时把前者复制为
`dist/RelicPoolReset/RelicPoolReset.json`，游戏读的是这份。

模组列表图标是 `mod_image.png`。游戏从 `RelicPoolReset.pck` 读取 `res://RelicPoolReset/mod_image.png`，不会读散装 PNG。改图后用 Godot 4.5 重新打包：

```powershell
$env:GODOT_EXE = "<Godot_v4.5*_win64.exe 的路径>"
python scripts/common/make_pck.py
```

常用单项命令：

```powershell
# 只跑测试
dotnet test tests/RelicPoolReset.Tests/RelicPoolReset.Tests.csproj -p:Sts2InstallDir="<游戏目录>"

# 只编译
dotnet build RelicPoolReset.csproj -c Release -p:Sts2InstallDir="<游戏目录>"

# 确认依赖的游戏接口仍存在（游戏更新后跑）
powershell -NoProfile -File scripts/tools/verify_relic_apis.ps1 -Sts2InstallDir "<游戏目录>"

# 确认 Harmony 补丁仍能绑到真实方法
dotnet run --project tools/patchcheck/PatchCheck.csproj -- "<游戏目录>/data_sts2_windows_x86_64"
```

### 实现要点

| 文件 | 作用 |
| --- | --- |
| `src/ModEntry.cs` | Harmony 入口。游戏已自带 Harmony。 |
| `src/Patches/RelicQueueLoopPatch.cs` | 两条带 filter 的抽取重载的后缀补丁。从头抽取会占用 id 以免三选一重复；从尾（商店）抽取不占用。打开宝箱时清空占用。 |
| `src/Core/RelicQueueRefill.cs` | 用原版 `Populate` 的表达式重建某稀有度候选池；定位袋子所有者的玩家。 |
| `src/Core/RelicLoopOrder.cs` | 纯逻辑排序规则，不含游戏类型，有完整单测。 |
| `src/Core/RarityFallbackOrder.cs` | 一次失败抽取可以改从哪些稀有度补货，顺序固定。 |
| `src/Core/SelectionHold.cs` | 已经出现在当前「遗物奖励三选一」界面上的遗物，不会在同一次连抽中被补回。商店抽取不走这套占用。 |
| `src/Core/BagAccess.cs` | 唯一读写 `RelicGrabBag` 私有状态的地方。 |

三个值得说明的设计取舍：

**判据只有一条「抽取返回 null」。** 试图先判断「为什么抽不到」是行不通的，两次尝试都会在遗物还大量存在时发出头环。要求队列为空会漏掉最常见的情况：原版从不移除「只是被本次过滤器拒绝」的遗物（`IsAllowedInShops` 为 false、商店黑名单），所以买掉某稀有度大部分之后，剩下的会永久滞留，队列永远不为 0。反过来要求「队列里没有一件能通过过滤器」同样错：商店刷新可能把能卖的都抽光了，而队列看起来还有内容，那恰恰是最需要补货的时刻。

返回 null 本身就已经说明原版无法满足这次抽取。重建该稀有度并重试一次，无论原因为何都正确；而且帮不上忙时是严格的空操作——替换前先把原内容整份拷贝，重试落空就原样放回。

**先只重建被请求的那一个稀有度。** 一次 `Rare` 抽取返回 null 只说明 Rare 空了，Common 与 Uncommon 可能还有几十件。只有请求的稀有度已没有未拥有遗物时，才尝试其它稀有度。

**顺序是算出来的，不是存下来的。** 洗牌前先按 id 排序，使结果与模组加载顺序、`ModelDb` 插入顺序无关；哈希用 FNV-1a 而非 `string.GetHashCode`（后者在 .NET 里逐进程随机化，会让两个对等端悄悄算出不同顺序）。

重试带重入保护，因此一个重建后仍无法满足过滤器的队列会落回原版头环，而不是无限补货。
