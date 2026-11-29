# NHSE iOS MVP — 设计与 Core API 证据

基线：kwsch/NHSE @ cb0745415945776f73375bf0a434a8babf059307（work 分支 `ios-mvp`）。
全仓 `Directory.Build.props`：`TargetFramework=net10.0`、`LangVersion 14`、`Nullable enable`。
本机无 dotnet SDK（`dotnet: command not found` 已实测），所有结论为源码静态核对，构建验证靠 GitHub Actions 首跑。

## 1. 工程结构决策

- `NHSE.iOS/` 为手写标准 MAUI 单项目（`UseMaui=true`、`SingleProject=true`、`TargetFrameworks=net10.0-ios`），文件齐：csproj、MauiProgram、App/AppShell、Pages、Services、Platforms/iOS（Program/AppDelegate/Info.plist/Entitlements.plist）、Platforms/MacCatalyst、Resources（Styles/AppIcon/Splash）。
- **根 props 冲突处理**：根 `Directory.Build.props` 给每个工程写死 `TargetFramework=net10.0`。`NHSE.iOS/Directory.Build.props` 利用 MSBuild「只取最近一层 props」规则遮蔽根文件，只保留 LangVersion/Nullable，不写 TargetFramework。NHSE.Core 在其自身目录下仍吃根 props 的 net10.0；net10.0-ios 工程可引用 net10.0 库（同版本中立 TFM 兼容）——此兼容性为 .NET 常规规则，**首跑需验证（未实测）**。
- **只引 NHSE.Core，不引 NHSE.Villagers**：`NHSE.Villagers.csproj` 引用 `System.Drawing.Common 10.0.1` + `System.Resources.Extensions`，且 `VillagerResources` 走 ResX `ResourceManager`（`Properties/Resources.Designer.cs`）。System.Drawing.Common 在非 Windows 平台有 PlatformNotSupported 风险，故不引该工程。替代：csproj 以 `EmbeddedResource` 直接链接 `NHSE.Villagers/Resources/Villagers/*.bin`（417 个）与 `Resources/Houses/*.bin`（417 个），LogicalName `VillagerDb.{文件名}`，运行时由 `NHSE.iOS.VillagerTemplateStore` 用 `Assembly.GetManifestResourceStream` 读取——与 `VillagerResources.GetVillager(name)` 读 `{name}V` / `{name}H` 两个资源的数据来源等价。
- NHSE.Sprites / NHSE.Injection 不引：Sprites 是 WinForms 侧图标渲染（System.Drawing），Injection 是 LibUsbDotNet + sys-botbase 实时注入，均与离线存档编辑无关。
- NHSE.Core 自身在 `Drawing/*.cs`、`Structures/Map/TileCollisionUtil.cs` 用 `System.Drawing.Color`——这是 `System.Drawing.Primitives`（.NET 共享框架类型），非 System.Drawing.Common 的 Bitmap/Graphics 路径；MVP 代码路径不调用这些 Drawing 类。**Core 在 iOS 运行时是否完全无平台调用，未实测，首跑验证。**

## 2. 存档加载 / 保存（确切 API）

来源：`NHSE.Core/Save/Meta/HorizonSave.cs`、`FolderSaveFileProvider.cs`、`ISaveFileProvider.cs`、`Player.cs`、`EncryptedFilePair.cs`。

- 入口：`HorizonSave.FromFolder(string folder)` → `new FolderSaveFileProvider(folder)` → `new HorizonSave(provider)`。另有 `HorizonSave.FromZip(string)`（MVP 未用）。
- 文件夹结构（由 provider 与 Player.ReadMany 决定）：
  - 根：`main.dat` + `mainHeader.dat`（`MainSave : EncryptedFilePair(provider, "main")`）。
  - 玩家子文件夹：`provider.GetDirectories("Villager*")`，每个子夹内 `personal.dat/personalHeader.dat`（`Personal`，name="personal"）、`photoStudioIsland`、`postBox`、`profile` 四对必有，`whereAreN` 可选（`EncryptedFilePair.Exists` 判断）。文件名规则：`{name}.dat` / `{name}Header.dat`（EncryptedFilePair.cs:38-39）。
- 岛名/玩家名：`Personal.TownName`（PersonalId+0x04，10 字）、`Personal.PlayerName`（PersonalId+0x20）。`HorizonSave.ToString()` 即 `{TownName} - {PlayerName}`；`GetSaveTitle(prefix)` / `GetBackupFolderTitle()` 可用。
- 版本：`EncryptedFilePair.Info`（`FileHeaderInfo`，SIZE 0x40，布局 Major/Minor/Unk1/HeaderRevision/Unk2/SaveRevision）；`Info.GetKnownRevisionIndex()` 是 `RevisionChecker` 里的扩展方法（RevisionChecker.cs:152-153，在 RevisionInfo 表中 FindIndex）。索引 31/32/33/34 = 3.0.0/3.0.1/3.0.2/3.0.3（RevisionChecker.cs RevisionInfo 表末四项）。`HorizonSave.ValidateSizes()` 按 `RevisionChecker.SizeInfo[info]` 校验各文件长度，MVP 在主页显示其结果。
- 加密（自动，调用方无感）：`EncryptedFilePair` 构造时 `Encryption.Decrypt(hd, md)` 原地解密——AES-CTR（`Encryption/AesCtr.cs`），key/counter 由 header 第 0x100–0x300 字节经 `XorShift128` 的 `GetParam` 导出（Encryption.cs:28-42）。**不需要任何外部密钥文件**：参数全在 header 内。
- 校验（自动）：`EncryptedFilePair.Hash()` 按 `RevisionChecker.HashInfo[ver].GetFile(NameData)` 的 HashRegions 用 Murmur3 重算并写回（EncryptedFilePair.cs:63-71）；`InvalidHashes()` 可查坏区。
- 保存：`HorizonSave.Save(uint seed)`——依次 `Main.Hash(); Main.Save(seed);` 再对每位玩家的每个文件对 `Hash()+Save(seed)`，最后 `provider.Flush()`（文件夹 provider 为 no-op，写即落盘）。`EncryptedFilePair.Save(seed)` 内部 `Encryption.Encrypt(Data, seed, Header)` 生成新 header 并分别写 `.dat`/`Header.dat`。seed 口径照 WinForms：`SAV.Save((uint)DateTime.Now.Ticks)`（NHSE.WinForms/Editor.cs:78、211）。

## 3. 字段与偏移（Personal / MainSave）

偏移均为「抽象属性 → 版本实现」两层：`PersonalOffsets`/`MainSaveOffsets` 抽象类按 `GetKnownRevisionIndex()` 分发（PersonalOffsets.cs:43-85、MainSaveOffsets.cs:76-118），索引 31–34 落 `PersonalOffsets30`/`MainSaveOffsets30`。下列 3.0 绝对值由 30 实现的常量算出，仅作证据记录，代码一律走属性、不写死。

### Personal（personal.dat）
来源：`NHSE.Core/Save/Files/Personal.cs`、`Save/Offsets/PersonalOffsets30.cs`。

| MVP 用途 | Core API | 3.0 偏移来源（PersonalOffsets30） |
|---|---|---|
| 钱包铃钱 | `EncryptedInt32 Wallet {get;set;}`（Personal.cs:45-49） | `Wallet => Pockets2 + 8*20 + 0x18`；PlayerOther=0x37BE0，Pockets1=+0x10，Pockets2=Pockets1+0xA0+0x18 ⇒ Wallet=0x37D60 |
| 银行铃钱 | `EncryptedInt32 Bank`（Personal.cs:51-55） | `Bank => PlayerOther + 0x2D69C` = 0x6527C |
| 里程（当前） | `EncryptedInt32 NookMiles`（读 Offsets.NowPoint，Personal.cs:57-61） | GSaveLifeSupport=Player(0x110)+0xD170；`NowPoint => +0x5498` = 0x12718 |
| 里程（累计） | `EncryptedInt32 TotalNookMiles`（Offsets.TotalPoint） | `TotalPoint => NowPoint + 8` |
| 口袋 1–20 | `IReadOnlyList<Item> Pocket`（Offsets.Pockets2，Personal.cs:81-85） | 见上 Pockets2=0x37CA8，Pockets2Count=20 |
| 口袋 21–40 | `IReadOnlyList<Item> Bag`（Offsets.Pockets1，Personal.cs:69-73） | Pockets1=0x37BF0，Pockets1Count=20。**注意 Core 命名与直觉相反：Bag=Pockets1（后 20 格）、Pocket=Pockets2（前 20 格）**，UI 合并时按 Pocket 后接 Bag |
| 仓库 | `IReadOnlyList<Item> ItemChest`（Personal.cs:93-97） | `ItemChest => PlayerOther + 0x18C`；3.0 的 `ItemChestCount => 0x11944 / Item.SIZE` = **9000**（2.0 时代默认 5000） |
| DIY 配方 | `RecipeBook GetRecipeBook()` / `SetRecipeBook(RecipeBook)`（Personal.cs:117-118，Offsets.Recipes = Bank+0x10） | `RecipeBook`（Structures/Misc/RecipeBook.cs）：SIZE=0x400，四层位图（Known/Made/New/Favorite 各 0x100 字节）；`GiveAll(IReadOnlyDictionary<ushort,ushort>, isNew=true)` 自动跳过 `RecipeList.BridgeConstructionKit(0x1CA)` 与 `CampsiteConstructionKit(0x1CD)`；配方表 `RecipeList.Recipes`（Structures/RecipeList.cs） |
| 图鉴/收集 | 无专用属性；走 `Offsets.ItemCollectBit` + `FlagUtil` | `ItemCollectBit => PlayerOther + 0x11D58`（3.0）。口径照 WinForms `ItemReceivedEditor`：读/写均 `FlagUtil.GetFlag/SetFlag(Personal.Data, ofs, itemIndex, value)`（ItemReceivedEditor.cs FillCollect/SetCollect）；「全部点亮」照其 `GiveEverything`：从 1 遍历 `itemlistdisplay`，跳过空名与 `GameLists.NoCheckReceived`（Structures/GameLists.cs:427）。**改造变体位 `ItemRemakeCollectBit`（3.0 为 PlayerOther+0x124AC）MVP 未做**——WinForms 需 `ItemRemakeUtil`+`ItemRemakeInfoData` 的变体映射逐项展开，量大且易错，留二期 |

`EncryptedInt32`（Encryption/EncryptedInt32.cs）：record，布局 8 字节（u32 密文 + u16 Adjust + u8 Shift + u8 Checksum）；`ReadVerify` 读时验校验和（失败抛 ArgumentException），`.Value` 为明文，改 Value 后经属性 setter `Write` 自动重加密+重算校验和。MVP 写法：`var w = p.Wallet; w.Value = x; p.Wallet = w;`。

`Item`（Structures/Item/Item.cs）：SIZE=8，`ItemId`@0（u16）、`Count`@4（u16，与 FreeParam 低位重叠）、`NONE=0xFFFE`、`Delete()` 清格、`GetArray/SetArray` 与 Personal 数组属性互转。数组属性 getter 返回的是解析出的副本列表，必须经 setter 写回才生效——ItemsPage 的 getter/setter 注入正是为此。

### MainSave（main.dat）
来源：`NHSE.Core/Save/Files/MainSave.cs`、`Save/Offsets/MainSaveOffsets30.cs`。

| MVP 用途 | Core API | 3.0 偏移来源（MainSaveOffsets30） |
|---|---|---|
| 机场颜色 | `AirportColor AirportThemeColor`（MainSave.cs:18） | `GSaveLandStart(0x110) + 0x575CB0`；枚举 `AirportColor: Blue=0,Yellow=1,Orange=2,Green=3`（Structures/Misc/AirportColor.cs） |
| 原生水果 | `ushort SpecialtyFruit`（MainSave.cs:283-287） | `SaveFg + 0x900`，SaveFg = 0x110+0x494760 |
| 姐妹水果 | `ushort SisterFruit` | `SpecialtyFruit + 2` |
| 原生花 | `IslandFlowers SpecialtyFlower`（MainSave.cs:293） | `SpecialtyFlower => SisterFlower + 1`，SisterFlower = SaveFg+0x924；枚举 `IslandFlowers: Windflower=0,Hyacinth=1,Tulip=2,Rose=3,Cosmos=4,Lily=5,Mums=6,Pansy=7`（Structures/Misc/IslandFlowers.cs）。水果候选表用 `GameLists.Fruits`（ReadOnlySpan<ushort>，GameLists.cs:7） |
| 村民 | `IVillager GetVillager(int)` / `SetVillager(IVillager,int)` / `GetVillagers()`（MainSave.cs:39-57）；房屋 `GetVillagerHouse(s)/SetVillagerHouse` | `Animal => 0x110 + 0x10`，每只步长 `VillagerSize = Villager2.SIZE = 0x13230`；房屋 `NpcHouseList = 0x110+0x481C10`，步长 `VillagerHouse2.SIZE = 0x12E8`；VillagerCount=10（MainSaveOffsets.cs:11）。Offsets 层 `ReadVillager/WriteVillager`（MainSaveOffsets.cs:165-181）负责切片 |
| 博物馆 | `Museum Museum`（MainSave.cs:168-172，Structures/Misc/Museum.cs：SIZE 0x3404，GetItems/GetDates/GetPlayers） | 结构已确认但 **MVP 未启用**：WinForms `MuseumEditor.B_GiveAll_Click` 走的是其 Editor 内部 `GiveAll(itemlist, 1000)` 口径，含条目/日期/捐赠者三段一致性写入，本轮未逐行核实，UnlockPage 只留禁用占位 |

## 4. 村民替换（逐行对应上游）

来源：`NHSE.WinForms/Controls/VillagerEditor.cs` `B_ReplaceVillager_Click`（约 284-325 行）、`NHSE.Villagers/VillagerSwap.cs`、`VillagerResources.cs`、`NHSE.Core/Structures/Villager/Villager2.cs`、`VillagerHouse1.cs`。

上游流程：剪贴板文本 → `VillagerResources.IsVillagerDataKnown(internalName)`，否则用 `GameInfo.Strings.VillagerMap`（内部名→显示名）按显示名反查 → 当前村民须为 `Villager2`（否则报「存档格式过旧」）→ `houseIndex = Array.FindIndex(houses, z => z.NPC1 == index)` → `VillagerSwap.GetReplacementVillager(new VillagerInfo(v2, houses[houseIndex]), internalName)` → 写回时 `new VillagerHouse1(replace.House)` 经 `SAV.Main.SetVillagerHouse(nh, houseIndex)`，`new Villager2(replace.Villager)` 替换列表项。

`VillagerSwap.AdaptVillager` 实际行为（照抄，不美化）：取模板 `VillagerData`；`nv = new Villager2(replace.Villager)`；构造 `_ = new VillagerHouse1(replace.House) { NPC1 = oh.NPC1, NPC2 = oh.NPC2, BuildPlayer = oh.BuildPlayer }`（因 VillagerHouse1 与 replace.House 共享同一 Memory，此构造的副作用即把三字段写入模板房屋字节）；记忆处理为 `om = nv.GetMemory(0)`（模板）、`nm = ov.GetMemory(0)`（旧村民），`nm.PlayerId = om.PlayerId; nv.SetMemory(nm, 0)`——即新村民沿用旧村民 Memory0、仅 PlayerId 换成模板的。`VillagerTemplateStore.ReplaceVillager` 与此等价实现。

- 内部名：`IVillager.InternalName` = `VillagerUtil.GetInternalVillagerName((VillagerSpecies)Species, Variant)`，即 `{物种码}{Variant:00}`（如 squ04）；`Villager2.Species`@0、`Variant`@1、`Personality`@2。简中名：`GameStrings.GetVillager(internalName)` / `VillagerMap`。
- 村民其他 MVP 操作（Core 直通）：`MovingOut`（Villager2 MoveType bit1）、`SetFriendshipAll(byte=0xFF)`、`CatchPhrase`（Villager2.cs，偏移 0x10768+0x2C，12 字）。注意 `GetVillager` 返回的是切片副本，改完必须 `SetVillager` 写回。
- **未确认**：`SetVillagerHouse` 写回的是 `VillagerHouse1.Write()`（0x1D4 字节），而 3.0 房屋槽步长是 VillagerHouse2.SIZE（0x12E8）——上游 WinForms 就是这么写的（只覆盖槽头 0x1D4），MVP 保持上游口径不自作主张放大，真机/真档验证前替换功能应先在存档副本上试。

## 5. 字符串与搜索

- `GameInfo`（Strings/GameInfo.cs）：静态 `Strings`，`GameInfo.SetLanguage2Char(int index)` 按 `GameLanguage.LanguageCodes = ["en","jp","de","es","fr","it","ko","zhs","zht"]` 取码——**简中 zhs 下标为 7**，App 启动时调用。资源为 Core 内嵌 `Resources/text/zhs/text_item_zhs.txt` 等（Core csproj 中 EmbeddedResource 已确认）。
- `GameStrings`（Strings/GameStrings.cs）：`itemlist`（原始名表）、`itemlistdisplay`（去重/补号后的显示表）、`ItemDataSource`（List<ComboItem>）、`villagers`/`VillagerMap`、`GetItemName(Item)`/`GetItemName(ushort)`、`GetVillager(string)`。物品搜索即对 `GetItemName` 结果做 Contains 过滤（ItemsPage），仓库 9000 格用 CollectionView 虚拟化 + 「只看非空」过滤。

## 6. iOS 侧流程（MVP 实现）

- 选夹：MAUI `FolderPicker.Default.PickAsync`（Microsoft.Maui.Storage），校验所选夹含 `main.dat`；`SecurityScope.Begin(path)` 在 iOS 下尝试 `NSUrl.StartAccessingSecurityScopedResource`（失败不阻断）。**未确认**：net10.0 MAUI 的 FolderPicker 返回类型/属性名（代码按 `result.IsSuccessful` + `result.Folder.Path` 写）与 S2Arm 文件夹的实际可读写性，须首跑/真机验证。
- 加载：整夹复制到 `FileSystem.AppDataDirectory/working` 作工作副本，再 `HorizonSave.FromFolder(working)`——避免在外部 security-scoped 路径上随机读写。
- 保存：`SaveSession.SaveAsync` 先把**原文件夹整夹**复制到 `AppDataDirectory/backups/yyyyMMdd-HHmmss`（App Documents 同域，可经文件共享导出；Info.plist 已开 UIFileSharingEnabled），再 `Save((uint)DateTime.Now.Ticks)` 写工作副本，最后整夹回拷原文件夹。对应任务要求「存档文件夹旁（或 App Documents）自动时间戳备份」，取后者。
- 玩家选择：MVP 固定 `Players[0]`（岛主），多玩家切换未做。

## 7. 已实现 / 未实现清单

已实现（代码完整，待首跑编译验证）：
1. 选存档文件夹 + 加载 + 岛名/玩家名/修订索引/尺寸校验显示。
2. 钱包+银行铃钱、当前+累计里程编辑。
3. 口袋 40 格编辑器（改 ID/数量、清空、按简中名搜索）；仓库复用同一 ItemsPage。
4. DIY 全部解锁（RecipeBook.GiveAll）；图鉴收集位全部点亮（ItemCollectBit 口径，不含 Remake 变体位）。
5. 村民列表（简中名+内部名+搬家标记）、替换（模板库 417 只）、搬家标记、好感拉满、改口头禅。
6. 机场颜色 / 原生水果 / 姐妹水果 / 原生花 / 姐妹花编辑。
7. 保存前自动整夹时间戳备份 + Core 哈希/加密写回 + 回拷。

未实现 / 占位：
- 博物馆全捐赠：占位禁用（原因见 §3 表末）。
- 图鉴 Remake 变体位：未做（原因见 §3）。
- 地形/地图/图案编辑：不在 MVP（上游对应 NHSE.Sprites + WinForms 画布，无 Core 直通 API 可复用）。
- 多玩家切换、ZIP 存档导入：未做（Core 有 FromZip，二期可加）。

## 8. 静态自检结果（2026-11-30，本机无 dotnet）

脚本逐项核对，共 **116 项全 PASS、0 FAIL**：
- XML 良构：csproj、Directory.Build.props、全部 XAML（App/AppShell/5 页/Styles×2）、iOS 与 MacCatalyst 的 Info.plist/Entitlements.plist，共 16 个文件 ElementTree 解析通过。
- YAML：`.github/workflows/build-ios.yml` PyYAML 解析通过，含 workflow_dispatch。
- API 对账：iOS 代码用到的 59 个 Core 符号叶名逐个 grep 上游 NHSE.Core/NHSE.Villagers/NHSE.WinForms 源码全部命中；Personal 11 个属性、MainSave 10 个属性在其类文件中逐个命中。
- 资源计数：Villagers .bin 417、Houses .bin 417，与 csproj 链接 glob 对应。
- 文件结构：27 个必需文件全部存在；workflow 文件存在。
- 环境：本机 `dotnet` 不存在（预期，构建只在 Actions macos runner 进行）。

## 9. 首跑 Actions 还差什么

1. 把 work 的 `ios-mvp` 分支推到 fork `m1omoe/NHSE`（`.github/workflows/build-ios.yml` 可能被 GitHub App 拒 403，需走网页登录态单独补，其余文件走 push_files）。
2. Actions 页手动 Run workflow（workflow_dispatch，选 ios-mvp 分支）。
3. 首跑大概率要修的点（按风险排序）：① FolderPicker 返回 API 形状与 net10 不符；② MAUI 手写模板与 workload 版本的细节（AppIcon/Splash svg、Resources/Raw 空 glob）；③ NHSE.Core 的 System.Drawing.Primitives 在 iOS 链接期问题；④ VillagerHouse1 的 NPC1 与 int 比较等小类型问题。以上均只能由首跑日志定性，本文件不预判结论。
4. 产物 artifact `NHSE-iOS-unsigned-ipa` 为未签名 IPA，用户自签后装机；真机首测顺序建议：副本档加载 → 改铃钱保存 → 游戏内确认 → 再试村民替换。
