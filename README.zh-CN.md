# Relic Pool Reset: No More Circlets

**简体中文** | [English](README.md)

一个小的《杀戮尖塔 2》模组：某稀有度的遗物队列耗尽时，改为按本局遗物池循环补货，而不是发头环。个人袋子和共用宝箱都按此处理。

模组 id：`RelicPoolReset` · 作者：Wu · GQ · 版本：2.0.3 · [更新记录](CHANGELOG.md)

## 它做什么

原版中，每个玩家开局会按稀有度各洗一份个人遗物队列。奖励从头取，商店从尾取，取出后从队列移除。某一稀有度取空后，游戏会先回退到下一稀有度，全部取空则发放**头环（Circlet）**。

本模组保留以上全部行为，只改最后一步：

1. 队列仍有剩余时行为完全不变，包括商店 → 普通 → 罕见 → 稀有的回退顺序，以及所有过滤器（商店黑名单、`IsAllowedInShops`、第三章后期限制等）。
2. 仅当一次抽取返回空时，才补货并重试这次抽取一次。
3. 若该稀有度已没有新遗物，则从其它仍有新遗物的稀有度补上。个人稀有度仍走原来的固定顺序。事件或远古请求会按稀有、罕见、普通、商店降级，因此低稀有度还有新遗物时不会空手返回。只有这些稀有度都耗尽时才会出现头环。
4. 共用宝箱袋子同样循环。原版只在多人里会自动给共用袋子补货；单人里抽空就会发头环。
5. 「遗物奖励三选一」会在玩家选定前连续抽取多件。同一次连续抽取里已经发出的遗物，包括宝箱从队尾取出的，不会再被从头抽取补回，因此同一屏不会出现两件相同遗物。商店补货不看这套占用：刷新丢掉的未购买遗物可以在后续循环中再出现。同一货架去重仍由商人黑名单负责。

补货是按固定顺序重走队列，而不是每次抽取都重新洗牌，因此「奖励从头、商店从尾」的约定会延续到下一轮，同一轮里商店和奖励仍不会撞车。

## 明确不改的部分

- **远古遗物与事件遗物不进入个人袋子。** 这一点不变。若一次抽取要的是它们、但又没有新的可给，则改为发更低稀有度。
- **其他来源的头环。** 例如起始遗物没有远古升级时 Touch of Orobas 给予的头环。
- **稀有度掷骰。** 优先满足原版请求的稀有度；只有它已无货时才启用回退。
- **两端抽取。** 奖励仍从头取，商店仍从尾取。

商店拿出但你没有购买的遗物不在遗物栏里，因此可能在后续循环中再次出现。这是有意为之：循环是重走候选池，不是把你放弃过的遗物永久拉黑。

需要注意：个人队列是被**「提供」**消耗的，不是被**「购买」**消耗的。所以某个稀有度可能在你只拥有一小部分时就已经耗尽——这正是本模组补上的场合，也是为什么以前会在你远未集齐时就出现头环。

## 安装

本仓库是源码，可安装的 `RelicPoolReset.dll` 不在 git 里。玩家请用 GitHub Release；开发者请在本机编译。

**从 GitHub Release 安装（玩家）：**

1. 从这个仓库的 Releases 页面下载最新的 `RelicPoolReset` 压缩包。若还没有 Release，请按下文从源码构建。
2. 关闭《杀戮尖塔 2》。
3. 找到游戏目录：Steam → 右键 `Slay the Spire 2` → 属性 → 已安装文件 → 浏览。
4. 若没有 `mods` 文件夹则新建一个。
5. 把 `RelicPoolReset` 文件夹复制进去，最终应有
   `mods/RelicPoolReset/RelicPoolReset.dll`、`mods/RelicPoolReset/RelicPoolReset.json`
   与 `mods/RelicPoolReset/RelicPoolReset.pck`。
6. 启动游戏。若提示是否启用模组加载，同意并重启。
7. 在模组列表中启用 `Relic Pool Reset: No More Circlets`。

没有设置项——启用即生效。

## 使用

启用模组后直接游玩。没有游戏内设置界面，也没有需要配置的选项。

## 兼容性

- 《杀戮尖塔 2》正式版 `v0.111.1`（`public`）与 `0.114.0`。`mod_manifest.json` 里的 `min_game_version` 是 `0.111.1`。写得更高时，正式版会在 DLL 启动前直接拒绝加载。
- Harmony 使用游戏自带的那份。
- 安装路径按 Windows 书写，因为当前游戏数据目录是 `data_sts2_windows_x86_64`。

## 存档与多人

**本模组不写任何存档文件，也不发任何网络消息。**

之所以不需要，是因为补货顺序是**重新算出来的**，而不是记下来的。它的输入全都是每个对等端、每次读档都已经一致的数据：

| 输入 | 来源 |
| --- | --- |
| 候选池 | 与原版 `RelicGrabBag.Populate` 完全相同的表达式：`SharedRelicPool` + 角色专属池，再按玩家的解锁状态过滤 |
| 已拥有 | `player.Relics`（共用宝箱：本局所有玩家遗物栏的并集） |
| 顺序种子 | `runState.Rng.StringSeed`，游戏自己就把它存进本局存档 |

由此带来的几点：

- **存档读档不需要任何额外处理。** 输入都在原版存档里，循环顺序读档后自然一致；没有可能丢失的旁路文件，也没有局末清理。
- **在安装本模组之前就已开始的存档同样有效。** 不需要开局时事先拍过快照。
- **多人天然同步。** 顺序是种子与模型库的纯函数，两端一致，因此不需要主机广播。本模组也从不推进任何 run 级 RNG 流，不会污染对等端比对的 checksum。

## 已知问题

- 不是因为队列耗尽而出现的头环仍然会出现，例如起始遗物没有远古升级时 Touch of Orobas 给予的头环。这是有意为之。
- 商店拿出但你跳过的遗物，后续循环中可能再次出现。这是有意为之。
- 2.0.1 把商店抽取也算进「遗物奖励三选一」占用，刷新商店在未购买时仍可能刷出头环。2.0.2 起占用只作用于从头抽取。
- 目前没有其它已跟踪的缺陷。若在仍有未拥有遗物时出现了头环，或联机出现分歧，请反馈。

## 反馈

请在本 GitHub 仓库提交 issue。反馈崩溃或联机分歧时请附上 `godot.log`
（Windows：`%AppData%\SlayTheSpire2\logs\godot.log`）。

也欢迎 pull request。

## 许可证

MIT，见 [LICENSE](LICENSE)。

## 开发说明

### 从源码构建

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
