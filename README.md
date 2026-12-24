# 吾王2 · 小汐修改器（FTK2Cheat）

《For The King II》（为了吾王 II）的 BepInEx 5 x64 修改器：不直接改游戏文件，通过反射调用游戏运行时对象与公开方法来修改数值、物品、档案与存档。

![物品页](docs/screenshot-items.png)

> ⚠️ **免责声明：本项目仅限单人离线模式使用，严禁用于任何多人联机场景。** 使用前请阅读 [DISCLAIMER.md](DISCLAIMER.md)；因下载、安装或使用本工具产生的一切后果均由使用者自行承担。

- 适用版本：Steam x64，Unity 2022.3.41f1；已在游戏 **1.15.20** 上实测
- 依赖：[BepInEx 5.4.23.3 x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3)
- 当前版本：**v0.8.0**（中文物品名 + 武器/装备/消耗品二级细类与图标）
- 发布文件：见 [Releases](https://github.com/lawrenceujgk80-sketch/FTK2Cheat/releases)

## 安装

1. 为《For The King II》安装 BepInEx 5.4.23.3 x64（游戏根目录需有 `winhttp.dll`、`doorstop_config.ini`、`BepInEx/core`，首次启动一次游戏让其生成配置）。
2. 把 `FTK2Cheat.dll` 放到：
   `For The King II/BepInEx/plugins/FTK2Cheat/FTK2Cheat.dll`
3. 启动游戏。BepInEx 日志（`BepInEx/LogOutput.log`）应出现：

```
Loading [吾王2·小汐修改器 0.8.0]
Patched RouterMono.Update + AudioGUI.OnGUI
Patched InputController._checkHideCursor
Patched PartyManagementDirector._getLoadoutPoints
Patched CharacterHelper.AddHealth (ref overload)
FTK2Cheat loaded. Game API ready.
```

4. 进入游戏后按 **F10** 显示/隐藏面板（默认在屏幕右侧，可拖动标题栏）。

卸载：删除 `BepInEx/plugins/FTK2Cheat/FTK2Cheat.dll`（可选删除 `BepInEx/config/com.xiaoxi.ftk2cheat.cfg` 与 `BepInEx/plugins/FTK2Cheat/backups`），重启游戏。

## 功能

面板分五个标签：**角色 / 物品 / 属性 / 存档 / 档案**。顶部是队员复选框（默认全选），所有按钮和热键只作用于勾选的角色。

![游戏内实测](docs/screenshot-game.png)

### 快捷键

| 按键 | 功能 |
|---|---|
| F10 | 显示/隐藏面板 |
| F2 | 金币：每名选中角色 +1000 |
| F3 | 回满生命/专注并尝试复活 |
| F4 | 全属性 +10（19 项） |
| F5 | 升 1 级（走游戏原生经验逻辑，到上限停） |
| F6 | 给选中角色发放物品页当前选中的物品与数量 |
| F7 | 发放常用道具包（14 种，每样 x3） |
| F8 | 无敌开关（友方掉血拦截） |
| F11 | 秒杀开关（敌方受到伤害变为 -99999） |

> F1 被游戏自带“发送错误报告”占用，F9 常被 KOOK 等常驻程序全局热键拦截，所以默认使用 F10 / F11；全部可在 cfg 里改键。

### 角色页

- 实时显示选中角色的名字、`[配置名]`、等级/上限、生命、专注、行动力；开局准备界面还会显示装备点。
- 加金币、回满/复活、行动力 +10。
- 等级控制：目标等级输入框（默认 9），支持“升到目标等级 / 升 1 级 / 升到等级上限”。
- **装备点（配给点）**：`装备点 + / −` 修改角色 `LOP` 属性（最低为 0，不会低于战役基础点）；**无限装备点** 开关让准备界面的可用点数至少为 999。在仓库（负重）界面点按钮后，左侧“可用点数”、头像菱形、装备列表灰显状态和开始冒险校验都会立刻刷新并生效。
- 无敌 / 秒杀开关与“刷新游戏界面”。

### 物品页

- **范围**：`常用表 (49)` 或 `全部物品`（本机 1.15.20 为 1855 项，随游戏版本与启用扩展可能变化）。
- **分类**：全部 / 武器 / 装备 / 饰品 / 草药 / 卷轴 / 工具 / 消耗品 / 其他。
- **二级细类（带游戏原生图标）**：
  - 武器：全部 / 剑 / 斧 / 钝器 / 弓 / 火枪 / 法杖 / 魔杖 / 法球 / 琴 / 长矛 / 书 / 其他
  - 装备：全部 / 盾牌 / 头盔 / 护甲 / 手套 / 靴子 / 其他
  - 消耗品：全部 / 消耗品 / 酒 / 糖果 / 鱼 / 塔罗 / 其他
- **中文名**：列表使用游戏当前语言显示物品名（如 骨弓、神赐芒草），当前选中行同时显示 `中文名 [配置名]`（如 `骨弓 [BOW_BONE_LIGHT_00]`），发放/移除日志同格式；个别游戏翻译表缺失的键会回退显示配置名。
- **搜索**：支持中文名或英文配置名（例如搜“弓”命中 46 项，搜 `mead` 命中 `DRINK_MEAD_01`），可与范围、分类、细类叠加。
- 每页 30 项，三列按钮，上一页/下一页。数量 1–999，可发放或移除；显示选中角色背包中的堆叠数量。
- 一键套组：常用道具包（14 种）、全部草药（11 种）、卷轴（4 种）、工具（10 种），每样 x3。
- 装备类按 `ThingConfig.MinTier/MaxTier` 材质区间与当前 `GameRandom` 走游戏原生后处理发放；非装备类直接调用 `GiveByName`。发放前后对比背包总堆叠数，只统计真正增加的角色。

### 属性页

- 19 项属性勾选：STR / VIT / INT / AWR / TAL / SPD / LCK / DEF / RES / EVD / ACC / ATK / MAG / PHY / PRW / CRT / CRTD / HP / FOC。
- 所选属性 ±增量、全属性 +10、生命/专注上限 +增量并回满。
- 撤销上次属性加成：恢复上次记录的 `BaseStatModifiers` 并把超上限的生命/专注压回上限；只保留最近一次快照，若快照目标升级会自动失效清除，避免抹掉升级收益。
- 专注上限在游戏中封顶 9，FOC 超出 9 的部分会被游戏截断。

### 存档页

- **自动备份**：每次会话第一次修改前（含主菜单改档案）自动备份 `User.ftk2` 与 `GameRuns`，备份位置为 `BepInEx/plugins/FTK2Cheat/backups/`。
- **立即备份**：手动生成 `backup_日期时间_manual`。
- **恢复**：两段确认；恢复前自动生成 `pre_restore` 备份，然后覆盖本地存档文件。恢复后需回到主菜单重新读档或重启游戏。
- **删除**：两段确认；只允许删除备份目录下以 `backup_` 开头的目录。
- 备份只包含本地文件，不包含 Steam 云存档。

### 档案页（学识档案）

- 查看总学识、皮肤拥有数/总数、学识商店条目拥有数/总数。
- **解锁全部皮肤**、**解锁全部学识商店**、**总学识 + 数量**（默认 +100）。
- 只处理当前档案已启用的扩展（含本体）条目；未启用/未拥有的 DLC 条目会被游戏自身在重载时锁定，不纳入统计与解锁。
- 修改后调用游戏自身保存并排队补写；重启后保持。

## 配置

首次启动后生成 `BepInEx/config/com.xiaoxi.ftk2cheat.cfg`：

- `Hotkeys`：`Panel / Gold / Heal / Stats / LevelUp / GiveItem / ItemPack / GodMode / OneHit`（`KeyCode` 名称）
- `Values`：`GoldAmount`(1000)、`StatDelta`(10)、`MoveAmount`(10)、`LoreAmount`(100)、`LoadoutPoints`(10)

默认：`Panel=F10`、`Gold=F2`、`Heal=F3`、`Stats=F4`、`LevelUp=F5`、`GiveItem=F6`、`ItemPack=F7`、`GodMode=F8`、`OneHit=F11`。

## 从源码构建

环境：Windows、.NET Framework 4.x 自带的 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（C# 5）、游戏安装目录以及 BepInEx 5 x64。

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -GameDir "E:\Steam\steamapps\common\For The King II"
# 加 -Install 会直接把 DLL 复制到游戏的 BepInEx\plugins\FTK2Cheat\
```

脚本会编译 `src\FTK2Cheat.cs` 到 `out\FTK2Cheat.dll`。引用程序集：`BepInEx.dll`、`0Harmony.dll`、`UnityEngine.CoreModule/IMGUIModule/TextRenderingModule/UnityEngine/InputSystem/netstandard`、`FTK2.dll`。

项目结构：

```
FTK2Cheat.dll                编译好的插件（当前 v0.8.0）
src/FTK2Cheat.cs             全部源码（单文件，C# 5）
build.ps1                    编译脚本
docs/                        截图
LICENSE                      MIT
```

## 已知限制

- 游戏在加载、切换路线/关卡时面板可能暂时不显示，加载完成后恢复。
- 无敌/秒杀通过 `CharacterHelper.AddHealth` 拦截；剧情脚本若直接改生命字段则拦不到。
- “无限装备点”只在准备/配给界面（`PartyManagementDirector`）生效。用无限点超支购买后，若关闭开关，可用点数可能显示为负数并被游戏阻止开始冒险——点“开始冒险”前请保持开启，或点“装备点 +”把点数补回正数。
- 装备点的 − 操作下限为 LOP=0，不会低于战役基础点；只作用于面板上勾选的角色。
- 属性撤销只恢复基础修正表并压低超上限的生命/专注，不恢复当前生命/专注原值；升级会清空旧快照。
- 物品名称随游戏语言；翻译表缺失的键（如部分 `LANTERN_GRAVEDIGGER`、`AXE_BISONTAUR_KINGSMAZE_*`）会回退显示英文配置名。多把同名“骨弓”等不同变体在列表中同名，具体配置名看“当前”行或用英文代码搜索。
- 细类由游戏 `InventoryHelper.GetItemType` 决定，不另行拆分。
- 存档恢复/删除直接改磁盘本地文件；恢复前建议先退出到主菜单或关闭游戏。云同步可能把旧档覆盖回来。
- 面板固定在屏幕右侧、宽度 720，会遮住右侧部分游戏 UI；可拖动标题栏或按 F10 隐藏。
- 部分显示器/启动方式下游戏可能以窗口模式启动，面板坐标随窗口；`Alt+Enter` 可切回全屏。

## 免责声明

本项目（FTK2Cheat / 吾王2·小汐修改器）为个人学习、研究 BepInEx / Unity 插件开发与单机娱乐目的而编写，与 IronOak Games、Curve Games 及《For The King II》的任何官方主体无关，未获官方授权、认可或赞助。

**仅限单人离线模式使用。** 《For The King II》支持多人联机/合作游玩，但本项目不面向联机环境、不对联机公平性做任何保证；**严禁在公开或私人的多人联机房间、公共大厅、排行榜、竞技模式或任何会影响其他玩家的场景中使用本修改器**。若要进入多人模式，请先完整退出游戏，移除本插件（或使用不含本插件的干净安装）后再启动并加入联机。

- **风险自负**：修改器通过反射修改游戏运行时的本地数据，可能导致存档损坏、进度丢失、成就异常、游戏崩溃或其他不可预知的问题。使用前请自行备份存档。因使用本工具造成的任何直接或间接损失（包括但不限于存档/进度丢失、账号或游戏权限被封禁、设备损坏、时间损失、联机纠纷等），均由使用者自行承担。
- **联机后果**：在多人联机中使用本工具可能违反游戏的服务条款/EULA，导致账号或游戏权限被封禁，并破坏其他玩家的游戏体验；作者不鼓励、不支持此类使用，亦不承担由此产生的任何责任。
- **无版权绕过**：本工具不包含任何绕过 DRM、反作弊系统或版权保护的功能，不提供或分发游戏本体及任何游戏资源文件；截图与提及的游戏名称、图标、画面版权归原权利人所有。
- **无担保**：本项目按“现状”（AS IS）提供，不附带任何明示或暗示的担保；作者保留随时停止更新或删除仓库的权利。
- **视为同意**：下载、安装或使用本工具即视为你已阅读、理解并同意上述全部内容。若你所在地区、平台或游戏规则不允许使用此类工具，请勿下载或使用。

完整条款见 [DISCLAIMER.md](DISCLAIMER.md)。代码按 MIT License 开源，详见 [LICENSE](LICENSE)。
