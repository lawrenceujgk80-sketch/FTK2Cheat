using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FTK2Cheat
{
    [BepInPlugin(GUID, "吾王2·小汐修改器", "0.10.0")]
    public class FTK2CheatPlugin : BaseUnityPlugin
    {
        public const string GUID = "com.xiaoxi.ftk2cheat";

        private static ManualLogSource _log;
        private static Harmony _harmony;
        private static bool _patched;
        private static bool _patchFailLogged;
        private static float _nextPatchTry;
        private static MethodInfo _prefixMethod;
        private static MethodInfo _hideCursorPrefix;
        private static MethodInfo _routerPostfix;
        private static MethodInfo _audioGuiPostfix;
        private static MethodInfo _loadoutPostfix;

        private static ConfigEntry<KeyCode> _keyPanel, _keyGold, _keyHeal, _keyStat, _keyLevel, _keyItem, _keyPack, _keyGod, _keyOneHit;
        private static ConfigEntry<int> _cfgGold, _cfgStat, _cfgMove, _cfgLore, _cfgLoadout;

        private static bool _showPanel = true;
        private static bool _godMode;
        private static bool _oneHit;
        private static bool _unlimitedLoadout;
        private static Rect _panelRect;
        private static int _tab = 0;
        private static readonly string[] TabNames = new string[] { "角色", "物品", "能力", "属性", "存档", "档案" };
        private static string _status = "就绪。修改前请核对已选角色。";
        private static Font _font;
        private static List<bool> _selected = new List<bool>();
        private static string _itemName = "HERB_GODSBEARD_01";
        private static string _itemSearch = "";
        private static string _itemQty = "3";
        private static bool _itemAllScope;
        private static int _itemPage;
        private static int _itemCategory;
        private static int _itemCategoryLast;
        private static int _itemSub;
        private static int _itemSubLast;
        private static Dictionary<string, Texture2D> _subIconCache = new Dictionary<string, Texture2D>();
        private static string _itemSearchLast = "";
        private static bool _itemScopeLast;
        private static string _levelTarget = "9";
        private static string _statDeltaText = "10";
        private static string _loadoutDeltaText = "10";
        private static string _loreAmountText = "100";
        private static string _profileText = "读取档案中...";
        private static float _profileNextAt;
        private static string _pendingRestore = "";
        private static string _pendingDelete = "";
        private static string _lastBackup = "";
        private static bool _autoBackupDone;
        private static bool _profileSavePending;
        private static int _profileSaveRetriesLeft;
        private static float _profileSaveNextAt;
        private static Dictionary<string, bool> _statPick = new Dictionary<string, bool>();

        private const string StatKeys = "STR,VIT,INT,AWR,TAL,SPD,LCK,DEF,RES,EVD,ACC,ATK,MAG,PHY,PRW,CRT,CRTD,HP,FOC";
        private static readonly string[] StatKeyArr = StatKeys.Split(',');
        private static readonly string[] StatLabelArr = new string[]
        {
            "STR 力量", "VIT 体质", "INT 智力", "AWR 意识", "TAL 天赋",
            "SPD 速度", "LCK 幸运", "DEF 防御", "RES 抗性", "EVD 闪避",
            "ACC 精准", "ATK 攻击", "MAG 魔法", "PHY 物理", "PRW 掠夺",
            "CRT 暴击", "CRTD 暴伤", "HP 生命上限", "FOC 专注上限"
        };
        private static readonly string[] ItemCategoryNames = new string[] { "全部", "武器", "装备", "饰品", "草药", "卷轴", "工具", "消耗品", "其他" };

        private sealed class ItemSubGroup
        {
            public string Label;
            public int[] Types;
            public bool Other;
            public ItemSubGroup(string label, int[] types, bool other)
            {
                Label = label;
                Types = types;
                Other = other;
            }
        }

        private static ItemSubGroup[] _subWeapons, _subEquips, _subConsumables;

        private static void EnsureSubGroups()
        {
            if (_subWeapons != null) return;
            // 细类按游戏内部 eItemTypes 划分。索引 0 固定为“全部”，最后一项“其他”收纳未列出的同类物品。
            _subWeapons = new ItemSubGroup[]
            {
                new ItemSubGroup("全部", null, false),
                new ItemSubGroup("剑", new int[] { 21, 22, 23, 24, 25 }, false),
                new ItemSubGroup("斧", new int[] { 19, 20 }, false),
                new ItemSubGroup("钝器", new int[] { 26, 27 }, false),
                new ItemSubGroup("弓", new int[] { 30, 31, 35 }, false),
                new ItemSubGroup("火枪", new int[] { 34 }, false),
                new ItemSubGroup("法杖", new int[] { 39, 40 }, false),
                new ItemSubGroup("魔杖", new int[] { 43 }, false),
                new ItemSubGroup("法球", new int[] { 45 }, false),
                new ItemSubGroup("琴", new int[] { 36 }, false),
                new ItemSubGroup("长矛", new int[] { 37, 38, 46 }, false),
                new ItemSubGroup("书", new int[] { 28 }, false),
                new ItemSubGroup("其他", null, true)
            };
            _subEquips = new ItemSubGroup[]
            {
                new ItemSubGroup("全部", null, false),
                new ItemSubGroup("盾牌", new int[] { 47, 48 }, false),
                new ItemSubGroup("头盔", new int[] { 49, 50, 51 }, false),
                new ItemSubGroup("护甲", new int[] { 52, 53, 54 }, false),
                new ItemSubGroup("手套", new int[] { 55, 56, 57 }, false),
                new ItemSubGroup("靴子", new int[] { 58, 59, 60 }, false),
                new ItemSubGroup("其他", null, true)
            };
            _subConsumables = new ItemSubGroup[]
            {
                new ItemSubGroup("全部", null, false),
                new ItemSubGroup("消耗品", new int[] { 9 }, false),
                new ItemSubGroup("酒", new int[] { 6 }, false),
                new ItemSubGroup("糖果", new int[] { 10 }, false),
                new ItemSubGroup("鱼", new int[] { 11 }, false),
                new ItemSubGroup("塔罗", new int[] { 15 }, false),
                new ItemSubGroup("其他", null, true)
            };
        }

        private static ItemSubGroup[] GetSubGroups(int category)
        {
            EnsureSubGroups();
            switch (category)
            {
                case 1: return _subWeapons;
                case 2: return _subEquips;
                case 7: return _subConsumables;
                default: return null;
            }
        }

        private static bool SubGroupMatches(ItemSubGroup[] groups, int subIndex, int itemType)
        {
            if (subIndex <= 0 || groups == null || subIndex >= groups.Length) return true;
            if (itemType < 0) return false;
            ItemSubGroup g = groups[subIndex];
            if (!g.Other)
            {
                if (g.Types == null || g.Types.Length == 0) return true;
                for (int i = 0; i < g.Types.Length; i++) if (g.Types[i] == itemType) return true;
                return false;
            }
            for (int i = 1; i < groups.Length; i++)
            {
                ItemSubGroup named = groups[i];
                if (named.Other || named.Types == null) continue;
                for (int j = 0; j < named.Types.Length; j++) if (named.Types[j] == itemType) return false;
            }
            return true;
        }

        private static string SubGroupLabel(ItemSubGroup[] groups, int subIndex)
        {
            if (groups == null || groups.Length == 0) return "";
            if (subIndex < 0 || subIndex >= groups.Length) return groups[0].Label;
            return groups[subIndex].Label;
        }

        private static Texture2D GetSubGroupIcon(int category, int subIndex)
        {
            ItemSubGroup[] groups = GetSubGroups(category);
            if (groups == null || subIndex < 0 || subIndex >= groups.Length) return null;
            string key = category + ":" + subIndex;
            Texture2D cached;
            if (_subIconCache.TryGetValue(key, out cached)) return cached;
            Texture2D tex = null;
            int probes = 0;
            try
            {
                string[] all = Game.AllItemNames();
                for (int i = 0; i < all.Length; i++)
                {
                    string n = all[i];
                    if (Game.ItemCategory(n) != category) continue;
                    if (!SubGroupMatches(groups, subIndex, Game.GetItemType(n))) continue;
                    tex = Game.GetItemIconTexture(n);
                    if (tex != null) break;
                    probes++;
                    if (probes >= 16) break;
                }
            }
            catch (Exception) { tex = null; }
            _subIconCache[key] = tex;
            return tex;
        }

        private void Awake()
        {
            _log = Logger;
            _keyPanel = Config.Bind("Hotkeys", "Panel", KeyCode.F10, "显示/隐藏面板");
            _keyGold = Config.Bind("Hotkeys", "Gold", KeyCode.F2, "给选中角色加金币");
            _keyHeal = Config.Bind("Hotkeys", "Heal", KeyCode.F3, "选中角色回满并复活");
            _keyStat = Config.Bind("Hotkeys", "Stats", KeyCode.F4, "选中角色全属性增加");
            _keyLevel = Config.Bind("Hotkeys", "LevelUp", KeyCode.F5, "选中角色升一级");
            _keyItem = Config.Bind("Hotkeys", "GiveItem", KeyCode.F6, "按面板当前物品和数量给选中角色");
            _keyPack = Config.Bind("Hotkeys", "ItemPack", KeyCode.F7, "给选中角色发放常用道具包");
            _keyGod = Config.Bind("Hotkeys", "GodMode", KeyCode.F8, "无敌开关（队友不掉血）");
            _keyOneHit = Config.Bind("Hotkeys", "OneHit", KeyCode.F11, "秒杀开关（敌人受伤极大）");
            _cfgGold = Config.Bind("Values", "GoldAmount", 1000, "每次加的金币数");
            _cfgStat = Config.Bind("Values", "StatDelta", 10, "每次全属性增加的点数");
            _cfgMove = Config.Bind("Values", "MoveAmount", 10, "每次加的行动力");
            _cfgLore = Config.Bind("Values", "LoreAmount", 100, "每次增加的总学识");
            _cfgLoadout = Config.Bind("Values", "LoadoutPoints", 10, "每次给选中角色增加的装备点/配给点数");
            _statDeltaText = _cfgStat.Value.ToString();
            _loadoutDeltaText = _cfgLoadout.Value.ToString();
            _loreAmountText = _cfgLore.Value.ToString();
            for (int i = 0; i < StatKeyArr.Length; i++) _statPick[StatKeyArr[i]] = true;
            _tab = 0;

            _harmony = new Harmony(GUID);
            PatchGameLoopHooks();
            try
            {
                Game.PatchSkills(_harmony);
                Logger.LogInfo("Patched character skill queries");
            }
            catch (Exception e) { Logger.LogWarning("Skill patch skipped: " + Unwrap(e).Message); }
            TryPatch();
            Logger.LogInfo("FTK2Cheat loaded. " + (Game.Ready ? "Game API ready." : "Game API not ready yet: " + Game.LastError));
        }

        private void PatchGameLoopHooks()
        {
            try
            {
                if (_routerPostfix == null)
                {
                    _routerPostfix = typeof(FTK2CheatPlugin).GetMethod("RouterTick", BindingFlags.Static | BindingFlags.NonPublic);
                }
                if (_audioGuiPostfix == null)
                {
                    _audioGuiPostfix = typeof(FTK2CheatPlugin).GetMethod("AudioGuiTick", BindingFlags.Static | BindingFlags.NonPublic);
                }
                Type routerType = Game.FindGameType("RouterMono");
                MethodInfo routerUpdate = routerType == null ? null : routerType.GetMethod("Update", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (routerUpdate == null) throw new Exception("RouterMono.Update not found");
                _harmony.Patch(routerUpdate, postfix: new HarmonyMethod(_routerPostfix));

                Type audioGuiType = Game.FindGameType("AudioGUI");
                MethodInfo audioOnGui = audioGuiType == null ? null : audioGuiType.GetMethod("OnGUI", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (audioOnGui == null) throw new Exception("AudioGUI.OnGUI not found");
                _harmony.Patch(audioOnGui, postfix: new HarmonyMethod(_audioGuiPostfix));
                Logger.LogInfo("Patched RouterMono.Update + AudioGUI.OnGUI");

                try
                {
                    Type inputType = Game.FindGameType("InputController");
                    MethodInfo hideCursor = inputType == null ? null : inputType.GetMethod("_checkHideCursor", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                    if (hideCursor != null)
                    {
                        if (_hideCursorPrefix == null) _hideCursorPrefix = typeof(FTK2CheatPlugin).GetMethod("HideCursorPrefix", BindingFlags.Static | BindingFlags.NonPublic);
                        _harmony.Patch(hideCursor, prefix: new HarmonyMethod(_hideCursorPrefix));
                        Logger.LogInfo("Patched InputController._checkHideCursor");
                    }
                    else
                    {
                        Logger.LogWarning("InputController._checkHideCursor not found; cursor keep-visible patch skipped.");
                    }
                }
                catch (Exception ce)
                {
                    Logger.LogWarning("Cursor patch skipped: " + Unwrap(ce).Message);
                }
                try
                {
                    Type pmType = Game.FindGameType("PartyManagementDirector");
                    MethodInfo loadoutMethod = pmType == null ? null : pmType.GetMethod("_getLoadoutPoints", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, new Type[] { typeof(global::Entity) }, null);
                    if (loadoutMethod != null)
                    {
                        if (_loadoutPostfix == null) _loadoutPostfix = typeof(FTK2CheatPlugin).GetMethod("LoadoutPointsPostfix", BindingFlags.Static | BindingFlags.NonPublic);
                        _harmony.Patch(loadoutMethod, postfix: new HarmonyMethod(_loadoutPostfix));
                        Logger.LogInfo("Patched PartyManagementDirector._getLoadoutPoints");
                    }
                    else
                    {
                        Logger.LogWarning("PartyManagementDirector._getLoadoutPoints not found; unlimited loadout patch skipped.");
                    }
                }
                catch (Exception le)
                {
                    Logger.LogWarning("Loadout patch skipped: " + Unwrap(le).Message);
                }
            }
            catch (Exception e)
            {
                Logger.LogError("Game loop hook failed: " + Unwrap(e).Message);
            }
        }

        private static void TryPatch()
        {
            if (_patched) return;
            if (Time.unscaledTime < _nextPatchTry) return;
            _nextPatchTry = Time.unscaledTime + 1f;
            try
            {
                if (!Game.Init()) return;
                if (Game.AddHealthCoreMethod == null)
                {
                    Game.LastError = "CharacterHelper.AddHealth core overload not found";
                    return;
                }
                if (_prefixMethod == null)
                {
                    _prefixMethod = typeof(FTK2CheatPlugin).GetMethod("AddHealthCorePrefix", BindingFlags.Static | BindingFlags.NonPublic);
                }
                _harmony.Patch(Game.AddHealthCoreMethod, prefix: new HarmonyMethod(_prefixMethod));
                _patched = true;
                _log.LogInfo("Patched " + Game.AddHealthCoreMethod.DeclaringType.FullName + "." + Game.AddHealthCoreMethod.Name + " (ref overload)");
            }
            catch (Exception e)
            {
                Game.LastError = Unwrap(e).Message;
                if (!_patchFailLogged)
                {
                    _patchFailLogged = true;
                    _log.LogWarning("Patch deferred: " + Game.LastError);
                }
            }
        }

        private static bool AddHealthCorePrefix(global::Entity pEntity, ref int pValue)
        {
            if (pValue >= 0) return true;
            try
            {
                if (_godMode && Game.IsFriendly(pEntity)) return false;
                if (_oneHit && Game.IsEnemy(pEntity)) pValue = -99999;
            }
            catch (Exception)
            {
            }
            return true;
        }

        private static void RouterTick()
        {
            if (_showPanel && !Cursor.visible) Cursor.visible = true;
            ProcessHotkeys();
            ProcessProfileSave();
            // 兜底：如果游戏循环钩子错过了首次注册，则在这里补挂伤害补丁。
            if (!_patched) TryPatch();
        }

        private static bool HideCursorPrefix()
        {
            return !_showPanel;
        }

        private static void LoadoutPointsPostfix(ref int __result)
        {
            if (_unlimitedLoadout) __result = Math.Max(__result, 999);
        }

        private static void AudioGuiTick()
        {
            DrawPanel();
        }

        private static void ProcessHotkeys()
        {
            if (HotkeyDown(_keyPanel.Value)) _showPanel = !_showPanel;
            if (HotkeyDown(_keyGold.Value)) AddGold();
            if (HotkeyDown(_keyHeal.Value)) HealParty();
            if (HotkeyDown(_keyStat.Value)) BuffStats();
            if (HotkeyDown(_keyLevel.Value)) LevelUpParty(false);
            if (HotkeyDown(_keyItem.Value)) GiveItem();
            if (HotkeyDown(_keyPack.Value)) GivePack(Game.PackItems, "常用道具包");
            if (HotkeyDown(_keyGod.Value)) ToggleGod();
            if (HotkeyDown(_keyOneHit.Value)) ToggleOneHit();
        }

        private static bool HotkeyDown(KeyCode kc)
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return false;
            string name = kc.ToString();
            if (name.StartsWith("Alpha") && name.Length == 6) name = "Digit" + name.Substring(5);
            if (name == "Return") name = "Enter";
            Key key;
            if (!Enum.TryParse<Key>(name, true, out key)) return false;
            return kb[key].wasPressedThisFrame;
        }

        private static Exception Unwrap(Exception e)
        {
            TargetInvocationException tie = e as TargetInvocationException;
            if (tie != null && tie.InnerException != null) return tie.InnerException;
            return e;
        }

        internal static void Warn(string message)
        {
            if (_log != null) _log.LogWarning(message);
        }

        private static void Notify(string s)
        {
            _status = s;
            _log.LogInfo(s);
        }

        private static void Fail(string action, Exception e)
        {
            string msg = action + " 失败: " + Unwrap(e).Message;
            _status = msg;
            _log.LogError(msg);
        }

        private static int ParseQty(string text, int fallback)
        {
            int q;
            if (!int.TryParse((text ?? "").Trim(), out q)) q = fallback;
            if (q < 1) q = 1;
            if (q > 999) q = 999;
            return q;
        }

        private static int ParseDelta(string text, int fallback)
        {
            int d;
            if (!int.TryParse((text ?? "").Trim(), out d)) d = fallback;
            if (d > 99999) d = 99999;
            if (d < -99999) d = -99999;
            return d;
        }

        private static void SyncSelection(List<object> party)
        {
            int count = party == null ? 0 : party.Count;
            if (_selected.Count == count) return;
            List<bool> next = new List<bool>(count);
            for (int i = 0; i < count; i++) next.Add(i < _selected.Count ? _selected[i] : true);
            _selected = next;
        }

        private static List<object> TargetsOrWarn()
        {
            List<object> party = Game.GetParty();
            SyncSelection(party);
            if (party.Count == 0)
            {
                Notify("没有找到冒险中的玩家角色。");
                return null;
            }
            List<object> targets = new List<object>();
            for (int i = 0; i < party.Count; i++) if (_selected[i]) targets.Add(party[i]);
            if (targets.Count == 0)
            {
                Notify("没有选中任何角色（先在上方勾选）。");
                return null;
            }
            return targets;
        }

        private static string SaveDir
        {
            get
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                return Path.Combine(Path.Combine(Path.Combine(Path.Combine(Path.Combine(home, "AppData"), "LocalLow"), "IronOak Games"), "For The King II"));
            }
        }

        private static string BackupRootDir
        {
            get { return Path.Combine(Path.Combine(Paths.PluginPath, "FTK2Cheat"), "backups"); }
        }

        private static void CopyDirectory(string source, string dest)
        {
            Directory.CreateDirectory(dest);
            foreach (string file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), true);
            }
            foreach (string sub in Directory.GetDirectories(source))
            {
                CopyDirectory(sub, Path.Combine(dest, Path.GetFileName(sub)));
            }
        }

        private static bool CreateBackup(string reason, out string name, out string error)
        {
            name = "backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + reason;
            string dest = Path.Combine(BackupRootDir, name);
            string userFile = Path.Combine(SaveDir, "User.ftk2");
            string runsDir = Path.Combine(SaveDir, "GameRuns");
            if (!File.Exists(userFile))
            {
                error = "未找到存档文件 " + userFile;
                return false;
            }
            Directory.CreateDirectory(dest);
            File.Copy(userFile, Path.Combine(dest, "User.ftk2"), true);
            int runCount = 0;
            if (Directory.Exists(runsDir))
            {
                CopyDirectory(runsDir, Path.Combine(dest, "GameRuns"));
                runCount = Directory.GetFiles(runsDir, "*.ftk2").Length;
            }
            File.WriteAllText(Path.Combine(dest, "backup_info.txt"),
                "time=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\nreason=" + reason + "\r\nruns=" + runCount + "\r\n");
            error = "";
            return true;
        }

        private static bool RestoreBackup(string backupDir, out string error)
        {
            string userSrc = Path.Combine(backupDir, "User.ftk2");
            if (!File.Exists(userSrc))
            {
                error = "备份里缺少 User.ftk2";
                return false;
            }
            string userDst = Path.Combine(SaveDir, "User.ftk2");
            string runsSrc = Path.Combine(backupDir, "GameRuns");
            string runsDst = Path.Combine(SaveDir, "GameRuns");
            File.Copy(userSrc, userDst, true);
            if (Directory.Exists(runsSrc))
            {
                Directory.CreateDirectory(runsDst);
                foreach (string old in Directory.GetFiles(runsDst, "*.ftk2")) File.Delete(old);
                CopyDirectory(runsSrc, runsDst);
            }
            error = "";
            return true;
        }

        private static string[] GetBackups()
        {
            try
            {
                if (!Directory.Exists(BackupRootDir)) return new string[0];
                string[] dirs = Directory.GetDirectories(BackupRootDir, "backup_*");
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                Array.Reverse(dirs);
                return dirs;
            }
            catch (Exception)
            {
                return new string[0];
            }
        }

        private static bool EnsureAutoBackup()
        {
            if (_autoBackupDone) return true;
            try
            {
                if (!File.Exists(Path.Combine(SaveDir, "User.ftk2")))
                {
                    _autoBackupDone = true;
                    return true;
                }
                string name, err;
                if (!CreateBackup("auto", out name, out err))
                {
                    Notify("自动备份失败，已取消本次修改: " + err);
                    return false;
                }
                _autoBackupDone = true;
                _lastBackup = name;
                _log.LogInfo("自动备份存档: " + name);
                return true;
            }
            catch (Exception e)
            {
                Notify("自动备份失败，已取消本次修改: " + Unwrap(e).Message);
                return false;
            }
        }

        private static void ManualBackup()
        {
            try
            {
                string name, err;
                if (!CreateBackup("manual", out name, out err))
                {
                    Notify("备份失败: " + err);
                    return;
                }
                _lastBackup = name;
                Notify("已备份存档: " + name);
            }
            catch (Exception e) { Fail("备份存档", e); }
        }

        private static void StageOrConfirmRestore(string dir)
        {
            _pendingDelete = "";
            if (_pendingRestore != dir)
            {
                _pendingRestore = dir;
                Notify("再点一次“确认恢复”将用 " + Path.GetFileName(dir) + " 覆盖当前存档。");
                return;
            }
            _pendingRestore = "";
            try
            {
                string preName, preErr;
                CreateBackup("pre_restore", out preName, out preErr);
                _lastBackup = preName;
                string err;
                if (!RestoreBackup(dir, out err))
                {
                    Notify("恢复失败: " + err);
                    return;
                }
                Notify("已恢复存档 " + Path.GetFileName(dir) + "。请回到主菜单重新读档或重启游戏后生效。");
            }
            catch (Exception e) { Fail("恢复存档", e); }
        }

        private static void StageOrConfirmDelete(string dir)
        {
            _pendingRestore = "";
            if (_pendingDelete != dir)
            {
                _pendingDelete = dir;
                Notify("再点一次“确认删除”将永久删除备份 " + Path.GetFileName(dir) + "。");
                return;
            }
            _pendingDelete = "";
            try
            {
                string full = Path.GetFullPath(dir);
                string root = Path.GetFullPath(BackupRootDir).TrimEnd('\\') + "\\";
                string name = Path.GetFileName(full);
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                    !name.StartsWith("backup_", StringComparison.OrdinalIgnoreCase))
                {
                    Notify("删除失败：备份路径不在插件备份目录内。");
                    return;
                }
                if (!Directory.Exists(full))
                {
                    Notify("删除失败：备份已经不存在。");
                    return;
                }
                Directory.Delete(full, true);
                if (_lastBackup == name) _lastBackup = "";
                Notify("已删除备份 " + name + "。");
            }
            catch (Exception e) { Fail("删除备份", e); }
        }

        private static void AddGold()
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            if (!EnsureAutoBackup()) return;
            try
            {
                int amt = _cfgGold.Value;
                if (amt < 1) amt = 1;
                int n = Game.AddGold(targets, amt);
                if (n == 0) { Notify("没有找到冒险中的玩家角色。"); return; }
                Game.RefreshUI();
                Notify("已给 " + n + " 名选中角色各加 " + amt + " 金币。");
            }
            catch (Exception e) { Fail("加金币", e); }
        }

        private static void HealParty()
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            if (!EnsureAutoBackup()) return;
            try
            {
                int n = Game.HealParty(targets);
                if (n == 0) { Notify("没有可回满的目标角色。"); return; }
                Game.RefreshUI();
                Notify("已回满 " + n + " 名选中角色的生命/专注，并尝试复活。");
            }
            catch (Exception e) { Fail("回满/复活", e); }
        }

        private static void AddMovement()
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            if (!EnsureAutoBackup()) return;
            try
            {
                int amt = _cfgMove.Value;
                if (amt == 0) { Notify("行动力增量不能为 0。"); return; }
                int n = Game.AddMovement(targets, amt);
                if (n == 0) { Notify("没有可加行动力的目标角色。"); return; }
                Game.RefreshUI();
                Notify("已给 " + n + " 名选中角色 " + (amt > 0 ? "+" : "") + amt + " 行动力。");
            }
            catch (Exception e) { Fail("加行动力", e); }
        }

        private static void BuffStats()
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            try
            {
                int delta = _cfgStat.Value;
                if (delta == 0) { Notify("属性增量不能为 0。"); return; }
                if (!EnsureAutoBackup()) return;
                int n = Game.BuffStats(targets, delta, StatKeyArr);
                if (n == 0) { Notify("没有可修改的目标角色。"); return; }
                Game.RefreshUI();
                Notify("已给 " + n + " 名选中角色全属性 " + (delta > 0 ? "+" : "") + delta + "。" + (delta > 0 ? "（可撤销）" : ""));
            }
            catch (Exception e) { Fail("加属性", e); }
        }

        private static void BuffPicked(bool negative)
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            try
            {
                List<string> keys = new List<string>();
                for (int i = 0; i < StatKeyArr.Length; i++)
                {
                    if (_statPick.ContainsKey(StatKeyArr[i]) && _statPick[StatKeyArr[i]]) keys.Add(StatKeyArr[i]);
                }
                if (keys.Count == 0)
                {
                    Notify("请先在属性页勾选至少一项属性。");
                    return;
                }
                int delta = ParseDelta(_statDeltaText, _cfgStat.Value);
                if (delta == 0) { Notify("属性增量不能为 0。"); return; }
                delta = negative ? -Math.Abs(delta) : Math.Abs(delta);
                if (!EnsureAutoBackup()) return;
                int n = Game.BuffStats(targets, delta, keys.ToArray());
                if (n == 0) { Notify("没有可修改的目标角色。"); return; }
                Game.RefreshUI();
                Notify("已给 " + n + " 名选中角色的 " + keys.Count + " 项属性 " + (delta > 0 ? "+" : "") + delta + "。" + (delta > 0 ? "（可撤销）" : ""));
            }
            catch (Exception e) { Fail("属性修改", e); }
        }

        private static void GrowMaxVitals()
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            try
            {
                int delta = Math.Abs(ParseDelta(_statDeltaText, _cfgStat.Value));
                if (delta == 0) { Notify("上限增量不能为 0。"); return; }
                if (!EnsureAutoBackup()) return;
                int n = Game.GrowMaxVitals(targets, delta);
                if (n == 0) { Notify("没有可修改的目标角色。"); return; }
                Game.RefreshUI();
                Notify("已给 " + n + " 名选中角色 生命上限 +" + delta + "、专注补到上限并回满（专注上限 9）。");
            }
            catch (Exception e) { Fail("上限与回满", e); }
        }

        private static void UndoStats()
        {
            try
            {
                string msg;
                int n = Game.UndoStats(out msg);
                if (n > 0) Game.RefreshUI();
                Notify(msg);
            }
            catch (Exception e) { Fail("撤销属性", e); }
        }

        private static void LevelUpParty(bool toCap)
        {
            LevelUpParty(toCap, 0);
        }

        private static void LevelUpToTarget()
        {
            int target;
            if (!int.TryParse((_levelTarget ?? "").Trim(), out target) || target < 1 || target > 99)
            {
                Notify("目标等级请填 1~99 的整数。");
                return;
            }
            LevelUpParty(false, target);
        }

        private static void LevelUpParty(bool toCap, int targetLevel)
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            try
            {
                if (!EnsureAutoBackup()) return;
                string msg;
                int n = Game.LevelUpParty(targets, toCap, targetLevel, out msg);
                if (n > 0) Game.RefreshUI();
                Notify(msg);
            }
            catch (Exception e) { Fail("升级", e); }
        }

        private static void GiveItem()
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            try
            {
                string name = (_itemName ?? "").Trim();
                if (name.Length == 0) { Notify("物品配置名是空的。"); return; }
                if (name == "LANTERN_GRAVEDIGGER" && !Game.HasItemConfig(name))
                {
                    Notify("无编号灯笼没有独立配置，请在常用表中选择灵魂灯笼 _00 至 _03。");
                    return;
                }
                int qty = ParseQty(_itemQty, 1);
                if (!EnsureAutoBackup()) return;
                int n = Game.GiveItem(targets, name, qty);
                string label = Game.ItemLabel(name);
                if (n == 0) { Notify("未检测到目标物品增加，请核对背包和物品配置。"); return; }
                Game.RefreshUI();
                Notify(n + "/" + targets.Count + " 名角色的 " + label + " 数量已增加（每人请求 " + qty + " 件）。");
            }
            catch (Exception e) { Fail("发物品", e); }
        }

        private static void RemoveItem()
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            try
            {
                string name = (_itemName ?? "").Trim();
                if (name.Length == 0) { Notify("物品配置名是空的。"); return; }
                int qty = ParseQty(_itemQty, 1);
                if (!EnsureAutoBackup()) return;
                int removed = Game.TakeItem(targets, name, qty);
                string label = Game.ItemLabel(name);
                Game.RefreshUI();
                if (removed == 0) Notify("选中角色身上没有 " + label + "。");
                else Notify("已从选中角色身上移除 " + label + " x" + removed + "。");
            }
            catch (Exception e) { Fail("移除物品", e); }
        }

        private static void GivePack(string[] items, string packName)
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            try
            {
                if (!EnsureAutoBackup()) return;
                int n = Game.GiveItemPack(targets, items, 3);
                if (n == 0) { Notify("没有可发放道具的目标角色。"); return; }
                Game.RefreshUI();
                Notify("已给 " + n + " 名选中角色发放" + packName + "（" + items.Length + " 种，每样 x3）。");
            }
            catch (Exception e) { Fail("发道具包", e); }
        }

        private static void ToggleGod()
        {
            _godMode = !_godMode;
            Notify(_godMode ? "无敌: 开（友方角色不再掉血）" : "无敌: 关");
        }

        private static void ToggleOneHit()
        {
            _oneHit = !_oneHit;
            Notify(_oneHit ? "秒杀: 开（敌方受到的伤害变为 -99999）" : "秒杀: 关");
        }

        private static void AddLoadoutPoints(int sign)
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            try
            {
                int amount = ParseDelta(_loadoutDeltaText, Math.Abs(_cfgLoadout.Value));
                if (amount < 0) amount = -amount;
                if (amount == 0) { Notify("装备点增量不能为 0。"); return; }
                int delta = sign < 0 ? -amount : amount;
                string msg;
                int changed = Game.AddLoadoutPoints(targets, delta, EnsureAutoBackup, out msg);
                if (changed < 0) return; // 备份失败，保留具体错误提示
                if (changed > 0) Game.RefreshUI();
                Notify(msg);
            }
            catch (Exception e) { Fail("修改装备点", e); }
        }

        private static void ToggleUnlimitedLoadout()
        {
            _unlimitedLoadout = !_unlimitedLoadout;
            Game.RefreshUI();
            if (_unlimitedLoadout) { Notify("无限装备点已开启，配给界面至少可用 999 点。"); return; }
            List<string> deficits = new List<string>();
            foreach (object e in Game.GetParty())
            {
                int points = Game.GetLoadoutPoints(e);
                if (points < 0 && points != -99999) deficits.Add(Game.CharacterShortName(e) + " 缺 " + (-points) + " 点");
            }
            if (deficits.Count == 0) Notify("无限装备点已关闭。");
            else Notify("无限装备点已关闭，" + string.Join("、", deficits.ToArray()) + "。可能无法开始冒险，请退回物品、补足装备点或重新开启。");
        }

        private static void UnlockAllSkins()
        {
            try
            {
                if (!EnsureAutoBackup()) return;
                string err;
                int n = Game.UnlockAllSkins(out err);
                _profileNextAt = 0f;
                if (n > 0) RequestProfileSave();
                string msg = n > 0 ? "已解锁 " + n + " 个皮肤。" : "没有需要解锁的皮肤（或已全部拥有）。";
                if (!string.IsNullOrEmpty(err)) msg += " " + err;
                Notify(msg);
                _log.LogInfo("[档案] " + msg);
            }
            catch (Exception e) { Fail("解锁皮肤", e); }
        }

        private static void UnlockAllLore()
        {
            try
            {
                if (!EnsureAutoBackup()) return;
                string err;
                int n = Game.UnlockAllLoreStore(out err);
                _profileNextAt = 0f;
                if (n > 0) RequestProfileSave();
                string msg = n > 0 ? "已解锁 " + n + " 个学识商店条目。" : "没有需要解锁的学识商店条目（或已全部拥有）。";
                if (!string.IsNullOrEmpty(err)) msg += " " + err;
                Notify(msg);
                _log.LogInfo("[档案] " + msg);
            }
            catch (Exception e) { Fail("解锁学识商店", e); }
        }

        private static void AddLore()
        {
            try
            {
                int amount;
                if (!int.TryParse((_loreAmountText ?? "").Trim(), out amount) || amount < 1 || amount > 1000000)
                {
                    Notify("总学识数量请填 1~1000000 的整数。");
                    return;
                }
                if (!EnsureAutoBackup()) return;
                string err;
                bool ok = Game.AddLore(amount, out err);
                _profileNextAt = 0f;
                if (ok) RequestProfileSave();
                string msg = ok ? ("已增加总学识 +" + amount + "。") : ("加学识失败: " + err);
                if (ok && !string.IsNullOrEmpty(err)) msg += " " + err;
                Notify(msg);
                _log.LogInfo("[档案] " + msg);
            }
            catch (Exception e) { Fail("加学识", e); }
        }

        private static void RequestProfileSave()
        {
            _profileSavePending = true;
            _profileSaveRetriesLeft = 6;
            _profileSaveNextAt = Time.unscaledTime + 0.4f;
        }

        private static void ProcessProfileSave()
        {
            if (!_profileSavePending) return;
            float now = Time.unscaledTime;
            if (now < _profileSaveNextAt) return;
            if (Game.IsUserSaveInFlight())
            {
                _profileSaveNextAt = now + 0.4f;
                return;
            }
            string err;
            if (Game.SaveProfile(out err))
            {
                _profileSaveRetriesLeft--;
                _profileSaveNextAt = now + 1.2f;
            }
            else
            {
                _profileSaveRetriesLeft--;
                _profileSaveNextAt = now + 0.8f;
                _log.LogWarning("档案保存失败: " + err);
            }
            if (_profileSaveRetriesLeft <= 0) _profileSavePending = false;
        }

        private static readonly Dictionary<long,GUIStyle> _tiles=new Dictionary<long,GUIStyle>();
        private static readonly Dictionary<int,GUIStyle> _typeStyles=new Dictionary<int,GUIStyle>();
        private static readonly Dictionary<int,Texture2D> _icons=new Dictionary<int,Texture2D>();
        private static GUIStyle _input;
        private static int _lastWidth, _lastHeight;
        private static float _zoom=1f;
        private static Color Dye(int rgb)
        {
            return new Color((rgb>>16)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,1f);
        }
        private static bool Paint { get { return Event.current.type==EventType.Repaint; } }
        private static GUIStyle Face(int size,bool bold,int align=0,bool wrap=false)
        {
            int index=size*16+align+(bold?4:0)+(wrap?8:0);
            GUIStyle g;
            if (_typeStyles.TryGetValue(index,out g)) return g;
            g=new GUIStyle();
            g.font=_font;
            g.fontSize=size;
            g.fontStyle=bold ? FontStyle.Bold : FontStyle.Normal;
            g.alignment=align==1 ? TextAnchor.MiddleCenter : align==2 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            g.wordWrap=wrap;
            g.clipping=TextClipping.Clip;
            _typeStyles[index]=g;
            return g;
        }
        private static int WidthOf(string value,int size)
        {
            if (string.IsNullOrEmpty(value)) return 0;
            return (int)Math.Ceiling(Face(size,false).CalcSize(new GUIContent(value)).x);
        }
        private static void Txt(int x,int y,int w,int h,string s,int size,int color,int align=0,bool bold=false,bool wrap=false)
        {
            if(!Paint || string.IsNullOrEmpty(s)) return;
            GUIContent c=new GUIContent(s);
            GUIStyle g=Face(size,bold,align,wrap);
            while(size>11 && (wrap ? g.CalcHeight(c,w)>h : g.CalcSize(c).x>w)) g=Face(--size,bold,align,wrap);
            g.normal.textColor=Dye(color);
            g.Draw(new Rect(x,y,w,h),c,false,false,false,false);
        }
        private static void Tile(int x,int y,int w,int h,int color,int edge=0)
        {
            if(!Paint || w<1 || h<1) return;
            if(w<14 || h<14)
            {
                Color old=GUI.color;
                GUI.color=Dye(color);
                GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
                GUI.color=old;
                return;
            }
            long key=((long)color<<24)+(long)edge;
            GUIStyle g;
            if(!_tiles.TryGetValue(key,out g))
            {
                Texture2D tex=new Texture2D(16,16,TextureFormat.RGBA32,false);
                tex.hideFlags=HideFlags.HideAndDontSave;
                tex.wrapMode=TextureWrapMode.Clamp;
                for(int j=0;j<16;j++) for(int i=0;i<16;i++)
                {
                    float dx=Math.Max(0,Math.Abs(i-7.5f)-2),dy=Math.Max(0,Math.Abs(j-7.5f)-2);
                    float d=6f-(float)Math.Sqrt(dx*dx+dy*dy);
                    Color tone=Dye(color);
                    if(edge!=0) tone=Color.Lerp(Dye(edge),tone,Mathf.Clamp01(d-0.5f));
                    tone.a=Mathf.Clamp01(d+0.5f);
                    tex.SetPixel(i,j,tone);
                }
                tex.Apply(false,true);
                g=new GUIStyle(); g.normal.background=tex; g.border=new RectOffset(7,7,7,7);
                _tiles[key]=g;
            }
            g.Draw(new Rect(x,y,w,h),GUIContent.none,false,false,false,false);
        }
        private static void Glyph(int x,int y,int size,int index,int color)
        {
            if(!Paint) return;
            Texture2D icon;
            if(!_icons.TryGetValue(index,out icon))
            {
                icon=new Texture2D(48,48,TextureFormat.RGBA32,true);
                icon.hideFlags=HideFlags.HideAndDontSave;
                icon.wrapMode=TextureWrapMode.Clamp;
                float[] alpha=new float[48*48];
                foreach(string line in Symbols[index].Split('|'))
                {
                    string[] p=line.Split(' ');
                    for(int n=2;n<p.Length;n+=2)
                    {
                        float ax=int.Parse(p[n-2])*2,ay=int.Parse(p[n-1])*2;
                        float dx=int.Parse(p[n])*2-ax,dy=int.Parse(p[n+1])*2-ay;
                        for(int j=0;j<48;j++) for(int i=0;i<48;i++)
                        {
                            float u=i+0.5f-ax,v=j+0.5f-ay,t=Mathf.Clamp01((u*dx+v*dy)/(dx*dx+dy*dy));
                            u-=t*dx; v-=t*dy;
                            int at=j*48+i;
                            alpha[at]=Math.Max(alpha[at],Mathf.Clamp01(2.45f-(float)Math.Sqrt(u*u+v*v)));
                        }
                    }
                }
                for(int j=0;j<48;j++) for(int i=0;i<48;i++) icon.SetPixel(i,47-j,new Color(1,1,1,alpha[j*48+i]));
                icon.Apply(true,true); _icons[index]=icon;
            }
            Color old=GUI.color;
            GUI.color=Dye(color);
            GUI.DrawTexture(new Rect(x,y,size,size),icon);
            GUI.color=old;
        }
        private static bool Hover(int x,int y,int w,int h)
        {
            return new Rect(x,y,w,h).Contains(Event.current.mousePosition);
        }
        private static bool Hit(int x,int y,int w,int h,bool enabled)
        {
            Rect r=new Rect(x,y,w,h);
            if (Event.current.type==EventType.MouseDown && Event.current.button==0 && r.Contains(Event.current.mousePosition))
                GUIUtility.keyboardControl=0;
            bool active=GUI.enabled;
            GUI.enabled=active && enabled;
            bool result=GUI.Button(r,GUIContent.none,GUIStyle.none);
            GUI.enabled=active;
            return result && enabled;
        }
        private static bool Focused(string id) { return GUI.GetNameOfFocusedControl()=="XiaoXi."+id; }
        private static string Field(int x,int y,int w,int h,string value,string id)
        {
            GUI.SetNextControlName("XiaoXi."+id);
            return GUI.TextField(new Rect(x,y,w,h),value ?? "",id.StartsWith("query",StringComparison.Ordinal)?80:10,_input);
        }
        private static void DragTitle() { GUI.DragWindow(new Rect(0,0,577,58)); }
        private static string[] KeyNames()
        {
            return new string[]{_keyPanel.Value.ToString(),_keyGold.Value.ToString(),_keyHeal.Value.ToString(),
                _keyStat.Value.ToString(),_keyLevel.Value.ToString(),_keyItem.Value.ToString(),_keyPack.Value.ToString(),
                _keyGod.Value.ToString(),_keyOneHit.Value.ToString()};
        }
        private static string Role(object e) { return Game.RoleTitle(e); }
        private static void DrawPanel()
        {
            if(!_showPanel) return;
            if(_input==null)
            {
                try { _font=Font.CreateDynamicFontFromOSFont(new string[]{"Microsoft YaHei UI","Microsoft YaHei","SimHei","Arial"},15); }
                catch(Exception) { _font=null; }
                _input=new GUIStyle(Face(14,false));
                _input.padding=new RectOffset(5,5,0,0);
                _input.normal.textColor=_input.focused.textColor=_input.hover.textColor=_input.active.textColor=Dye(Text);
            }
            int sw=Screen.width, sh=Screen.height;
            if(sw<1 || sh<1) return;
            if(sw!=_lastWidth || sh!=_lastHeight)
            {
                _lastWidth=sw; _lastHeight=sh;
                _zoom=Math.Max(.1f,Math.Min(1.35f,Math.Min((sw-20f)/W,Math.Min((sh-20f)/H,Math.Max(1f,sh/1230f)))));
                _panelRect=new Rect(sw/_zoom-W-12f,Math.Max(8f,Math.Min(28f,(sh/_zoom-H)/2)),W,H);
            }
            _panelRect.x=Mathf.Clamp(_panelRect.x,0f,Mathf.Max(0,sw/_zoom-W));
            _panelRect.y=Mathf.Clamp(_panelRect.y,0f,Mathf.Max(0,sh/_zoom-H));
            Matrix4x4 before=GUI.matrix;
            Color color=GUI.color, background=GUI.backgroundColor, content=GUI.contentColor;
            try
            {
                GUI.matrix=Matrix4x4.Scale(new Vector3(_zoom,_zoom,1f));
                GUI.color=GUI.backgroundColor=GUI.contentColor=Color.white;
                _panelRect=GUI.Window(0x46544B32,_panelRect,DrawWindow,GUIContent.none,GUIStyle.none);
            }
            finally
            {
                GUI.matrix=before;
                GUI.color=color; GUI.backgroundColor=background; GUI.contentColor=content;
            }
        }


        private static bool SubButton(int x,int y,int width,int height,string name,bool selected,int index)
        {
            Texture2D icon=GetSubGroupIcon(_itemCategory,index);
            if(icon==null) return Btn(x,y,width,height,name,selected?Marked:Plain);
            bool clicked=Btn(x,y,width,height,"",selected?Marked:Plain);
            if(Paint) GUI.DrawTexture(new Rect(x+8,y+4,20,20),icon,ScaleMode.ScaleToFit,true);
            Txt(x+31,y,width-35,height,name,13,selected?Gold:Text,1);
            return clicked;
        }
        private static int _abilityTab, _abilityPage;
        private static string _abilityQuery = "", _abilityKey = "", _abilityClass = "";
        private static readonly string[] AbilityTabs = { "技能", "特质", "职业天赋" };

        private static void ApplyAbility(string key, int mode)
        {
            List<object> targets = TargetsOrWarn();
            if (targets == null) return;
            try
            {
                string message;
                int changed = Game.ChangeAbility(targets, key, mode, EnsureAutoBackup, out message);
                if (changed < 0) return;
                if (changed != 0) Game.RefreshUI();
                Notify(message);
            }
            catch (Exception ex) { Fail("修改能力", ex); }
        }

        private const int W = 744, H = 736;
        private const int Ink=0x101A23, Surface=0x16232E, Rim=0x2B404D, Text=0xE9F0F0, Muted=0xA3B7C1,
            Gold=0xF2CB83, Sea=0x70DDC7, Rose=0xFFA49A, Base=0x1D2F3D, Well=0x0C151E;
        private const int Plain=0, Pick=1, Go=2, Risk=3, Quiet=4, Marked=5, Tab=6, SelectedTab=7;
        private static int _backupPage, _partyPage;
        private static bool _keyGuide;
        private static string _hint = "";
        private static int _targets;
        private static string[] _shownKeys;
        private static readonly string[] Symbols = {
            "12 2 21 6 20 15 17 19 12 22 7 19 4 15 3 6 12 2|8 11 12 7 16 11 12 15 8 11",
            "3 8 12 3 21 8 21 18 12 22 3 18 3 8 12 12 21 8|12 12 12 22|8 6 17 10 17 14",
            "12 1 15 9 23 12 15 15 12 23 9 15 1 12 9 9 12 1|4 2 4 6|2 4 6 4|20 18 20 22|18 20 22 20",
            "4 7 20 7|4 17 20 17|9 4 9 10|15 14 15 20",
            "4 3 20 3 20 21 4 21 4 3|8 3 8 11 11 9 14 11 14 3|9 16 15 16",
            "12 3 16 5 18 9 16 13 12 15 8 13 6 9 8 5 12 3|9 14 6 22 12 19 18 22 15 14",
            "2 6 7 11 12 3 17 11 22 6 19 17 5 17 2 6|6 20 18 20|12 11 12 13",
            "4 12 10 18 20 6", "10 3 15 5 17 10 15 15 10 17 5 15 3 10 5 5 10 3|15 15 21 21",
            "6 6 18 18|6 18 18 6", "15 5 8 12 15 19", "9 5 16 12 9 19",
            "12 1 22 12 12 23 2 12 12 1|12 7 16 12 12 17 8 12 12 7",
            "2 4 22 4 22 20 2 20 2 4|6 9 7 9|11 9 12 9|16 9 17 9|8 15 16 15",
            "12 2 21 12 12 22 3 12 12 2"
        };
        private static void Tip(string text) { if (!string.IsNullOrEmpty(text)) _hint = text; }
        private static bool Btn(int x,int y,int w,int h,string label,int kind=Plain,bool enabled=true,int icon=-1,string hint=null)
        {
            bool over = Hover(x,y,w,h);
            if (over) Tip(hint);
            int fg = Text, bg = Base, line = Rim;
            switch(kind)
            {
                case Pick: bg=0x193B3F; line=0x40877D; fg=Sea; break;
                case Go: bg=Gold; line=0xFFDE9C; fg=0x25221B; break;
                case Risk: bg=0x34272D; line=0x654049; fg=Rose; break;
                case Quiet: bg=0; line=0; fg=Muted; break;
                case Marked: bg=0x39332B; line=0xBA9256; fg=Gold; break;
                case Tab: bg=0; line=0; fg=Muted; break;
                case SelectedTab: bg=0x2F2D29; line=0; fg=Gold; break;
            }
            if (!enabled) { fg=0x748893; bg=0x182630; line=0x233642; }
            else if (over)
            {
                if (kind==Go) bg=0xFFDB97;
                else if (kind==Risk) bg=0x513138;
                else if (kind==Pick) bg=0x22514F;
                else if (kind==Marked || kind==SelectedTab) bg=0x4A3D2C;
                else { bg=0x294454; fg=Text; }
            }
            if (bg!=0) Tile(x,y,w,h,bg,line);
            if (kind==SelectedTab) Tile(x+10,y+h-3,w-20,3,Gold);
            int size = kind==Tab || kind==SelectedTab ? 16 : h<30 ? 13 : 14;
            int pad = 0;
            if (icon>=0)
            {
                int d = kind==Tab || kind==SelectedTab ? 19 : 16;
                int dx = label.Length==0 ? (w-d)/2 : Math.Max(7,(w-WidthOf(label,size)-d-8)/2);
                Glyph(x+dx,y+(h-d)/2,d,icon,fg);
                pad = d+7;
            }
            if (label.Length>0) Txt(x+pad+3,y,w-pad-6,h,label,size,fg,1,kind==Go || kind==SelectedTab);
            return Hit(x,y,w,h,enabled);
        }

        private static string Search(int x,int y,int w,string query,string placeholder)
        {
            Tile(x,y,w,36,Well,Rim);
            Glyph(x+10,y+10,16,8,Muted);
            query = Field(x+32,y+1,w-67,34,query,"query"+_tab);
            if (query.Length==0 && !Focused("query"+_tab)) Txt(x+36,y,w-46,36,placeholder,13,Muted);
            if (query.Length>0 && Btn(x+w-32,y+3,29,30,"",Quiet,true,9,"清空搜索")) query="";
            return query;
        }

        private static string Number(int x,int y,int w,string value,string id)
        {
            Tile(x,y,w,34,Well,Focused(id) ? Sea : Rim);
            return Field(x+3,y+1,w-6,32,value,id);
        }

        private static void Pager(int x,int y,int w,int count,int size,ref int page, bool jump=false)
        {
            int pages = Math.Max(1,(count+size-1)/size);
            page = Math.Max(0,Math.Min(page,pages-1));
            Txt(x,y,w-184,28,"共 "+count+" 项",13,Muted);
            int right=x+w;
            if(jump)
            {
                if(Btn(right-266,y,45,28,"-10",Quiet,page>0)) page=Math.Max(0,page-10);
                if(Btn(right-45,y,45,28,"+10",Quiet,page<pages-1)) page=Math.Min(pages-1,page+10);
                right-=51;
            }
            if(Btn(right-164,y,34,28,"",Plain,page>0,10,"上一页")) page--;
            Txt(right-128,y,92,28,(page+1)+" / "+pages,13,Text,1);
            if(Btn(right-34,y,34,28,"",Plain,page<pages-1,11,"下一页")) page++;
        }

        private static void Heading(int y,string title,string note="")
        {
            Tile(22,y+6,3,16,Gold);
            Txt(35,y,196,28,title,16,Text,0,true);
            Txt(230,y,492,28,note,13,Muted,2);
        }

        private static void DrawWindow(int id)
        {
            _hint="";
            if(_shownKeys==null || _keyGuide) _shownKeys=KeyNames();
            List<object> party=Game.GetParty();
            SyncSelection(party);
            _targets=_selected.FindAll(delegate(bool b){ return b; }).Count;
            Tile(0,0,W,H,Ink,0x625641);
            Tile(22,1,700,2,0xAF8A51);
            Glyph(23,14,35,6,Gold);
            Txt(70,10,200,39,"吾王 2  ·  小汐修改器",20,Text,0,true);
            Txt(272,11,85,39,"v0.10.0",13,Gold);
            Txt(350,11,218,39,party.Count==0 ? "等待进入冒险" : Game.Summary(),13,Muted,2);
            if(Btn(584,14,95,33,"快捷键",_keyGuide ? Marked : Plain,true,13)) _keyGuide=!_keyGuide;
            if(Btn(688,14,34,33,"",Quiet,true,9,"隐藏面板，再按 "+_shownKeys[0]+" 显示")) _showPanel=false;
            Tile(22,61,700,44,Surface);
            for(int i=0;i<TabNames.Length;i++)
            {
                if(Btn(23+i*117,62,113,42,TabNames[i],!_keyGuide && i==_tab ? SelectedTab : Tab,true,i))
                {
                    _keyGuide=false;
                    if (_tab!=i) { _tab=i; _pendingRestore=""; _pendingDelete=""; }
                }
            }
            Txt(22,119,87,36,"目标  "+_targets+"/"+party.Count,14,Text);
            if (party.Count==0) Txt(113,119,500,36,"进入冒险或准备界面后，可在这里选择角色。",14,Muted);
            else
            {
                int pages=(party.Count+3)/4;
                if(_partyPage>=pages) _partyPage=0;
                int step=pages>1 ? 110 : 121;
                for(int j=0;j<4 && _partyPage*4+j<party.Count;j++)
                {
                    int i=_partyPage*4+j;
                    string name = Role(party[i]);
                    if(Btn(107+j*step,120,step-6,34,(i+1)+"  "+name,_selected[i] ? Pick : Plain,true,
                        _selected[i] ? 7 : -1,Game.CharacterName(party[i]))) _selected[i]=!_selected[i];
                }
                if(pages>1 && Btn(548,120,34,34,"",Plain,true,11,"下一组角色")) _partyPage=(_partyPage+1)%pages;
                if(Btn(596,120,60,34,"全选",Quiet)) for(int i=0;i<_selected.Count;i++) _selected[i]=true;
                if(Btn(662,120,60,34,"清空",Quiet)) for(int i=0;i<_selected.Count;i++) _selected[i]=false;
            }
            _targets=_selected.FindAll(delegate(bool b){ return b; }).Count;
            Tile(22,169,700,1,Rim);
            if(_keyGuide) DrawKeys();
            else switch(_tab)
            {
                case 0: DrawCharacterTab(party); break;
                case 1: DrawItemTab(party); break;
                case 2: DrawAbilities(party); break;
                case 3: DrawStatTab(); break;
                case 4: DrawSaveTab(); break;
                default: DrawProfileTab(); break;
            }
            Tile(2,681,740,53,0x13232B);
            Tile(22,681,700,1,Rim);
            bool error=_status.Contains("失败") || _status.Contains("超支") || _status.Contains("缺 ");
            Glyph(22,699,18,12,error ? Rose : Sea);
            string message=_hint.Length==0 ? _status : _hint;
            if(!_patched && Game.AddHealthCoreMethod!=null && _tab==0) message="伤害补丁尚未挂上："+Game.LastError;
            Txt(50,684,553,46,message,13,error && _hint.Length==0 ? Rose : Text,0,false,true);
            Txt(612,691,110,34,_shownKeys[0]+"   显示 / 隐藏",13,Muted,2);
            DragTitle();
        }

        private static void DrawKeys()
        {
            Heading(185,"快捷键","再点一次“快捷键”返回原页面");
            string[] names={"面板显示 / 隐藏","增加金币","回满 / 复活","全属性提升","升 1 级","发放当前物品","常用道具包","无敌开关","秒杀开关"};
            string[] keys=KeyNames();
            for(int i=0;i<keys.Length;i++)
            {
                int x=22+i%3*236, y=230+i/3*91;
                Tile(x,y,228,80,Surface,Rim);
                Tile(x+12,y+22,66,36,Well,Rim);
                Txt(x+13,y+22,64,36,keys[i],15,Gold,1,true);
                Txt(x+90,y+10,130,60,names[i],14,Text);
            }
            Txt(22,524,700,34,"按住标题栏拖动面板。窗口缩小时，面板会自动缩放。",14,Muted);
            Txt(22,563,700,34,"热键跟随插件配置。物品、属性及能力操作前，请核对上方的目标角色。",14,Muted);
        }

        private static void Meter(int x,int y,int width,int current,int max,int col)
        {
            Tile(x,y,width,5,Well);
            if(max>0) Tile(x,y,Math.Max(0,Math.Min(width,(int)(width*(double)current/max))),5,col);
        }
        private static void DrawCharacterTab(List<object> party)
        {
            Heading(184,"队伍状态","角色数值实时更新");
            bool prep=Game.IsPartyManagementActive();
            if(party.Count==0)
            {
                Tile(22,220,700,180,Surface,Rim);
                Glyph(354,251,36,0,Gold);
                Txt(40,302,664,36,"进入冒险或组建队伍后，角色信息会显示在这里。",15,Muted,1);
            }
            for(int j=0;j<4 && j+4*_partyPage<party.Count;j++)
            {
                int i=j+4*_partyPage,x=22+(j%2)*355,y=219+(j/2)*97;
                object e=party[i];
                Tile(x,y,345,88,Surface,_selected[i]?0x35605F:Rim);
                Txt(x+14,y+6,143,28,(i+1)+"   "+Role(e),16,Text,0,true);
                if(Hover(x,y,345,88)) Tip(Game.CharacterName(e));
                Txt(x+146,y+6,82,28,"Lv. "+Game.GetLevel(e)+" / "+Game.GetLevelCap(e),13,Gold,2);
                int lp=prep ? Game.GetLoadoutPoints(e) : -99999;
                Txt(x+230,y+6,100,28,lp==-99999 ? "行动力  "+Game.GetActionPoints(e) : "装备点  "+lp,13,lp<0 && lp!=-99999 ? Rose : Muted,2);
                int hp=Game.GetHealth(e), max=Game.GetMaxHealth(e), f=Game.GetFocus(e), mf=Game.GetMaxFocus(e);
                Txt(x+14,y+37,154,24,"生命    "+hp+" / "+max,13,Sea);
                Txt(x+181,y+37,150,24,"专注    "+f+" / "+mf,13,0xA7C6FF);
                Meter(x+14,y+66,150,hp,max,Sea); Meter(x+181,y+66,150,f,mf,0x90B6FF);
            }
            bool ok=_targets>0;
            Heading(416,"角色操作","升级会回满生命与专注，并清除属性撤销记录");
            if(Btn(22,455,226,37,"金币 +"+_cfgGold.Value+"   "+_shownKeys[1],Go,ok)) AddGold();
            if(Btn(259,455,225,37,"回满 / 复活   "+_shownKeys[2],Plain,ok)) HealParty();
            if(Btn(495,455,227,37,"行动力 +"+_cfgMove.Value,Plain,ok)) AddMovement();
            Txt(22,505,74,34,"目标等级",14,Muted);
            _levelTarget=Number(102,505,78,_levelTarget,"level");
            if(Btn(190,505,167,34,"升到目标等级",Plain,ok)) LevelUpToTarget();
            if(Btn(367,505,167,34,"升 1 级   "+_shownKeys[4],Plain,ok)) LevelUpParty(false);
            if(Btn(544,505,178,34,"升到等级上限",Plain,ok)) LevelUpParty(true);
            Txt(22,551,80,34,"装备点",14,Muted);
            _loadoutDeltaText=Number(102,551,78,_loadoutDeltaText,"loadout");
            if(Btn(190,551,167,34,"增加装备点",Plain,ok)) AddLoadoutPoints(1);
            if(Btn(367,551,167,34,"减少装备点",Plain,ok)) AddLoadoutPoints(-1);
            if(Btn(544,551,178,34,"无限装备点   "+(_unlimitedLoadout?"开":"关"),_unlimitedLoadout?Pick:Plain,true,-1,
                "仅准备界面生效。关闭后如有超支，请退回物品或补足装备点。")) ToggleUnlimitedLoadout();
            Tile(22,603,700,1,Rim);
            if(Btn(22,620,226,39,"无敌   "+_shownKeys[7]+"    "+(_godMode?"开":"关"),_godMode?Pick:Plain,true,-1,"保护游戏判定为友方的角色。")) ToggleGod();
            if(Btn(259,620,225,39,"秒杀   "+_shownKeys[8]+"    "+(_oneHit?"开":"关"),_oneHit?Pick:Plain,true,-1,"敌方受到伤害时生效。")) ToggleOneHit();
            if(Btn(495,620,227,39,"刷新游戏界面")) { Game.RefreshUI(); Notify("已请求刷新游戏界面。"); }
        }

        private static void DrawAbilities(List<object> party)
        {
            Game.AbilityBook book;
            try { book=Game.Abilities(); }
            catch(Exception ex) { Txt(22,203,700,70,"无法读取能力目录："+Unwrap(ex).Message,14,Rose,0,false,true); return; }
            if(book==null) { Txt(22,230,700,60,"等待载入职业、技能与特质。",15,Muted,1); return; }
            for(int i=0;i<3;i++)
            {
                int count=i==0 ? book.Skills.Count : i==1 ? book.Traits.Count : book.Classes.Count;
                if(Btn(22+i*140,186,134,36,AbilityTabs[i]+"   "+count,_abilityTab==i?Marked:Plain))
                {
                    _abilityTab=i; _abilityQuery=_abilityClass=_abilityKey=""; _abilityPage=0;
                }
            }
            bool roles=_abilityTab==2, trait=_abilityTab==1;
            if(roles && !book.Talents.ContainsKey(_abilityClass)) _abilityClass="";
            bool browsing=roles && _abilityClass=="";
            if(roles && !browsing)
            {
                if(Btn(454,186,268,36,"返回职业列表",Plain,true,10)) { _abilityClass=_abilityKey=""; return; }
            }
            else
            {
                string q=Search(454,186,268,_abilityQuery,browsing?"搜索职业或天赋":"搜索名称或英文代码");
                if(q!=_abilityQuery) { _abilityQuery=q; _abilityKey=""; _abilityPage=0; }
            }
            List<string> pool=roles ? (browsing?book.Classes:book.Talents[_abilityClass]) : (trait?book.Traits:book.Skills);
            string term=roles && !browsing ? "" : _abilityQuery.Trim();
            List<string> matches=pool.FindAll(delegate(string key){return book.Matches(key,term);});
            bool talentCards=roles && !browsing && matches.Count<=4;
            int cols=browsing?5:3, size=browsing?25:24;
            int page=roles && !browsing ? 0 : Math.Min(_abilityPage,Math.Max(0,(matches.Count-1)/size));
            int start=page*size, end=Math.Min(start+size,matches.Count);
            string section=roles ? (browsing?"选择职业":book.Title(_abilityClass)+"  /  职业天赋") : (trait?"特质列表":"技能列表");
            Txt(22,237,414,28,section,15,Text,0,true);
            if(matches.Count==0) { Txt(22,300,700,60,"没有匹配的条目，试试其他关键词。",15,Muted,1); return; }
            int index=matches.IndexOf(_abilityKey);
            if(!browsing && (index<start || index>=end)) _abilityKey=matches[start];
            for(int i=start;i<end;i++)
            {
                string key=matches[i];
                if(talentCards)
                {
                    int top=277+i*86;
                    bool current=key==_abilityKey;
                    if(Btn(22,top,414,78,"",current?Pick:Plain,true,-1,key)) _abilityKey=key;
                    Glyph(36,top+13,17,2,current?Sea:Gold);
                    Txt(62,top+6,330,30,book.Title(key),15,current?Sea:Text,0,true);
                    Txt(39,top+34,377,39,book.Effects[key],13,Muted,0,false,true);
                    continue;
                }
                int x=22+(i-start)%cols*(browsing?142:140), y=277+(i-start)/cols*(browsing?61:43);
                if(Btn(x,y,browsing?132:134,browsing?51:36,book.Title(key),key==_abilityKey?Pick:Plain,true,-1,key))
                {
                    if(browsing) { _abilityClass=key; _abilityKey=""; }
                    else _abilityKey=key;
                }
            }
            if(browsing)
            {
                Txt(22,584,700,33,"选择职业查看自带技能。此操作不会改变角色职业。",14,Muted);
                Pager(22,633,700,matches.Count,size,ref _abilityPage);
                return;
            }
            if(!roles) Pager(22,633,414,matches.Count,size,ref _abilityPage);
            else Txt(22,631,414,34,"选中的技能可以添加给其他职业。",13,Muted);
            string k=_abilityKey;
            Tile(454,240,268,423,Surface,Rim);
            Glyph(470,258,28,trait?0:2,Gold);
            Txt(508,250,201,40,book.Title(k),19,Gold,0,true);
            Txt(471,292,234,22,k,12,Muted);
            Tile(471,326,234,1,Rim);
            Txt(471,334,234,83,book.Effects[k],14,Text,0,false,true);
            Tile(471,425,234,1,Rim);
            int row=0;
            for(int j=0;j<4 && 4*_partyPage+j<party.Count;j++)
            {
                int i=4*_partyPage+j;
                if(!_selected[i]) continue;
                string status=Game.AbilityStatus(party[i],k,trait);
                Txt(471,433+row*23,144,23,(i+1)+"  "+Role(party[i]),13,Text);
                Txt(614,433+row*23,90,23,status,13,status=="未拥有"||status=="未知" ? Muted : status=="已停用"?Rose:Sea,2);
                row++;
            }
            if(row==0) Txt(471,433,234,65,_targets==0?"请先选择操作目标。":"目标位于另一组角色中。",14,Muted,0,false,true);
            bool ready=trait||Game.SkillHooksReady, can=ready&&_targets>0, grant=Game.CanGrant(book,k);
            string note=!ready?"技能接口未就绪，仅可浏览。":!grant?"未启用扩展或开发条目，不能添加。":
                trait?"已有特质不会重复添加。移除只影响同名配置的一份特质。":"移除会停用同名技能，包括职业与装备提供的效果。";
            Txt(471,528,234,45,note,12,!ready || !grant ? Rose:Muted,0,false,true);
            int by=trait?607:576;
            if(Btn(470,by,114,37,trait?"添加特质":"添加技能",Go,can&&grant)) ApplyAbility(k,1);
            if(Btn(594,by,112,37,trait?"移除特质":"移除技能",Risk,can)) ApplyAbility(k,-1);
            if(!trait && Btn(470,620,236,31,"恢复原状",Plain,can,-1,"撤销本技能的修改，让游戏重新判断是否拥有。")) ApplyAbility(k,0);
        }

        private static void DrawItemTab(List<object> party)
        {
            string[] catalog=Game.AllItemNames(), common=Game.ItemNames();
            Game.PrepareItemLabels(catalog);
            if(Btn(22,186,148,36,"常用表   "+common.Length,_itemAllScope?Plain:Marked)) _itemAllScope=false;
            if(Btn(178,186,168,36,"全部物品   "+catalog.Length,_itemAllScope?Marked:Plain)) _itemAllScope=true;
            _itemSearch=Search(360,186,362,_itemSearch,"搜索中文名或配置代码");
            for(int i=0;i<ItemCategoryNames.Length;i++)
                if(Btn(22+i*78,234,75,30,ItemCategoryNames[i],i==_itemCategory?Pick:Quiet) && _itemCategory!=i)
                { _itemCategory=i; _itemSub=0; }
            ItemSubGroup[] subs=GetSubGroups(_itemCategory);
            if(!Game.HasItemTypeLookup) subs=null;
            if(subs==null || _itemSub>=subs.Length) _itemSub=0;
            int y0=278;
            if(subs!=null)
            {
                int per=subs.Length>7?(subs.Length+1)/2:subs.Length;
                int step=706/per;
                for(int i=0;i<subs.Length;i++)
                {
                    int x=22+i%per*step, y=274+i/per*34;
                    int index=i;
                    if(SubButton(x,y,step-6,28,subs[i].Label,_itemSub==index,index)) _itemSub=index;
                }
                y0=274+((subs.Length+per-1)/per)*34+4;
            }
            string search=(_itemSearch??"").Trim();
            if(search!=_itemSearchLast || _itemAllScope!=_itemScopeLast || _itemCategory!=_itemCategoryLast || _itemSub!=_itemSubLast)
            {
                _itemSearchLast=search; _itemScopeLast=_itemAllScope; _itemCategoryLast=_itemCategory; _itemSubLast=_itemSub; _itemPage=0;
            }
            List<string> filtered=new List<string>();
            foreach(string key in _itemAllScope?catalog:common)
            {
                if(_itemCategory>0 && Game.ItemCategory(key)!=_itemCategory) continue;
                if(_itemSub>0 && !SubGroupMatches(subs,_itemSub,Game.GetItemType(key))) continue;
                if(search.Length>0 && key.IndexOf(search,StringComparison.OrdinalIgnoreCase)<0 &&
                    Game.ItemDisplayName(key).IndexOf(search,StringComparison.OrdinalIgnoreCase)<0) continue;
                filtered.Add(key);
            }
            int size=3*((520-y0)/34);
            _itemPage=Math.Min(_itemPage,Math.Max(0,(filtered.Count-1)/size));
            if(filtered.Count==0) Txt(22,y0+20,700,60,"没有匹配的物品，请清空搜索或切换分类。",14,Muted,1);
            for(int i=0;i<size && i+_itemPage*size<filtered.Count;i++)
            {
                string key=filtered[i+_itemPage*size];
                if(Btn(22+i%3*236,y0+i/3*34,228,29,Game.ItemButtonName(key),key==_itemName?Pick:Plain,true,
                    key==_itemName?7:-1,Game.ItemLabel(key))) _itemName=key;
            }
            Pager(22,521,700,filtered.Count,size,ref _itemPage,true);
            Tile(22,558,700,61,Surface,Rim);
            Txt(34,560,286,28,Game.ItemButtonName(_itemName),15,Gold,0,true);
            Txt(34,587,293,24,_itemName,12,Muted);
            if(Hover(22,558,305,61))
            {
                List<string> amounts=new List<string>();
                for(int i=0;i<party.Count;i++) if(_selected[i]) amounts.Add((i+1)+" "+Role(party[i])+" × "+Game.CountItem(party[i],_itemName));
                Tip(amounts.Count>0?"背包数量    "+string.Join("     ",amounts.ToArray()):"选择角色查看背包数量。");
            }
            Txt(329,572,40,34,"数量",13,Muted);
            _itemQty=Number(369,572,60,_itemQty,"qty");
            bool can=_targets>0;
            if(Btn(440,572,145,34,"发放物品   "+_shownKeys[5],Go,can)) GiveItem();
            if(Btn(595,572,115,34,"移除物品",Risk,can)) RemoveItem();
            Txt(22,629,106,34,"套组  × 3",14,Muted);
            if(Btn(128,629,171,34,"常用道具包   "+_shownKeys[6],Plain,can)) GivePack(Game.PackItems,"常用道具包");
            if(Btn(307,629,133,34,"全部草药",Plain,can)) GivePack(Game.HerbPack,"草药包");
            if(Btn(448,629,133,34,"卷轴",Plain,can)) GivePack(Game.ScrollPack,"卷轴包");
            if(Btn(589,629,133,34,"工具",Plain,can)) GivePack(Game.ToolPack,"工具包");
        }

        private static void DrawStatTab()
        {
            bool can=_targets>0;
            Heading(183,"属性选择","金色按钮会操作全部属性，其他增减仅作用于勾选项");
            for(int i=0;i<StatKeyArr.Length;i++)
            {
                string k=StatKeyArr[i];
                bool on=!_statPick.ContainsKey(k) || _statPick[k];
                if(Btn(22+i%4*177,226+i/4*46,169,38,StatLabelArr[i],on?Pick:Plain,true,on?7:-1)) _statPick[k]=!on;
            }
            if(Btn(553,410,169,38,"全选 / 取消全选",Quiet))
            {
                bool all=Array.TrueForAll(StatKeyArr,delegate(string k){return _statPick[k];});
                foreach(string k in StatKeyArr) _statPick[k]=!all;
            }
            Tile(22,466,700,1,Rim);
            Txt(22,483,64,34,"增量",14,Muted);
            _statDeltaText=Number(78,483,85,_statDeltaText,"delta");
            if(Btn(178,483,163,34,"增加所选",Plain,can)) BuffPicked(false);
            if(Btn(350,483,163,34,"减少所选",Risk,can)) BuffPicked(true);
            if(Btn(522,483,200,34,"全属性 +"+_cfgStat.Value+"   "+_shownKeys[3],Go,can)) BuffStats();
            if(Btn(22,530,282,36,"提高生命与专注上限并回满",Plain,can)) GrowMaxVitals();
            if(Btn(314,530,214,36,"撤销上次属性加成")) UndoStats();
            if(Btn(538,530,184,36,"刷新游戏界面")) {Game.RefreshUI(); Notify("已请求刷新游戏界面。");}
            Tile(22,587,700,76,Surface,Rim);
            Txt(37,595,666,59,"只记录最近一次正向加成。扣减没有撤销记录，升级会清除旧记录。\n撤销只恢复基础属性修正，当前生命和专注会限制在上限内。专注上限为 9。",13,Muted,0,false,true);
        }
        private static void DrawSaveTab()
        {
            Heading(183,"存档备份","恢复前将自动保留一份当前存档");
            Tile(22,224,700,76,Surface,Rim);
            Txt(36,231,503,30,_autoBackupDone?"本次会话已完成备份检查":"首次修改前将自动备份",15,Text,0,true);
            Txt(36,263,505,25,_lastBackup.Length>0?"最近备份  "+_lastBackup:"备份包含 User.ftk2 和 GameRuns",13,Muted);
            if(Btn(554,242,152,39,"立即备份",Go)) ManualBackup();
            string[] backups=GetBackups();
            int old=_backupPage;
            Pager(22,315,700,backups.Length,5,ref _backupPage);
            if(_backupPage!=old) _pendingRestore=_pendingDelete="";
            for(int i=0;i<5 && i+5*_backupPage<backups.Length;i++)
            {
                string dir=backups[i+5*_backupPage];
                int y=357+i*44;
                bool restore=_pendingRestore==dir, del=_pendingDelete==dir;
                Txt(22,y,379,34,Path.GetFileName(dir),14,Text);
                if(restore || del)
                {
                    if(Btn(410,y,191,34,restore?"确认覆盖当前存档":"确认永久删除",Risk))
                    { if(restore) StageOrConfirmRestore(dir); else StageOrConfirmDelete(dir); }
                    if(Btn(612,y,110,34,"取消")) { _pendingRestore=_pendingDelete=""; Notify("已取消操作。"); }
                }
                else
                {
                    if(Btn(410,y,191,34,"恢复此备份")) StageOrConfirmRestore(dir);
                    if(Btn(612,y,110,34,"删除",Risk)) StageOrConfirmDelete(dir);
                }
            }
            if(backups.Length==0) Txt(22,370,700,65,"还没有备份。",14,Muted,1);
            Txt(22,578,700,28,"恢复会覆盖本地存档，完成后需重新读档。删除备份不可撤销。",13,Gold);
            Txt(22,609,700,25,"存档  "+SaveDir,12,Muted);
            Txt(22,636,700,25,"备份  "+BackupRootDir,12,Muted);
        }
        private static void DrawProfileTab()
        {
            Heading(183,"档案与收集","修改当前玩家档案，影响所有冒险");
            if(Time.realtimeSinceStartup>=_profileNextAt)
            {
                _profileText=Game.ProfileSummary();
                _profileNextAt=Time.realtimeSinceStartup+1.5f;
            }
            Tile(22,226,700,165,Surface,Rim);
            Glyph(60,269,74,5,Gold);
            Tile(168,247,1,122,Rim);
            Txt(194,239,503,136,_profileText,16,Text,0,false,true);
            Txt(22,415,96,36,"学识增量",14,Muted);
            _loreAmountText=Number(116,416,166,_loreAmountText,"lore");
            if(Btn(296,415,213,36,"增加总学识",Go)) AddLore();
            if(Btn(520,415,202,36,"刷新档案")) { _profileNextAt=0; Notify("已刷新档案显示。"); }
            Tile(22,477,700,1,Rim);
            Heading(492,"解锁收集","仅处理当前档案已启用的扩展");
            if(Btn(22,533,345,40,"解锁全部皮肤")) UnlockAllSkins();
            if(Btn(377,533,345,40,"解锁全部学识商店")) UnlockAllLore();
            Txt(22,592,700,66,"解锁会写入 User.ftk2，可能影响成就与收集进度。建议先在存档页手动备份。\n返回主菜单或重进学识商店查看结果；若未刷新，请重新读档。",14,Muted,0,false,true);
        }

    }

    public static class Game
    {
        public static bool Ready;
        public static string LastError = "";
        public static MethodInfo AddHealthCoreMethod;

        public static readonly string[] PackItems = new string[]
        {
            "HERB_GODSBEARD_01", "HERB_FIRESILK_01", "HERB_PANAX_01", "HERB_GOLDENROOT_01", "HERB_DEADLOTUS_01",
            "TOOL_LOCKPICKS_01", "TOOL_TINDER_01", "MISC_TREASUREMAP_01", "SCROLL_TELEPORT_01", "SCROLL_VISION_01",
            "SCROLL_IDENTIFY_01", "TOOL_VEHICLE_REPAIR_01", "MISC_SAFETYSTONE_01", "TOOL_POWDERKEG_01"
        };
        public static readonly string[] HerbPack = new string[]
        {
            "HERB_GODSBEARD_01", "HERB_FIRESILK_01", "HERB_PANAX_01", "HERB_GOLDENROOT_01", "HERB_DEADLOTUS_01",
            "HERB_ARALIA_01", "HERB_HAG_BANE_01", "HERB_HERMIT_01", "HERB_MIDNIGHTNETTLE_01", "HERB_NETTLE_01",
            "HERB_SCHOLARWORT_01"
        };
        public static readonly string[] ScrollPack = new string[]
        {
            "SCROLL_TELEPORT_01", "SCROLL_VISION_01", "SCROLL_IDENTIFY_01", "SCROLL_PORTAL_01"
        };
        public static readonly string[] ToolPack = new string[]
        {
            "TOOL_LOCKPICKS_01", "TOOL_TINDER_01", "TOOL_VEHICLE_REPAIR_01", "TOOL_POWDERKEG_01", "TOOL_ACORN_01",
            "TOOL_KIBBLE_01", "TOOL_FORTUNETELLER_DECK_01", "TOOL_FISHINGROD_01", "TOOL_HONEYBEE_01", "TOOL_RALLYBANNER_01"
        };

        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static Type _entityType, _charCompType, _playerCompType, _charHelperType, _invHelperType, _gdType, _routerType, _envType, _gameRunType, _progHelperType, _thingType, _itemEnumType;
        private static MethodInfo _getEnv, _setStat, _appendStat, _setToMaxHealth, _setToMaxFocus, _isDead, _revive, _giveByName, _getGold, _increaseCurrency, _getLevel, _getLevelCap, _refreshUI, _getXpToNext, _entityGainXP, _addMovement, _takeByName;
        private static MethodInfo _getHealth, _getMaxHealth, _getFocus, _getMaxFocus;
        private static Type _xpResultListType;
        private static FieldInfo _componentsField, _thingsField, _groupIndexField, _gameRunField, _currentDirectorField;
        private static FieldInfo _displayNameField, _charConfigNameField, _currentHealthField, _currentFocusField, _baseModsField, _playerApField, _thingConfigField;
        private static PropertyInfo _entitiesProp, _thingStackProp;
        private static string[] _itemNamesCache;
        private static string[] _allItemNamesCache;
        private static object _snapRun;
        private static List<object> _snapEntities = new List<object>();
        private static List<Dictionary<string, int>> _snapStats = new List<Dictionary<string, int>>();
        private static List<int> _snapLevels = new List<int>();

        private static Type _partyMgmtType;
        private static MethodInfo _getLoadoutPoints, _getCharStat, _pmRefreshAll;
        private static MethodInfo _pmShowLoadOutParty;
        private static FieldInfo _pmSelectedPartyIndexField, _pmUserDataField, _pmInLoadoutField, _uiLoadoutContainerField;
        private static MethodInfo _uiLoadoutRemainingQ;
        private static PropertyInfo _uiLabelTextProp;
        private static PropertyInfo _userPartyProp;
        private static FieldInfo _thingEquipField, _thingConsumableField, _thingHiddenField, _equipSlotsField;
        private static bool _itemMetaBound;
        private static HashSet<string> _statPseudoNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static Dictionary<string, int> _itemCategoryCache = new Dictionary<string, int>(StringComparer.Ordinal);
        private static MethodInfo _getItemType, _getThingIconTexture, _langTranslate;
        private static Dictionary<string, int> _itemTypeCache = new Dictionary<string, int>(StringComparer.Ordinal);
        private static Dictionary<string, string> _displayNameCache = new Dictionary<string, string>(StringComparer.Ordinal);

        public static string ProfileError = "";
        private static bool _profileBound;
        private static Type _configsType, _loreCfgType, _thingCfgType, _statsHelperType, _statTypeEnum;
        private static FieldInfo _envConfigsField, _envUserField, _loreStoreField, _cfgThingsField, _loreMaxStateField, _loreExpansionField, _loreUnlockStatIdField, _loreUnlockStatValField, _thingMinTierField, _thingMaxTierField, _thingTagsField;
        private static MethodInfo _statsGet, _statsSet, _statsAdd, _loreGetCost, _loreUnlockAll, _getEnabledExpansions, _saveUserAsync;
        private static FieldInfo _saveUserInFlightField;
        private static object _statLocal, _statGlobal;
        private static List<string> _loreEntriesCache;
        private static Dictionary<string, object> _thingConfigsCache = new Dictionary<string, object>(StringComparer.Ordinal);

        public static Type FindGameType(string name)
        {
            return FindType(name);
        }

        private static Type FindType(string name)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    Type t = a.GetType(name, false);
                    if (t != null) return t;
                }
                catch (Exception)
                {
                }
            }
            try { return Type.GetType(name + ", FTK2", false); }
            catch (Exception) { return null; }
        }

        private static MethodInfo FindMethod(Type t, string name, Type[] firstParamTypes)
        {
            if (t == null) return null;
            MethodInfo[] methods = t.GetMethods(AllFlags);
            foreach (MethodInfo m in methods)
            {
                if (m.Name != name) continue;
                ParameterInfo[] ps = m.GetParameters();
                if (ps.Length < firstParamTypes.Length) continue;
                bool ok = true;
                for (int i = 0; i < firstParamTypes.Length; i++)
                {
                    if (ps[i].ParameterType != firstParamTypes[i]) { ok = false; break; }
                }
                if (ok) return m;
            }
            return null;
        }

        private static MethodInfo FindExactMethod(Type t, string name, Type[] types)
        {
            if (t == null) return null;
            try { return t.GetMethod(name, AllFlags, null, types, null); }
            catch (Exception) { return null; }
        }

        private static FieldInfo FindField(Type t, string name)
        {
            while (t != null)
            {
                FieldInfo f = t.GetField(name, AllFlags);
                if (f != null) return f;
                t = t.BaseType;
            }
            return null;
        }

        private static Type Need(Type t, string name)
        {
            if (t == null) throw new Exception("未找到类型 " + name);
            return t;
        }

        private static MethodInfo NeedMethod(MethodInfo m, string name)
        {
            if (m == null) throw new Exception("未找到方法 " + name);
            return m;
        }

        private static void BindProfile()
        {
            if (_profileBound) return;
            try
            {
                _configsType = Need(FindType("Configs"), "Configs");
                _envConfigsField = FindField(_envType, "Configs");
                _envUserField = FindField(_envType, "User");
                _loreStoreField = FindField(_configsType, "LoreStore");
                _cfgThingsField = FindField(_configsType, "Things");
                if (_envConfigsField == null) throw new Exception("Env.Configs 未找到");
                if (_envUserField == null) throw new Exception("Env.User 未找到");
                if (_loreStoreField == null) throw new Exception("Configs.LoreStore 未找到");
                if (_cfgThingsField == null) throw new Exception("Configs.Things 未找到");
                _loreCfgType = Need(FindType("LoreStoreConfig"), "LoreStoreConfig");
                _thingCfgType = Need(FindType("ThingConfig"), "ThingConfig");
                _loreMaxStateField = FindField(_loreCfgType, "MaxState");
                _loreExpansionField = FindField(_loreCfgType, "Expansion");
                _loreUnlockStatIdField = FindField(_loreCfgType, "UnlockStatID");
                _loreUnlockStatValField = FindField(_loreCfgType, "UnlockStatValue");
                _thingMinTierField = FindField(_thingCfgType, "MinTier");
                _thingMaxTierField = FindField(_thingCfgType, "MaxTier");
                _thingTagsField = FindField(_thingCfgType, "Tags");
                _statsHelperType = Need(FindType("StatsHelper"), "StatsHelper");
                _statTypeEnum = _statsHelperType.GetNestedType("eStatType", BindingFlags.Public | BindingFlags.NonPublic);
                if (_statTypeEnum == null) throw new Exception("StatsHelper.eStatType 未找到");
                _statsGet = FindMethod(_statsHelperType, "GetStat", new Type[] { typeof(string), _statTypeEnum });
                _statsSet = FindMethod(_statsHelperType, "SetStat", new Type[] { typeof(string), typeof(int), _statTypeEnum });
                _statsAdd = FindMethod(_statsHelperType, "AddStat", new Type[] { typeof(string), typeof(int), _statTypeEnum });
                if (_statsGet == null) throw new Exception("StatsHelper.GetStat(string,eStatType) 未找到");
                if (_statsSet == null) throw new Exception("StatsHelper.SetStat(string,int,eStatType) 未找到");
                if (_statsAdd == null) throw new Exception("StatsHelper.AddStat(string,int,eStatType) 未找到");
                _getEnabledExpansions = FindMethod(_statsHelperType, "GetEnabledExpansions", new Type[] { typeof(bool), typeof(bool) });
                Type loreHelper = FindType("LoreStoreHelper");
                if (loreHelper != null)
                {
                    _loreGetCost = FindMethod(loreHelper, "GetItemCost", new Type[] { typeof(string) });
                    _loreUnlockAll = FindMethod(loreHelper, "UnlockAllLoreStore", new Type[] { typeof(int) });
                }
                Type saveHelper = FindType("SaveGameHelper");
                Type userType = FindType("UserData");
                if (saveHelper != null && userType != null) _saveUserAsync = FindMethod(saveHelper, "SaveUserAsync", new Type[] { userType });
                if (saveHelper != null) _saveUserInFlightField = FindField(saveHelper, "_isSavingUser");
                _statLocal = Enum.Parse(_statTypeEnum, "LOCAL");
                _statGlobal = Enum.Parse(_statTypeEnum, "GLOBAL");
                _profileBound = true;
                ProfileError = "";
            }
            catch (Exception e)
            {
                _profileBound = false;
                ProfileError = Msg(e);
            }
        }

        public static bool Init()
        {
            if (Ready) return true;
            try
            {
                _routerType = Need(FindType("RouterMono"), "RouterMono");
                _envType = Need(FindType("Env"), "Env");
                _gameRunType = Need(FindType("GameRunData"), "GameRunData");
                _entityType = Need(FindType("Entity"), "Entity");
                _charCompType = Need(FindType("CharacterComponent"), "CharacterComponent");
                _playerCompType = Need(FindType("PlayerComponent"), "PlayerComponent");
                _charHelperType = Need(FindType("CharacterHelper"), "CharacterHelper");
                _invHelperType = Need(FindType("InventoryHelper"), "InventoryHelper");
                _gdType = Need(FindType("GameplayDirectorBase"), "GameplayDirectorBase");
                _progHelperType = Need(FindType("ProgressionHelper"), "ProgressionHelper");
                _thingType = FindType("Thing");
                _itemEnumType = FindType("eItemNames");
                _partyMgmtType = FindType("PartyManagementDirector");
                _getLoadoutPoints = FindExactMethod(_partyMgmtType, "_getLoadoutPoints", new Type[] { _entityType });
                _pmRefreshAll = FindExactMethod(_partyMgmtType, "_doRefreshUIAll", Type.EmptyTypes);
                _pmShowLoadOutParty = FindExactMethod(_partyMgmtType, "_showLoadOutParty", new Type[] { _entityType, typeof(int), typeof(bool) });
                _pmSelectedPartyIndexField = _partyMgmtType == null ? null : _partyMgmtType.GetField("_selectedPartyIndex", AllFlags);
                _pmUserDataField = _partyMgmtType == null ? null : _partyMgmtType.GetField("_userData", AllFlags);
                _pmInLoadoutField = _partyMgmtType == null ? null : _partyMgmtType.GetField("_inLoadout", AllFlags);
                BindLoadoutLabelUi();
                Type userDataType = FindType("UserData");
                _userPartyProp = userDataType == null ? null : userDataType.GetProperty("PartyCharacters", AllFlags);

                _getEnv = NeedMethod(FindMethod(_routerType, "GetEnv", Type.EmptyTypes), "RouterMono.GetEnv");
                _currentDirectorField = FindField(_routerType, "_currentDirector");
                if (_currentDirectorField == null) throw new Exception("RouterMono._currentDirector 未找到");

                _componentsField = FindField(_entityType, "Components");
                _thingsField = FindField(_charCompType, "Things");
                _groupIndexField = FindField(_charCompType, "GroupIndex");
                _displayNameField = FindField(_charCompType, "DisplayName");
                _charConfigNameField = FindField(_charCompType, "ConfigName");
                _currentHealthField = FindField(_charCompType, "CurrentHealth");
                _currentFocusField = FindField(_charCompType, "CurrentFocus");
                _baseModsField = FindField(_charCompType, "BaseStatModifiers");
                _playerApField = FindField(_playerCompType, "ActionPoints");
                _gameRunField = FindField(_envType, "GameRun");
                _entitiesProp = _gameRunType.GetProperty("Entities", AllFlags | BindingFlags.Static);
                if (_componentsField == null) throw new Exception("Entity.Components 未找到");
                if (_thingsField == null) throw new Exception("CharacterComponent.Things 未找到");
                if (_groupIndexField == null) throw new Exception("CharacterComponent.GroupIndex 未找到");
                if (_gameRunField == null) throw new Exception("Env.GameRun 未找到");
                if (_entitiesProp == null) throw new Exception("GameRunData.Entities 未找到");

                _setStat = NeedMethod(FindMethod(_charHelperType, "SetStat", new Type[] { _entityType, typeof(string), typeof(int) }), "CharacterHelper.SetStat");
                _appendStat = FindMethod(_charHelperType, "AppendStat", new Type[] { _entityType, typeof(string), typeof(int) });
                _setToMaxHealth = NeedMethod(FindMethod(_charHelperType, "SetToMaxHealth", new Type[] { _entityType }), "CharacterHelper.SetToMaxHealth");
                _setToMaxFocus = NeedMethod(FindMethod(_charHelperType, "SetToMaxFocus", new Type[] { _entityType }), "CharacterHelper.SetToMaxFocus");
                _isDead = FindMethod(_charHelperType, "IsDead", new Type[] { _entityType });
                _revive = NeedMethod(FindMethod(_charHelperType, "ReviveCharacter", new Type[] { _entityType }), "CharacterHelper.ReviveCharacter");
                _getGold = NeedMethod(FindMethod(_invHelperType, "GetCharacterGold", new Type[] { _entityType }), "InventoryHelper.GetCharacterGold");
                _increaseCurrency = NeedMethod(FindMethod(_invHelperType, "IncreaseCurrency", new Type[] { _entityType, typeof(int) }), "InventoryHelper.IncreaseCurrency");
                AddHealthCoreMethod = FindMethod(_charHelperType, "AddHealth", new Type[] { _entityType, typeof(int).MakeByRefType(), typeof(bool) });
                if (AddHealthCoreMethod == null || AddHealthCoreMethod.GetParameters().Length != 6)
                {
                    throw new Exception("CharacterHelper.AddHealth 核心重载未找到");
                }
                _giveByName = NeedMethod(FindMethod(_invHelperType, "GiveByName", new Type[] { typeof(string), typeof(int), _thingsField.FieldType }), "InventoryHelper.GiveByName");
                _takeByName = NeedMethod(FindMethod(_invHelperType, "TakeByName", new Type[] { typeof(string), typeof(int), _entityType }), "InventoryHelper.TakeByName");
                _addMovement = NeedMethod(FindMethod(_charHelperType, "AddMovement", new Type[] { _entityType, typeof(int) }), "CharacterHelper.AddMovement");
                _getLevel = NeedMethod(FindMethod(_progHelperType, "GetEntityLevel", new Type[] { _entityType }), "ProgressionHelper.GetEntityLevel");
                _getLevelCap = NeedMethod(FindMethod(_progHelperType, "GetEntityLevelCap", new Type[] { _entityType }), "ProgressionHelper.GetEntityLevelCap");
                _getXpToNext = NeedMethod(FindMethod(_progHelperType, "GetXpAmountToNextLevel", new Type[] { _entityType }), "ProgressionHelper.GetXpAmountToNextLevel");
                _entityGainXP = NeedMethod(FindMethod(_progHelperType, "EntityGainXP", new Type[] { _entityType, typeof(int), typeof(bool) }), "ProgressionHelper.EntityGainXP");
                _xpResultListType = _entityGainXP.GetParameters()[3].ParameterType;
                _getHealth = NeedMethod(FindMethod(_charHelperType, "GetHealth", new Type[] { _entityType }), "CharacterHelper.GetHealth");
                _getMaxHealth = NeedMethod(FindMethod(_charHelperType, "GetMaxHealth", new Type[] { _entityType, typeof(bool) }), "CharacterHelper.GetMaxHealth");
                _getFocus = NeedMethod(FindMethod(_charHelperType, "GetFocus", new Type[] { _entityType }), "CharacterHelper.GetFocus");
                _getMaxFocus = NeedMethod(FindMethod(_charHelperType, "GetMaxFocus", new Type[] { _entityType }), "CharacterHelper.GetMaxFocus");
                _getCharStat = FindExactMethod(_charHelperType, "GetStat", new Type[] { _entityType, typeof(string), typeof(bool) });
                _refreshUI = FindMethod(_gdType, "_doRefreshUIAll", new Type[] { typeof(bool) });
                if (_thingType != null)
                {
                    _thingConfigField = FindField(_thingType, "ConfigName");
                    _thingStackProp = _thingType.GetProperty("StackCount", AllFlags);
                }

                Ready = true;
                LastError = "";
                BindProfile();
                BindItemMeta();
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                return false;
            }
        }

        public static object GetEnv()
        {
            if (!Init()) return null;
            try { return _getEnv.Invoke(null, null); }
            catch (Exception) { return null; }
        }

        private static object CurrentRun()
        {
            if (!Init()) return null;
            try
            {
                object env = GetEnv();
                if (env == null) return null;
                return _gameRunField.GetValue(env);
            }
            catch (Exception) { return null; }
        }

        private static IDictionary ComponentsOf(object entity)
        {
            if (entity == null) return null;
            try { return _componentsField.GetValue(entity) as IDictionary; }
            catch (Exception) { return null; }
        }

        private static object Component(object entity, Type componentType)
        {
            IDictionary d = ComponentsOf(entity);
            if (d == null || componentType == null) return null;
            try { return d.Contains(componentType) ? d[componentType] : null; }
            catch (Exception) { return null; }
        }

        private static int GroupIndex(object entity)
        {
            object cc = Component(entity, _charCompType);
            if (cc == null) return -1;
            try { return Convert.ToInt32(_groupIndexField.GetValue(cc)); }
            catch (Exception) { return -1; }
        }

        public static bool IsFriendly(global::Entity entity)
        {
            return GroupIndex(entity) == 0;
        }

        public static bool IsEnemy(global::Entity entity)
        {
            return GroupIndex(entity) == 1;
        }

        public static List<object> GetParty()
        {
            List<object> result = new List<object>();
            if (!Init()) return result;
            try
            {
                object run = CurrentRun();
                if (run != null)
                {
                    object listObj = _entitiesProp.GetValue(run, null);
                    AddPartyEntities(listObj, result, true);
                    if (result.Count > 0) return result;
                }

                // 配队/仓库准备界面：Env.GameRun 可能尚未创建；当前真正已加入队伍的角色是
                // PartyManagementDirector._activeAssignedEntities（UserData.PartyCharacters 里旧的角色不一定是当前队伍）。
                object dir = GetCurrentDirector();
                if (dir != null && _partyMgmtType != null && _partyMgmtType.IsInstanceOfType(dir))
                {
                    PropertyInfo active = _partyMgmtType.GetProperty("_activeAssignedEntities", AllFlags);
                    if (active != null)
                    {
                        try { AddPartyEntities(active.GetValue(dir, null), result, false); }
                        catch (Exception) { }
                    }
                    return result;
                }
            }
            catch (Exception)
            {
            }
            return result;
        }

        private static void AddPartyEntities(object listObj, List<object> result, bool requirePlayer)
        {
            IEnumerable list = listObj as IEnumerable;
            if (list == null) return;
            foreach (object e in list)
            {
                if (e == null) continue;
                if (requirePlayer && _playerCompType != null && Component(e, _playerCompType) == null) continue;
                if (Component(e, _charCompType) == null) continue;
                if (!result.Contains(e)) result.Add(e);
            }
        }

        public static string CharacterName(object e)
        {
            if (e == null) return "?";
            try
            {
                object cc = Component(e, _charCompType);
                if (cc != null)
                {
                    string dn = _displayNameField == null ? "" : (_displayNameField.GetValue(cc) as string);
                    string cn = _charConfigNameField == null ? "" : (_charConfigNameField.GetValue(cc) as string);
                    bool hasDn = !string.IsNullOrEmpty(dn);
                    bool hasCn = !string.IsNullOrEmpty(cn);
                    if (hasDn && hasCn && dn != cn) return dn + " [" + cn + "]";
                    if (hasDn) return dn;
                    if (hasCn) return cn;
                }
            }
            catch (Exception) { }
            return "角色";
        }

        public static string RoleTitle(object e)
        {
            try
            {
                SyncItemLanguage();
                object cc=Component(e,_charCompType);
                string key=cc==null || _charConfigNameField==null ? null : _charConfigNameField.GetValue(cc) as string;
                if (!string.IsNullOrEmpty(key)) return TranslateItemKey(key) ?? CharacterShortName(e);
            }
            catch(Exception) { }
            return CharacterShortName(e);
        }

        public static string CharacterShortName(object e)
        {
            if (e == null) return "?";
            try
            {
                object cc = Component(e, _charCompType);
                if (cc != null)
                {
                    string cn = _charConfigNameField == null ? "" : (_charConfigNameField.GetValue(cc) as string);
                    string dn = _displayNameField == null ? "" : (_displayNameField.GetValue(cc) as string);
                    string s = !string.IsNullOrEmpty(cn) ? cn : dn;
                    if (string.IsNullOrEmpty(s)) s = "角色";
                    if (s.Length > 14) s = s.Substring(0, 14);
                    return s;
                }
            }
            catch (Exception) { }
            return "角色";
        }

        public static int GetLevel(object e)
        {
            try { return Convert.ToInt32(_getLevel.Invoke(null, new object[] { e })); }
            catch (Exception) { return 0; }
        }

        public static int GetLevelCap(object e)
        {
            try { return Convert.ToInt32(_getLevelCap.Invoke(null, new object[] { e })); }
            catch (Exception) { return 0; }
        }

        public static int GetHealth(object e)
        {
            try { return Convert.ToInt32(_getHealth.Invoke(null, new object[] { e })); }
            catch (Exception) { return 0; }
        }

        public static int GetMaxHealth(object e)
        {
            try { return Convert.ToInt32(_getMaxHealth.Invoke(null, new object[] { e, false })); }
            catch (Exception) { return 0; }
        }

        public static int GetFocus(object e)
        {
            try { return Convert.ToInt32(_getFocus.Invoke(null, new object[] { e })); }
            catch (Exception) { return 0; }
        }

        public static int GetMaxFocus(object e)
        {
            try { return Convert.ToInt32(_getMaxFocus.Invoke(null, new object[] { e })); }
            catch (Exception) { return 0; }
        }

        public static int GetActionPoints(object e)
        {
            try
            {
                object pc = Component(e, _playerCompType);
                if (pc == null || _playerApField == null) return 0;
                return Convert.ToInt32(_playerApField.GetValue(pc));
            }
            catch (Exception) { return 0; }
        }

        public static string CharacterLine(object e)
        {
            string line = CharacterName(e) + "  Lv." + GetLevel(e) + "/" + GetLevelCap(e)
                + "  HP " + GetHealth(e) + "/" + GetMaxHealth(e)
                + "  专注 " + GetFocus(e) + "/" + GetMaxFocus(e)
                + "  行动力 " + GetActionPoints(e);
            if (IsPartyManagementActive())
            {
                int lp = GetLoadoutPoints(e);
                if (lp > -99999) line += "  装备点 " + lp + (lp < 0 ? "（超支）" : "");
            }
            return line;
        }

        public static string Summary()
        {
            try
            {
                if (!Init()) return "游戏尚未载入（等待游戏数据）。" + LastError;
                object run = CurrentRun();
                List<object> party = GetParty();
                if (party.Count == 0)
                {
                    if (run == null) return "当前不在冒险中（队伍 0 人）。";
                    return "已进入游戏，但未找到玩家角色（可能正在载入或处于菜单）。";
                }
                int gold = 0;
                for (int i = 0; i < party.Count; i++)
                {
                    try { gold += Convert.ToInt32(_getGold.Invoke(null, new object[] { party[i] })); }
                    catch (Exception) { }
                }
                string prefix = (run == null && IsPartyManagementActive()) ? "准备界面" : "队伍";
                return prefix + " " + party.Count + " 人 · 全队金币 " + gold;
            }
            catch (Exception e)
            {
                return "状态读取失败: " + e.Message;
            }
        }

        private static bool EnsureProfileReady()
        {
            if (!Init())
            {
                ProfileError = LastError;
                return false;
            }
            if (!_profileBound) BindProfile();
            if (!_profileBound)
            {
                if (string.IsNullOrEmpty(ProfileError)) ProfileError = "档案 API 绑定失败。";
                return false;
            }
            if (GetConfigsObject() == null)
            {
                ProfileError = "Env.Configs 尚未就绪（等游戏主菜单加载完成后重试）。";
                return false;
            }
            return true;
        }

        private static object GetConfigsObject()
        {
            if (!_profileBound || _envConfigsField == null) return null;
            try { return _envConfigsField.GetValue(null); }
            catch (Exception) { return null; }
        }

        private static object GetLoreStoreDict()
        {
            object configs = GetConfigsObject();
            if (configs == null || _loreStoreField == null) return null;
            try { return _loreStoreField.GetValue(configs); }
            catch (Exception) { return null; }
        }

        private static object GetThingsConfigDict()
        {
            object configs = GetConfigsObject();
            if (configs == null || _cfgThingsField == null) return null;
            try { return _cfgThingsField.GetValue(configs); }
            catch (Exception) { return null; }
        }

        private static List<string> DictKeys(object dict)
        {
            List<string> keys = new List<string>();
            if (dict == null) return keys;
            try
            {
                PropertyInfo kp = dict.GetType().GetProperty("Keys", AllFlags);
                if (kp != null)
                {
                    IEnumerable en = kp.GetValue(dict, null) as IEnumerable;
                    if (en != null)
                    {
                        foreach (object k in en)
                        {
                            string s = k as string;
                            if (s != null) keys.Add(s);
                        }
                    }
                }
            }
            catch (Exception) { }
            return keys;
        }

        private static object DictGetValue(object dict, string key)
        {
            if (dict == null || key == null) return null;
            try
            {
                PropertyInfo ip = dict.GetType().GetProperty("Item", AllFlags);
                if (ip == null || ip.GetIndexParameters().Length != 1) return null;
                return ip.GetValue(dict, new object[] { key });
            }
            catch (Exception) { return null; }
        }

        private static List<string> LoreEntries()
        {
            if (_loreEntriesCache != null) return _loreEntriesCache;
            List<string> keys = DictKeys(GetLoreStoreDict());
            if (keys.Count > 0) _loreEntriesCache = keys;
            return keys;
        }

        private static int ProfileStat(string key, bool global)
        {
            return Convert.ToInt32(_statsGet.Invoke(null, new object[] { key, global ? _statGlobal : _statLocal }));
        }

        private static void ProfileSet(string key, int value)
        {
            _statsSet.Invoke(null, new object[] { key, value, _statLocal });
        }

        private static void ProfileAdd(string key, int value, bool global)
        {
            _statsAdd.Invoke(null, new object[] { key, value, global ? _statGlobal : _statLocal });
        }

        private static bool SaveProfileAsync(out string err)
        {
            err = "";
            if (_saveUserAsync == null || _envUserField == null)
            {
                err = "SaveUserAsync / Env.User 未找到。";
                return false;
            }
            object env = GetEnv();
            if (env == null)
            {
                err = "Env 尚未就绪。";
                return false;
            }
            object user = null;
            try { user = _envUserField.GetValue(env); }
            catch (Exception e) { err = Msg(e); return false; }
            if (user == null)
            {
                err = "Env.User 为空。";
                return false;
            }
            try
            {
                _saveUserAsync.Invoke(null, new object[] { user });
                return true;
            }
            catch (Exception e) { err = Msg(e); return false; }
        }

        public static bool IsUserSaveInFlight()
        {
            try { return _saveUserInFlightField != null && (bool)_saveUserInFlightField.GetValue(null); }
            catch (Exception) { return false; }
        }

        public static bool SaveProfile(out string err)
        {
            if (IsUserSaveInFlight())
            {
                err = "游戏正在写入档案，请稍后重试。";
                return false;
            }
            return SaveProfileAsync(out err);
        }

        private static object GetThingConfig(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            object cfg;
            if (_thingConfigsCache.TryGetValue(name, out cfg)) return cfg;
            object dict = GetThingsConfigDict();
            if (dict == null) return null;
            cfg = DictGetValue(dict, name);
            if (cfg != null) _thingConfigsCache[name] = cfg;
            return cfg;
        }

        private static object GetEquippable(object cfg)
        {
            if (cfg == null || _thingEquipField == null) return null;
            try { return _thingEquipField.GetValue(cfg); }
            catch (Exception) { return null; }
        }

        private static int EquipmentSlotMask(object equip)
        {
            if (equip == null || _equipSlotsField == null) return 0;
            int mask = 0;
            try
            {
                IEnumerable slots = _equipSlotsField.GetValue(equip) as IEnumerable;
                if (slots != null)
                {
                    foreach (object s in slots)
                    {
                        if (s == null) continue;
                        int v = Convert.ToInt32(s);
                        if (v >= 0 && v < 31) mask |= (1 << v);
                    }
                }
            }
            catch (Exception) { }
            return mask;
        }

        private static bool TagsContain(object cfg, string tag)
        {
            if (cfg == null || _thingTagsField == null) return false;
            try
            {
                IEnumerable tags = _thingTagsField.GetValue(cfg) as IEnumerable;
                if (tags != null)
                {
                    foreach (object t in tags)
                    {
                        string s = t as string;
                        if (s == tag) return true;
                    }
                }
            }
            catch (Exception) { }
            return false;
        }

        private static bool IsEquipmentName(string name)
        {
            object cfg = GetThingConfig(name);
            if (cfg == null) return false;
            if (GetEquippable(cfg) != null) return true;
            return TagsContain(cfg, "ARMOR") || TagsContain(cfg, "WEAPON");
        }

        public static int ItemCategory(string name)
        {
            if (string.IsNullOrEmpty(name)) return 8;
            int cat;
            if (_itemCategoryCache.TryGetValue(name, out cat)) return cat;
            cat = ComputeItemCategory(name);
            _itemCategoryCache[name] = cat;
            return cat;
        }

        private static int ComputeItemCategory(string name)
        {
            if (name.StartsWith("HERB_", StringComparison.OrdinalIgnoreCase)) return 4;
            if (name.StartsWith("SCROLL_", StringComparison.OrdinalIgnoreCase)) return 5;
            if (name.StartsWith("TOOL_", StringComparison.OrdinalIgnoreCase)) return 6;
            object cfg = GetThingConfig(name);
            if (cfg == null) return 8;
            object eq = GetEquippable(cfg);
            if (eq != null)
            {
                int mask = EquipmentSlotMask(eq);
                if ((mask & (1 << 0)) != 0) return 1;      // MAIN_HAND → 武器
                if ((mask & (1 << 6)) != 0) return 3;      // TRINKET → 饰品
                if (mask != 0) return 2;                    // 其余装备槽 → 装备
            }
            if (TagsContain(cfg, "WEAPON")) return 1;
            if (TagsContain(cfg, "ARMOR")) return 2;
            if (_thingConsumableField != null)
            {
                try { if (Convert.ToInt32(_thingConsumableField.GetValue(cfg)) != 0) return 7; }
                catch (Exception) { }
            }
            return 8;
        }

        public static bool HasItemTypeLookup
        {
            get { Init(); return _getItemType != null; }
        }

        public static int GetItemType(string name)
        {
            if (string.IsNullOrEmpty(name) || !Init() || _getItemType == null) return -1;
            int t;
            if (_itemTypeCache.TryGetValue(name, out t)) return t;
            try { t = Convert.ToInt32(_getItemType.Invoke(null, new object[] { name })); }
            catch (Exception) { t = -1; }
            _itemTypeCache[name] = t;
            return t;
        }

        public static Texture2D GetItemIconTexture(string name)
        {
            if (string.IsNullOrEmpty(name) || !Init() || _getThingIconTexture == null) return null;
            try
            {
                object r = _getThingIconTexture.Invoke(null, new object[] { name, true });
                return r as Texture2D;
            }
            catch (Exception) { return null; }
        }

        private static bool EnsureLang()
        {
            if (_langTranslate != null) return true;
            try
            {
                Type langType = FindType("Lang");
                if (langType == null) return false;
                _currentLangField = langType.GetField("CURRENT_LANG", AllFlags);
                _translationField = langType.GetField("__translations", AllFlags);
                _langTranslate = FindExactMethod(langType, "__t", new Type[]
                {
                    typeof(string), typeof(object), typeof(object), typeof(object), typeof(object), typeof(object), typeof(object), typeof(bool)
                });
                return _langTranslate != null;
            }
            catch (Exception) { return false; }
        }

        private static string CleanDisplayName(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            s = s.Replace("\u200B", "").Replace("\u200C", "").Replace("\u200D", "").Replace("\u2060", "").Replace("\uFEFF", "").Replace("\u00AD", "");
            s = s.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
            return s;
        }

        // 游戏会在切换语言时替换翻译表。只在物品页入口及单独生成日志时检查，
        // 避免每次搜索逐条反射，也避免语言表初始化前把配置名永久缓存下来。
        private static FieldInfo _currentLangField, _translationField;
        private static string _itemLanguage;
        private static IDictionary<string, string> _translations;
        private static string[] _indexedItems;
        private static readonly Dictionary<string, string> _variantLabels = new Dictionary<string, string>(StringComparer.Ordinal);

        private static void SyncItemLanguage()
        {
            if (!Init() || !EnsureLang()) return;
            string lang = null;
            IDictionary<string, string> table = null;
            try
            {
                if (_currentLangField != null) lang = _currentLangField.GetValue(null) as string;
                if (_translationField != null) table = _translationField.GetValue(null) as IDictionary<string, string>;
            }
            catch (Exception) { }
            if (lang == _itemLanguage && object.ReferenceEquals(table, _translations)) return;
            _book = null;
            _itemLanguage = lang;
            _translations = table;
            _displayNameCache.Clear();
            _variantLabels.Clear();
            _indexedItems = null;
        }

        private static string TranslateItemKey(string key)
        {
            string value;
            if (_translations != null)
            {
                if (!_translations.TryGetValue(key, out value)) return null;
            }
            else
            {
                if (_langTranslate == null) return null;
                try { value = _langTranslate.Invoke(null, new object[] { key, null, null, null, null, null, null, false }) as string; }
                catch (Exception) { return null; }
            }
            value = CleanDisplayName(value);
            return string.IsNullOrEmpty(value) || value == key ? null : value;
        }

        // 仅供简中列表检索的描述名，不改变配置或向动态物品虚构实例参数。
        private static readonly Dictionary<string, string> _zhFamilies = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "LORESTORE_LOCK", "学识商店锁定占位" }, { "LANTERN_GRAVEDIGGER", "灵魂灯笼" },
            { "AXE_BISONTAUR_KINGSMAZE", "牛头怪之斧（国王迷宫）" },
            { "AXE_POSSESSED_HEAVY", "附魔重斧" }, { "AXE_POSSESSED_LIGHT", "附魔轻斧" },
            { "BLADE_DESERT_MEDIUM", "沙漠之刃" }, { "BLADE_LEPRECHAUN_REWARD", "小妖精之刃" },
            { "BLADE_OMUS_MEDIUM", "奥姆斯之刃" }, { "BLUNT_KINGBONER_HEAVY", "镶宝石的棍棒" },
            { "BLUNT_SKELLYMINER_HEAVY", "骷髅矿工重锤" }, { "BLUNT_SKRAEVIN_FIRE", "斯克雷文火焰锤" },
            { "BLUNT_SKRAEVIN_HAMMER", "斯克雷文之锤" }, { "BLUNT_SKRAEVIN_HEAVY", "斯克雷文重锤" },
            { "BLUNT_SKRAEVIN_ICE", "斯克雷文寒冰锤" }, { "BLUNT_SKRAEVIN_SHOCK", "斯克雷文雷电锤" },
            { "BOOK_HERMIT_SCHOLAR", "隐士学者之书" }, { "BOOMERANG_DESERT_HEAVY", "沙漠重型回旋镖" },
            { "BOOMERANG_MERC_HEAVY", "佣兵重型回旋镖" }, { "BOW_POSSESSED_MEDIUM", "附魔弓" },
            { "GUN_MERC_MEDIUM", "佣兵火枪" }, { "LUTE_MERC_HEAVY", "佣兵重型鲁特琴" },
            { "LUTE_ROYALDROLL_MEDIUM", "宫廷小丑鲁特琴" }, { "ORB_ISOSPORE_LIGHT", "同形孢子法球" },
            { "ORB_MERC_LIGHT", "佣兵法球" }, { "ORB_MINDBENDER_LIGHT", "心灵扭曲者法球" },
            { "ORB_MINDBENDER_MAZE", "心灵扭曲者迷宫法球" }, { "ORB_MINDSLAYER_LIGHT", "心灵杀手法球" },
            { "ORB_MINDSLAYER_STARVED", "饥饿心灵杀手法球" }, { "ORB_STAR_MATTER_PORTAL", "星物质传送法球" },
            { "POLEARM_MERC_MEDIUM", "佣兵长柄武器" }, { "POLEARM_PUNCHING_BAG_LIGHT", "训练长杆" },
            { "RAPIER_DEMON_KING", "魔王刺剑" }, { "RAPIER_MERC_LIGHT", "佣兵轻刺剑" },
            { "STAFF_EVILQUEEN", "邪恶女王法杖" }, { "STAFF_HAG_CURSE", "女巫诅咒法杖" },
            { "STAFF_IMP_MAZE", "迷宫小鬼法杖" }, { "STAFF_SKRAEVIN_LIGHT", "斯克雷文轻法杖" },
            { "STAFF_BOSS_MERLING_DRUNK", "海人首领法杖" }, { "STAFF_BOSS_MUMMY_PHARAOH", "木乃伊法老法杖" },
            { "STAFF_HAG_SEA_ENEMY", "海女巫法杖" }, { "THROW_DESERT_BOMB", "沙漠炸弹" },
            { "WAND_ISOSPORE_BASIC", "同形孢子魔杖" }, { "WAND_ISOSPORE_PET", "同形孢子伙伴魔杖" },
            { "UNARMED", "徒手" }, { "UNARMED_PUGILIST", "斗士拳击" },
            { "UNARMED_BOSS_JELLYKING_B", "果冻之王" }, { "UNARMED_BOSS_SOLDIER_CRYPT", "墓穴士兵" },
            { "UNARMED_COMPANION_HAWK_LIGHTNING", "闪电鹰伙伴" }, { "UNARMED_HAWK_LIGHTNING", "闪电鹰" },
            { "UNARMED_COMPANION_WOLF_HELLHOUND", "地狱犬伙伴" }, { "UNARMED_WOLF_CHAOSHOUND", "混沌猎犬" },
            { "UNARMED_ELEMENTAL_ICE", "冰元素" }, { "UNARMED_ELEMENTAL_LIGHTNING", "雷元素" },
            { "UNARMED_GHOST_CURSE", "诅咒幽灵" }, { "UNARMED_JELLY_SHOCK", "雷电果冻" },
            { "UNARMED_MINDSLAYER_ELITE", "精英心灵杀手" }, { "UNARMED_MINION_BEE_MELEE", "近战蜂" }
        };

        private static string FamilyOf(string key)
        {
            int pos = key.LastIndexOf('_');
            int number;
            return pos > 0 && int.TryParse(key.Substring(pos + 1), out number) ? key.Substring(0, pos) : key;
        }

        private static string ChineseItemName(string name)
        {
            if (name == "LANTERN_GRAVEDIGGER") return "灵魂灯笼（无编号）";
            if (name == "DEED_MERCENARY_01") return "佣兵契约";
            if (name == "MISC_WHEELPIECE_01") return "死亡之轮楔子";
            int state = name.IndexOf("_STATE_", StringComparison.Ordinal);
            string key = state < 0 ? name : name.Substring(0, state);
            string family = FamilyOf(key);
            string desc;
            _zhFamilies.TryGetValue(family, out desc);
            if (!key.StartsWith("UNARMED_", StringComparison.Ordinal)) return desc ?? name;
            // 徒手攻击常只有对应生物的本地化名称，先查相同编号，再查基础形态。
            if (desc == null && family.Length > 8) desc = TranslateItemKey(key.Substring(8)) ?? TranslateItemKey(family.Substring(8) + "_00");
            if (string.IsNullOrEmpty(desc) || desc == "N/A" || desc == "不适用") return "徒手攻击";
            return desc + (state < 0 ? "·徒手" : (name.EndsWith("_FLYING", StringComparison.Ordinal) ? "·飞行" : "·变体"));
        }

        public static string ItemDisplayName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string display;
            if (_displayNameCache.TryGetValue(name, out display)) return display;
            display = TranslateItemKey(name);
            if (string.Equals(_itemLanguage, "zh-cn", StringComparison.OrdinalIgnoreCase)
                && (display == null || display == "N/A" || display == "不适用" || display == "？？？？？"))
                display = ChineseItemName(name);
            if (display == null) display = name;
            if (_translations == null || _translations.Count > 0) _displayNameCache[name] = display;
            return display;
        }

        // 对完整目录分组，切换范围、搜索和翻页时保留同一标识。末尾数字是配置编号，不是材质阶级。
        public static void PrepareItemLabels(string[] items)
        {
            SyncItemLanguage();
            if (_langTranslate == null || items == null || items == _indexedItems || (_translations != null && _translations.Count == 0)) return;
            _variantLabels.Clear();
            var groups = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string key in items)
            {
                string display = ItemDisplayName(key);
                List<string> group;
                if (!groups.TryGetValue(display, out group)) groups[display] = group = new List<string>();
                group.Add(key);
            }
            foreach (var pair in groups)
            {
                List<string> group = pair.Value;
                if (group.Count < 2) continue;
                string family = FamilyOf(group[0]);
                bool same = group.TrueForAll(delegate(string k) { return FamilyOf(k) == family && k.Length > family.Length; });
                for (int i = 0; i < group.Count; i++)
                {
                    string key = group[i];
                    string tag = same ? key.Substring(family.Length) : "#" + (i + 1);
                    _variantLabels[key] = pair.Key + " " + tag;
                }
            }
            _indexedItems = items;
        }

        public static string ItemButtonName(string name)
        {
            string label;
            return _variantLabels.TryGetValue(name, out label) ? label : ItemDisplayName(name);
        }


        /// <summary>中文名 [CONFIG_NAME]；无翻译时只返回配置名。</summary>
        public static string ItemLabel(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            SyncItemLanguage();
            string d = ItemDisplayName(name);
            if (d == name) return name;
            return d + " [" + name + "]";
        }

        private static void GetTierRange(string name, out int minTier, out int maxTier)
        {
            minTier = 0;
            maxTier = 0;
            try
            {
                object cfg = GetThingConfig(name);
                if (cfg != null)
                {
                    if (_thingMinTierField != null) minTier = (int)Convert.ToSingle(_thingMinTierField.GetValue(cfg));
                    if (_thingMaxTierField != null) maxTier = (int)Convert.ToSingle(_thingMaxTierField.GetValue(cfg));
                }
            }
            catch (Exception) { minTier = 0; maxTier = 0; }
            if (minTier < 0) minTier = 0;
            if (maxTier < minTier) maxTier = minTier;
        }

        private static object GetGiveGameRandom()
        {
            object gr = GetGameRandom();
            if (gr != null) return gr;
            try
            {
                Type t = FindType("GameRandom");
                if (t != null) return Activator.CreateInstance(t);
            }
            catch (Exception) { }
            return null;
        }

        public static string[] AllItemNames()
        {
            if (_allItemNamesCache != null) return _allItemNamesCache;
            List<string> names = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string n in ItemNames())
            {
                if (!string.IsNullOrEmpty(n) && seen.Add(n)) names.Add(n);
            }
            object thingsDict = GetThingsConfigDict();
            if (thingsDict != null)
            {
                foreach (string k in DictKeys(thingsDict))
                {
                    if (string.IsNullOrEmpty(k)) continue;
                    if (k == "CHAOS_REDUCE_01" || k == "LIFE_POOL_UP_01") continue;
                    if (_statPseudoNames.Contains(k)) continue;
                    if (seen.Add(k)) names.Add(k);
                }
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            if (thingsDict != null && names.Count > ItemNames().Length) return _allItemNamesCache = names.ToArray();
            return names.ToArray();
        }

        // 仅处理 SkillConfigs 中的角色被动技能，不把战斗动作或状态当作背包物品。
        public sealed class AbilityBook
        {
            public readonly List<string> Skills = new List<string>();
            public readonly List<string> Traits = new List<string>();
            public readonly List<string> Classes = new List<string>();
            public readonly Dictionary<string, List<string>> Talents = new Dictionary<string, List<string>>();
            public readonly Dictionary<string, string> Expansion = new Dictionary<string, string>();
            public readonly Dictionary<string, string> Effects = new Dictionary<string, string>();
            public readonly Dictionary<string, string> Titles = new Dictionary<string, string>();
            public string Title(string key)
            {
                string title;
                return key != null && Titles.TryGetValue(key, out title) ? title : (key ?? "");
            }
            public bool Matches(string key, string text)
            {
                if (text.Length == 0 || key.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    Title(key).IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                List<string> list;
                return Talents.TryGetValue(key, out list) && list.Exists(delegate(string k) { return Matches(k, text); });
            }
        }

        private static AbilityBook _book;
        private static object _bookSource;
        private static string AbilityText(string key)
        {
            string value = TranslateItemKey(key);
            if (value == null) return "";
            value = System.Text.RegularExpressions.Regex.Replace(value, @"\[\[[^\]]*\]\]|<[^>]+>", "");
            value = System.Text.RegularExpressions.Regex.Replace(value, @"@@([A-Za-z0-9_]+)@@",
                delegate(System.Text.RegularExpressions.Match m) { return TranslateItemKey(m.Groups[1].Value) ?? ""; });
            return System.Text.RegularExpressions.Regex.Replace(value, @"\s+", " ").Trim();
        }

        public static AbilityBook Abilities()
        {
            SyncItemLanguage();
            object configs = GetConfigsObject();
            if (configs == null || (_translations != null && _translations.Count == 0)) return null;
            if (_book != null && object.ReferenceEquals(configs, _bookSource)) return _book;
            object skills = FindField(configs.GetType(), "SkillConfigs").GetValue(configs);
            object classes = FindField(configs.GetType(), "Characters").GetValue(configs);
            object things = GetThingsConfigDict();
            if (skills == null || classes == null || things == null) return null;
            AbilityBook book = new AbilityBook();
            foreach (string k in DictKeys(skills))
            {
                if (!k.StartsWith("SKILL_", StringComparison.Ordinal) || !Enum.IsDefined(typeof(eSkills), k)) continue;
                book.Skills.Add(k);
                book.Titles[k] = TranslateItemKey(k) ?? k;
                string text = AbilityText("UI_ENCYCLOPEDIA_" + k);
                if (text.Length == 0) text = AbilityText(k + "_DESCRIPTION");
                book.Effects[k] = text.Length > 0 ? text : "游戏百科未提供简介，实际效果以触发条件为准。";
            }
            foreach (string k in DictKeys(things))
            {
                if (!k.StartsWith("TRAIT_", StringComparison.Ordinal)) continue;
                ThingConfig cfg = DictGetValue(things, k) as ThingConfig;
                if (cfg == null) continue;
                book.Traits.Add(k);
                book.Titles[k] = TranslateItemKey(k) ?? k;
                book.Expansion[k] = cfg.Expansion.ToString();
                string text = AbilityText(k + "_DESCRIPTION");
                List<string> bonuses = new List<string>();
                if (cfg.Equippable != null)
                {
                    object stats = FindField(cfg.Equippable.GetType(), "Stats").GetValue(cfg.Equippable);
                    foreach (string stat in DictKeys(stats))
                    {
                        int amount = Convert.ToInt32(DictGetValue(stats, stat));
                        bonuses.Add((TranslateItemKey("CHAR_STAT_" + stat) ?? stat) + (amount > 0 ? "+" : "") + amount);
                    }
                    if (cfg.Equippable.Passives != null)
                        foreach (string p in cfg.Equippable.Passives) bonuses.Add(TranslateItemKey(p) ?? p);
                }
                book.Effects[k] = (bonuses.Count == 0 ? "" : string.Join("、", bonuses.ToArray()) + "。") + text;
            }
            foreach (string k in DictKeys(classes))
            {
                CharacterConfig cfg = DictGetValue(classes, k) as CharacterConfig;
                if (cfg == null || cfg.Tags == null || !cfg.Tags.Contains("PLAYER")) continue;
                List<string> talents = new List<string>();
                if (cfg.Passives != null)
                    foreach (string p in cfg.Passives) if (book.Skills.Contains(p) && !talents.Contains(p)) talents.Add(p);
                book.Classes.Add(k);
                book.Talents[k] = talents;
                book.Titles[k] = TranslateItemKey(k) ?? k;
                book.Expansion[k] = cfg.Expansion.ToString();
            }
            if (book.Skills.Count == 0 || book.Classes.Count == 0 || book.Traits.Count == 0) return null;
            book.Skills.Sort(StringComparer.Ordinal);
            book.Traits.Sort(StringComparer.Ordinal);
            book.Classes.Sort(StringComparer.Ordinal);
            // 仅由同一扩展的职业赋予的技能沿用该扩展标记。
            foreach (string skill in book.Skills)
            {
                string source = null;
                foreach (string role in book.Classes)
                {
                    if (!book.Talents[role].Contains(skill)) continue;
                    string exp = book.Expansion[role];
                    if (source != null && source != exp) { source = "BASE"; break; }
                    source = exp;
                }
                if (source != null) book.Expansion[skill] = source;
            }
            _bookSource = configs;
            _book = book;
            return book;
        }

        public static bool CanGrant(AbilityBook book, string key)
        {
            string expansion;
            if (!book.Expansion.TryGetValue(key, out expansion) || expansion == "BASE") return true;
            if (expansion == "DEV") return false;
            HashSet<string> enabled = EnabledExpansionNames();
            return enabled != null && enabled.Contains(expansion);
        }

        // 每个角色单独记录强制启用或停用。恢复时只删本插件对该技能的标记。
        private const string SkillPrefix = "com.xiaoxi.ftk2cheat.skill.";
        public static bool SkillHooksReady { get; private set; }
        public static void PatchSkills(Harmony harmony)
        {
            Type entity = typeof(global::Entity);
            MethodInfo passive = FindExactMethod(typeof(CoreHelper), "HasPassive", new Type[] { entity, typeof(string), typeof(bool) });
            MethodInfo list = FindExactMethod(typeof(CharacterHelper), "GetPassiveSkills", new Type[] { entity });
            MethodInfo value = FindExactMethod(typeof(CharacterHelper), "GetSkillValue", new Type[] { entity, typeof(eSkills), typeof(bool) });
            if (passive == null || list == null || value == null) throw new MissingMethodException("未找到技能接口");
            harmony.Patch(passive, postfix: new HarmonyMethod(typeof(Game).GetMethod("PassivePostfix", AllFlags)));
            harmony.Patch(list, postfix: new HarmonyMethod(typeof(Game).GetMethod("SkillsPostfix", AllFlags)));
            harmony.Patch(value, postfix: new HarmonyMethod(typeof(Game).GetMethod("SkillValuePostfix", AllFlags)));
            SkillHooksReady = true;
        }

        private static int OverrideMode(CharacterComponent cc, string key)
        {
            string mode;
            if (cc == null || cc.CustomData == null || cc.CustomData.Count == 0 ||
                !cc.CustomData.TryGetValue(SkillPrefix + key, out mode)) return 0;
            return mode == "+" ? 1 : mode == "-" ? -1 : 0;
        }

        private static void PassivePostfix(global::Entity __0, string __1, ref bool __result)
        {
            CharacterComponent cc;
            if (!SkillHooksReady || __0 == null || __1 == null || !__1.StartsWith("SKILL_", StringComparison.Ordinal)
                || !__0.TryGet<CharacterComponent>(out cc)) return;
            int mode = OverrideMode(cc, __1);
            if (mode != 0) __result = mode > 0;
        }

        private static void SkillValuePostfix(global::Entity __0, eSkills __1, ref int __result)
        {
            CharacterComponent cc;
            if (!SkillHooksReady || __0 == null || !__0.TryGet<CharacterComponent>(out cc)
                || cc == null || cc.CustomData == null || cc.CustomData.Count == 0) return;
            int mode = OverrideMode(cc, __1.ToString());
            if (mode < 0) __result = 0;
            else if (mode > 0 && __result < 1) __result = 1;
        }

        private static void SkillsPostfix(global::Entity __0, List<string> __result)
        {
            CharacterComponent cc;
            if (!SkillHooksReady || __0 == null || __result == null || !__0.TryGet<CharacterComponent>(out cc)
                || cc == null || cc.CustomData == null) return;
            foreach (KeyValuePair<string, string> kv in cc.CustomData)
            {
                if (!kv.Key.StartsWith(SkillPrefix + "SKILL_", StringComparison.Ordinal)) continue;
                string key = kv.Key.Substring(SkillPrefix.Length);
                if (!Enum.IsDefined(typeof(eSkills), key)) continue;
                if (kv.Value == "+" && !__result.Contains(key)) __result.Add(key);
                if (kv.Value == "-") __result.RemoveAll(delegate(string s) { return s == key; });
            }
        }

        private static Thing FindTrait(CharacterComponent cc, string key)
        {
            if (cc == null || cc.Things == null) return null;
            return cc.Things.Find(delegate(Thing t) { return t != null && t.ConfigName == key; });
        }

        public static string AbilityStatus(object target, string key, bool trait)
        {
            try
            {
                global::Entity entity = (global::Entity)target;
                CharacterComponent cc = entity.Get<CharacterComponent>();
                if (trait) return FindTrait(cc, key) != null ? "已拥有" : "未拥有";
                int mode = OverrideMode(cc, key);
                if (mode != 0 && SkillHooksReady) return mode > 0 ? "已添加" : "已停用";
                return CharacterHelper.HasSkill(entity, (eSkills)Enum.Parse(typeof(eSkills), key), false) ? "原有" : "未拥有";
            }
            catch (Exception) { return "未知"; }
        }

        public static int ChangeAbility(List<object> targets, string key, int mode, Func<bool> backup, out string message)
        {
            message = "";
            AbilityBook book = Abilities();
            if (book == null || targets == null || targets.Count == 0 || mode < -1 || mode > 1)
            { message = "未找到能力目录或选中角色。"; return 0; }
            bool trait = book.Traits.Contains(key);
            if (!trait && !book.Skills.Contains(key)) { message = "无效技能。"; return 0; }
            if (trait && mode == 0) { message = "特质请使用添加或移除。"; return 0; }
            if (!trait && !SkillHooksReady) { message = "技能接口未就绪，请检查 BepInEx 日志。"; return 0; }
            if (mode > 0 && !CanGrant(book, key)) { message = "该条目属于未启用的扩展或开发内容。"; return 0; }
            int changed = 0, errors = 0;
            string first = "";
            bool ready = false;
            foreach (object obj in targets)
            {
                try
                {
                    global::Entity e = (global::Entity)obj;
                    CharacterComponent cc = e.Get<CharacterComponent>();
                    if (cc == null) throw new InvalidOperationException("缺少角色组件");
                    Thing found = trait ? FindTrait(cc, key) : null;
                    if (trait ? ((found != null) == (mode > 0)) : (OverrideMode(cc, key) == mode)) continue;
                    if (!ready)
                    {
                        if (!backup()) { message = "已取消修改。"; return -1; }
                        ready = true;
                    }
                    if (trait)
                    {
                        if (mode > 0) CharacterHelper.GiveTrait(e, key);
                        else CharacterHelper.RemoveTrait(e, found);
                        if (mode > 0 ? FindTrait(cc, key) == null : cc.Things.Contains(found))
                            throw new InvalidOperationException("游戏没有应用特质变更");
                    }
                    else
                    {
                        if (mode == 0) cc.CustomData.Remove(SkillPrefix + key);
                        else
                        {
                            if (cc.CustomData == null) cc.CustomData = new Dictionary<string, string>();
                            cc.CustomData[SkillPrefix + key] = mode > 0 ? "+" : "-";
                        }
                    }
                    changed++;
                }
                catch (Exception ex) { errors++; if (first.Length == 0) first = Msg(ex); }
            }
            string action = mode == 0 ? "恢复原状" : mode > 0 ? "添加" : trait ? "移除" : "停用";
            message = book.Title(key) + " · " + action + "，已修改 " + changed + " 人，未变化 " + (targets.Count - changed - errors) + " 人。";
            if (errors > 0) message += "失败 " + errors + " 人：" + first;
            return changed;
        }


        private static HashSet<string> EnabledExpansionNames()
        {
            try
            {
                if (_getEnabledExpansions == null) return null;
                object res = _getEnabledExpansions.Invoke(null, new object[] { false, false });
                IEnumerable list = res as IEnumerable;
                if (list == null) return null;
                HashSet<string> set = new HashSet<string>(StringComparer.Ordinal);
                foreach (object o in list) if (o != null) set.Add(o.ToString());
                return set;
            }
            catch (Exception) { return null; }
        }

        private static bool IsLoreEntryEnabled(object cfg, HashSet<string> enabled)
        {
            if (enabled == null || cfg == null || _loreExpansionField == null) return true;
            try
            {
                object exp = _loreExpansionField.GetValue(cfg);
                if (exp == null) return true;
                return enabled.Contains(exp.ToString());
            }
            catch (Exception) { return true; }
        }

        public static int UnlockAllSkins(out string err)
        {
            err = "";
            int count = 0;
            if (!EnsureProfileReady())
            {
                err = ProfileError;
                return 0;
            }
            object dict = GetLoreStoreDict();
            HashSet<string> enabled = EnabledExpansionNames();
            foreach (string key in LoreEntries())
            {
                if (!key.StartsWith("SKIN_", StringComparison.Ordinal)) continue;
                try
                {
                    if (!IsLoreEntryEnabled(DictGetValue(dict, key), enabled)) continue;
                    if (ProfileStat(key, false) > 0) continue;
                    ProfileSet(key, 0);
                    if (_loreGetCost != null)
                    {
                        try { _loreGetCost.Invoke(null, new object[] { key }); }
                        catch (Exception) { }
                    }
                    ProfileAdd(key, 1, false);
                    ProfileAdd("LORE_POINTS_SPENT", 1, false);
                    ProfileAdd("LORE_STORE_PURCHASES", 1, false);
                    count++;
                }
                catch (Exception e)
                {
                    if (err.Length == 0) err = Msg(e);
                }
            }
            if (count > 0)
            {
                string serr;
                if (!SaveProfileAsync(out serr)) err += (err.Length > 0 ? "；" : "") + "保存档案失败: " + serr;
            }
            return count;
        }

        private static bool ProfileOwned(string key)
        {
            // LoreStoreHelper.IsItemPurchased 内部固定读取 GLOBAL 统计，会优先读联机同步字典；
            // 这里的拥有状态以本地档案 LocalStats 为准，避免单机界面数量与磁盘持久化结果不一致。
            return ProfileStat(key, false) > 0;
        }

        public static int UnlockAllLoreStore(out string err)
        {
            err = "";
            if (!EnsureProfileReady())
            {
                err = ProfileError;
                return 0;
            }
            object dict = GetLoreStoreDict();
            HashSet<string> enabled = EnabledExpansionNames();
            List<string> pending = new List<string>();
            foreach (string key in LoreEntries())
            {
                try
                {
                    bool isSkin = key.StartsWith("SKIN_", StringComparison.Ordinal);
                    object cfg = DictGetValue(dict, key);
                    if (!IsLoreEntryEnabled(cfg, enabled)) continue;
                    int max = (cfg != null && _loreMaxStateField != null) ? Convert.ToInt32(_loreMaxStateField.GetValue(cfg)) : 0;
                    bool purchasable = isSkin || max >= 1;
                    if (purchasable && !ProfileOwned(key)) pending.Add(key);
                }
                catch (Exception) { }
            }
            if (pending.Count == 0) return 0;
            // 游戏原生的全解锁逻辑会同时处理 UnlockStatID 型条目（成就/全局解锁统计）。
            if (_loreUnlockAll != null)
            {
                try { _loreUnlockAll.Invoke(null, new object[] { 1 }); }
                catch (Exception e) { if (err.Length == 0) err = Msg(e); }
            }
            // 原生逻辑只处理 DefaultState 在 [-2,1] 的条目；其余条目按存档统计补足。
            foreach (string key in pending)
            {
                try
                {
                    if (ProfileOwned(key)) continue;
                    object cfg = DictGetValue(dict, key);
                    if (cfg == null) continue;
                    string uid = _loreUnlockStatIdField != null ? _loreUnlockStatIdField.GetValue(cfg) as string : null;
                    if (!string.IsNullOrEmpty(uid) && _loreUnlockStatValField != null)
                    {
                        int uval = Convert.ToInt32(_loreUnlockStatValField.GetValue(cfg));
                        _statsSet.Invoke(null, new object[] { uid, uval, _statGlobal });
                    }
                    if (_loreMaxStateField == null) continue;
                    int max = Convert.ToInt32(_loreMaxStateField.GetValue(cfg));
                    if (max < 1) continue;
                    ProfileSet(key, 0);
                    if (_loreGetCost != null)
                    {
                        try { _loreGetCost.Invoke(null, new object[] { key }); }
                        catch (Exception) { }
                    }
                    for (int i = 0; i < max; i++)
                    {
                        ProfileAdd(key, 1, false);
                        ProfileAdd("LORE_POINTS_SPENT", 1, false);
                        ProfileAdd("LORE_STORE_PURCHASES", 1, false);
                    }
                }
                catch (Exception e)
                {
                    if (err.Length == 0) err = Msg(e);
                }
            }
            int count = 0;
            foreach (string key in pending)
            {
                try { if (ProfileOwned(key)) count++; }
                catch (Exception) { }
            }
            if (count > 0)
            {
                string serr;
                if (!SaveProfileAsync(out serr)) err += (err.Length > 0 ? "；" : "") + "保存档案失败: " + serr;
            }
            return count;
        }

        public static bool AddLore(int amount, out string err)
        {
            err = "";
            if (amount < 1)
            {
                err = "数量必须大于 0。";
                return false;
            }
            if (!EnsureProfileReady())
            {
                err = ProfileError;
                return false;
            }
            try
            {
                ProfileAdd("TOTAL_LORE", amount, true);
                string serr;
                if (!SaveProfileAsync(out serr)) err = "保存档案失败: " + serr;
                return true;
            }
            catch (Exception e)
            {
                err = Msg(e);
                return false;
            }
        }

        public static string ProfileSummary()
        {
            if (!EnsureProfileReady()) return "档案读取失败: " + ProfileError;
            try
            {
                int totalLore = ProfileStat("TOTAL_LORE", true);
                int skinsOwned = 0, skinsTotal = 0, loreOwned = 0, loreTotal = 0;
                object dict = GetLoreStoreDict();
                HashSet<string> enabled = EnabledExpansionNames();
                foreach (string key in LoreEntries())
                {
                    object entryCfg = DictGetValue(dict, key);
                    if (!IsLoreEntryEnabled(entryCfg, enabled)) continue;
                    bool isSkin = key.StartsWith("SKIN_", StringComparison.Ordinal);
                    bool owned = false;
                    try { owned = ProfileOwned(key); }
                    catch (Exception) { owned = false; }
                    if (isSkin)
                    {
                        skinsTotal++;
                        if (owned) skinsOwned++;
                    }
                    else
                    {
                        int max = 0;
                        try
                        {
                            if (entryCfg != null && _loreMaxStateField != null) max = Convert.ToInt32(_loreMaxStateField.GetValue(entryCfg));
                        }
                        catch (Exception) { max = 0; }
                        if (max >= 1)
                        {
                            loreTotal++;
                            if (owned) loreOwned++;
                        }
                    }
                }
                return "总学识：" + totalLore + "\n皮肤：" + skinsOwned + " / " + skinsTotal + " 已拥有\n学识商店条目：" + loreOwned + " / " + loreTotal + " 已解锁\n档案条目总数：" + LoreEntries().Count;
            }
            catch (Exception e)
            {
                return "档案读取失败: " + Msg(e);
            }
        }

        public static string[] ItemNames()
        {
            if (_itemNamesCache != null) return _itemNamesCache;
            List<string> names = new List<string>();
            if (Init() && _itemEnumType != null && _itemEnumType.IsEnum)
            {
                try { names.AddRange(Enum.GetNames(_itemEnumType)); }
                catch (Exception) { }
            }
            if (names.Count == 0)
            {
                names.AddRange(PackItems);
                return names.ToArray();
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            _itemNamesCache = names.ToArray();
            return _itemNamesCache;
        }

        public static int CountItem(object e, string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return 0;
            try
            {
                object cc = Component(e, _charCompType);
                if (cc == null || _thingsField == null || _thingConfigField == null || _thingStackProp == null) return 0;
                IEnumerable list = _thingsField.GetValue(cc) as IEnumerable;
                if (list == null) return 0;
                int total = 0;
                foreach (object t in list)
                {
                    if (t == null) continue;
                    string cn = _thingConfigField.GetValue(t) as string;
                    if (cn == itemName) total += Convert.ToInt32(_thingStackProp.GetValue(t, null));
                }
                return total;
            }
            catch (Exception) { return 0; }
        }

        public static int AddGold(List<object> targets, int amount)
        {
            int n = 0;
            if (targets == null) return 0;
            foreach (object e in targets)
            {
                try
                {
                    _increaseCurrency.Invoke(null, new object[] { e, amount });
                    n++;
                }
                catch (Exception)
                {
                }
            }
            return n;
        }

        private static object NewResultList()
        {
            try
            {
                ParameterInfo[] ps = _revive.GetParameters();
                return Activator.CreateInstance(ps[1].ParameterType);
            }
            catch (Exception) { return null; }
        }

        public static int HealParty(List<object> targets)
        {
            int n = 0;
            if (targets == null) return 0;
            foreach (object e in targets)
            {
                try
                {
                    bool dead = false;
                    if (_isDead != null)
                    {
                        try { dead = (bool)_isDead.Invoke(null, new object[] { e }); }
                        catch (Exception) { }
                    }
                    if (dead)
                    {
                        try { _revive.Invoke(null, new object[] { e, NewResultList() }); }
                        catch (Exception) { }
                    }
                    _setToMaxHealth.Invoke(null, new object[] { e });
                    _setToMaxFocus.Invoke(null, new object[] { e });
                    n++;
                }
                catch (Exception)
                {
                }
            }
            return n;
        }

        public static int AddMovement(List<object> targets, int delta)
        {
            int n = 0;
            if (targets == null || delta == 0) return 0;
            foreach (object e in targets)
            {
                try
                {
                    _addMovement.Invoke(null, new object[] { e, delta });
                    n++;
                }
                catch (Exception)
                {
                }
            }
            return n;
        }

        private static void CaptureStatSnapshot(List<object> targets)
        {
            _snapEntities.Clear();
            _snapStats.Clear();
            _snapLevels.Clear();
            _snapRun = CurrentRun();
            foreach (object e in targets)
            {
                Dictionary<string, int> copy = new Dictionary<string, int>();
                try
                {
                    object cc = Component(e, _charCompType);
                    if (cc != null && _baseModsField != null)
                    {
                        IDictionary d = _baseModsField.GetValue(cc) as IDictionary;
                        if (d != null)
                        {
                            foreach (DictionaryEntry kv in d) copy[(string)kv.Key] = Convert.ToInt32(kv.Value);
                        }
                    }
                }
                catch (Exception) { }
                _snapEntities.Add(e);
                _snapStats.Add(copy);
                int lv = -1;
                try { lv = Convert.ToInt32(_getLevel.Invoke(null, new object[] { e })); }
                catch (Exception) { }
                _snapLevels.Add(lv);
            }
        }

        public static void InvalidateStatSnapshot()
        {
            _snapEntities.Clear();
            _snapStats.Clear();
            _snapLevels.Clear();
        }

        public static int BuffStats(List<object> targets, int delta, string[] statKeys)
        {
            if (targets == null || delta == 0 || statKeys == null || statKeys.Length == 0) return 0;
            if (delta > 0) CaptureStatSnapshot(targets);
            int n = 0;
            foreach (object e in targets)
            {
                try
                {
                    foreach (string key in statKeys)
                    {
                        if (string.IsNullOrEmpty(key)) continue;
                        if (_appendStat != null) _appendStat.Invoke(null, new object[] { e, key, delta });
                        else _setStat.Invoke(null, new object[] { e, key, delta });
                    }
                    n++;
                }
                catch (Exception)
                {
                }
            }
            return n;
        }

        public static int GrowMaxVitals(List<object> targets, int delta)
        {
            if (targets == null || delta == 0) return 0;
            if (delta > 0) CaptureStatSnapshot(targets);
            int n = 0;
            foreach (object e in targets)
            {
                try
                {
                    if (_appendStat != null)
                    {
                        _appendStat.Invoke(null, new object[] { e, "HP", delta });
                        _appendStat.Invoke(null, new object[] { e, "FOC", delta });
                    }
                    else
                    {
                        _setStat.Invoke(null, new object[] { e, "HP", delta });
                        _setStat.Invoke(null, new object[] { e, "FOC", delta });
                    }
                    _setToMaxHealth.Invoke(null, new object[] { e });
                    _setToMaxFocus.Invoke(null, new object[] { e });
                    n++;
                }
                catch (Exception)
                {
                }
            }
            return n;
        }

        public static int UndoStats(out string msg)
        {
            if (_snapEntities.Count == 0)
            {
                msg = "没有可撤销的属性加成记录。";
                return 0;
            }
            if (CurrentRun() != _snapRun)
            {
                InvalidateStatSnapshot();
                msg = "存档已切换，旧的属性快照已丢弃。";
                return 0;
            }
            // 等级变化会改写 BaseStatModifiers；此时整表恢复旧快照会连升级带来的属性一起抹掉。
            // 发现任何快照角色的当前等级与记录时不同，就放弃撤销并丢弃快照，保证不改坏数据。
            for (int i = 0; i < _snapEntities.Count; i++)
            {
                try
                {
                    int now = Convert.ToInt32(_getLevel.Invoke(null, new object[] { _snapEntities[i] }));
                    if (i < _snapLevels.Count && _snapLevels[i] >= 0 && now != _snapLevels[i])
                    {
                        InvalidateStatSnapshot();
                        msg = "角色等级已变化，旧属性快照已失效并清除（属性未改动）。";
                        return 0;
                    }
                }
                catch (Exception) { }
            }
            int n = 0;
            for (int i = 0; i < _snapEntities.Count; i++)
            {
                object e = _snapEntities[i];
                try
                {
                    object cc = Component(e, _charCompType);
                    if (cc == null || _baseModsField == null) continue;
                    IDictionary d = _baseModsField.GetValue(cc) as IDictionary;
                    if (d == null) continue;
                    d.Clear();
                    Dictionary<string, int> saved = _snapStats[i];
                    foreach (KeyValuePair<string, int> kv in saved) d[kv.Key] = kv.Value;
                    try
                    {
                        if (GetHealth(e) > GetMaxHealth(e)) _setToMaxHealth.Invoke(null, new object[] { e });
                    }
                    catch (Exception) { }
                    try
                    {
                        if (GetFocus(e) > GetMaxFocus(e)) _setToMaxFocus.Invoke(null, new object[] { e });
                    }
                    catch (Exception) { }
                    n++;
                }
                catch (Exception) { }
            }
            InvalidateStatSnapshot();
            msg = n > 0 ? "已恢复 " + n + " 名角色到上次属性加成前的状态。" : "撤销失败：未能读取属性快照。";
            return n;
        }

        public static object GetGameRandom()
        {
            if (!Init()) return null;
            object dir = GetCurrentDirector();
            if (dir == null) return null;
            try
            {
                FieldInfo f = FindField(dir.GetType(), "_gameRandom");
                if (f == null) return null;
                return f.GetValue(dir);
            }
            catch (Exception) { return null; }
        }

        private static object GetRouter()
        {
            if (!Init()) return null;
            try { return UnityEngine.Object.FindObjectOfType(_routerType); }
            catch (Exception) { return null; }
        }

        public static object GetCurrentDirector()
        {
            object router = GetRouter();
            if (router == null) return null;
            try { return _currentDirectorField.GetValue(router); }
            catch (Exception) { return null; }
        }

        private static void BindItemMeta()
        {
            if (_itemMetaBound) return;
            try
            {
                Type cfgType = _thingCfgType ?? FindType("ThingConfig");
                if (cfgType != null)
                {
                    _thingEquipField = cfgType.GetField("Equippable", AllFlags);
                    _thingConsumableField = cfgType.GetField("ConsumableType", AllFlags);
                    _thingHiddenField = cfgType.GetField("Hidden", AllFlags);
                }
                Type equipType = FindType("Equippable");
                if (equipType != null) _equipSlotsField = equipType.GetField("Slots", AllFlags);
                Type statsEnum = FindType("eCharacterStats");
                if (statsEnum != null && statsEnum.IsEnum)
                {
                    foreach (string n in Enum.GetNames(statsEnum)) _statPseudoNames.Add(n);
                }
                Type invType = _invHelperType ?? FindType("InventoryHelper");
                if (_getItemType == null && invType != null)
                {
                    _getItemType = FindExactMethod(invType, "GetItemType", new Type[] { typeof(string) });
                }
                if (_getThingIconTexture == null)
                {
                    Type uiType = FindType("UIHelper");
                    if (uiType != null)
                    {
                        _getThingIconTexture = FindMethod(uiType, "GetThingIconTexture", new Type[] { typeof(string), typeof(bool) });
                    }
                }
                EnsureLang();
                if (_thingEquipField != null && _equipSlotsField != null) _itemMetaBound = true;
            }
            catch (Exception) { }
        }

        public static bool IsPartyManagementActive()
        {
            if (!Init()) return false;
            object dir = GetCurrentDirector();
            return dir != null && _partyMgmtType != null && _partyMgmtType.IsInstanceOfType(dir);
        }

        public static int GetLoadoutPoints(object e)
        {
            if (!Init() || _getLoadoutPoints == null) return -99999;
            try
            {
                object dir = GetCurrentDirector();
                if (dir == null || _partyMgmtType == null || !_partyMgmtType.IsInstanceOfType(dir)) return -99999;
                return Convert.ToInt32(_getLoadoutPoints.Invoke(dir, new object[] { e }));
            }
            catch (Exception) { return -99999; }
        }

        private static int GetCharStatInt(object e, string statName)
        {
            if (_getCharStat != null)
            {
                try { return Convert.ToInt32(_getCharStat.Invoke(null, new object[] { e, statName, false })); }
                catch (Exception) { }
            }
            try
            {
                object cc = Component(e, _charCompType);
                if (cc != null && _baseModsField != null)
                {
                    IDictionary d = _baseModsField.GetValue(cc) as IDictionary;
                    if (d != null && d.Contains(statName)) return Convert.ToInt32(d[statName]);
                }
            }
            catch (Exception) { }
            return 0;
        }

        public static int AddLoadoutPoints(List<object> targets, int delta, Func<bool> beforeWrite, out string msg)
        {
            msg = "";
            if (targets == null || targets.Count == 0) { msg = "没有可修改装备点的角色。"; return 0; }
            int changed = 0;
            int errors = 0;
            long totalActual = 0;
            bool backedUp = false;
            string firstErr = "";
            if (delta == 0) { msg = "装备点增量不能为 0。"; return 0; }
            foreach (object e in targets)
            {
                try
                {
                    int cur = GetCharStatInt(e, "LOP");
                    int next = (int)Math.Max(0L, Math.Min(int.MaxValue, (long)cur + delta));
                    int apply = next - cur;
                    if (apply != 0)
                    {
                        if (!backedUp)
                        {
                            if (!beforeWrite()) { msg = "备份失败，未修改装备点。"; return -1; }
                            backedUp = true;
                        }
                        if (_appendStat != null) _appendStat.Invoke(null, new object[] { e, "LOP", apply });
                        else _setStat.Invoke(null, new object[] { e, "LOP", next });
                        totalActual += apply;
                        changed++;
                    }
                }
                catch (Exception ex)
                {
                    errors++;
                    if (firstErr.Length == 0) firstErr = Msg(ex);
                }
            }
            if (changed == 0 && errors == 0) msg = "装备点未变化（当前已是下限 0，或增量为 0）。";
            else
            {
                msg = "已为 " + changed + " 名选中角色修改装备点（合计 " + (totalActual >= 0 ? "+" : "") + totalActual + "）。";
                if (errors > 0) msg += "（" + errors + " 名失败：" + firstErr + "）";
            }
            return changed;
        }

        public static int LevelUpParty(List<object> targets, bool toCap, int targetLevel, out string msg)
        {
            if (targets == null || targets.Count == 0) { msg = "没有可升级的目标角色。"; return 0; }
            int changed = 0;
            int errors = 0;
            string firstErr = "";
            foreach (object e in targets)
            {
                try
                {
                    int cur = Convert.ToInt32(_getLevel.Invoke(null, new object[] { e }));
                    int cap = Convert.ToInt32(_getLevelCap.Invoke(null, new object[] { e }));
                    int target;
                    if (toCap) target = cap;
                    else if (targetLevel > 0) target = Math.Min(cap, targetLevel);
                    else target = Math.Min(cap, cur + 1);
                    if (target <= cur) continue;
                    int before = cur;
                    int guard = 0;
                    while (cur < target && guard++ < 64)
                    {
                        try
                        {
                            int need = Convert.ToInt32(_getXpToNext.Invoke(null, new object[] { e }));
                            if (need <= 0) { errors++; if (firstErr.Length == 0) firstErr = "计算升级所需经验失败"; break; }
                            object results = Activator.CreateInstance(_xpResultListType);
                            _entityGainXP.Invoke(null, new object[] { e, need, false, results, true });
                            int next = Convert.ToInt32(_getLevel.Invoke(null, new object[] { e }));
                            if (next <= cur) { errors++; if (firstErr.Length == 0) firstErr = "经验已发放但等级未提升"; break; }
                            cur = next;
                        }
                        catch (Exception ex)
                        {
                            errors++;
                            if (firstErr.Length == 0) firstErr = Msg(ex);
                            break;
                        }
                    }
                    try
                    {
                        _setToMaxHealth.Invoke(null, new object[] { e });
                        _setToMaxFocus.Invoke(null, new object[] { e });
                    }
                    catch (Exception) { }
                    if (cur > before) changed++;
                }
                catch (Exception ex)
                {
                    errors++;
                    if (firstErr.Length == 0) firstErr = Msg(ex);
                }
            }
            if (changed == 0)
            {
                if (errors > 0) msg = "升级失败: " + firstErr;
                else if (targetLevel > 0 && !toCap) msg = "目标角色已达到目标等级（或等级上限）。";
                else msg = "目标角色都已经在等级上限。";
            }
            else
            {
                // 升级会改写属性修正；清掉升级前的属性撤销快照，避免之后误把升级收益一起回滚。
                InvalidateStatSnapshot();
                msg = "已为 " + changed + " 名选中角色提升等级" + (errors > 0 ? "（部分失败: " + firstErr + "）" : "。");
            }
            return changed;
        }

        public static bool HasItemConfig(string name) { return GetThingConfig(name) != null; }

        public static int GiveItem(List<object> targets, string itemName, int qty)
        {
            int n = 0;
            if (targets == null) return 0;
            foreach (object e in targets)
            {
                try
                {
                    object cc = Component(e, _charCompType);
                    object things = _thingsField.GetValue(cc);
                    int before = CountItem(e, itemName);
                    // 普通物品按参考修改器的做法：随机数为 null、材质升降档填 0，直接创建基础物品。
                    // 武器/防具按配置材质区间并用当前 GameRandom 生成，否则后期处理拿不到随机源会失败。
                    object giveRandom = IsEquipmentName(itemName) ? GetGiveGameRandom() : null;
                    int minTier = 0, maxTier = 0;
                    if (giveRandom != null) GetTierRange(itemName, out minTier, out maxTier);
                    _giveByName.Invoke(null, new object[] { itemName, qty, things, null, minTier, maxTier, giveRandom });
                    if (CountItem(e, itemName) > before) n++;
                }
                catch (Exception)
                {
                }
            }
            return n;
        }

        public static int GiveItemPack(List<object> targets, string[] itemNames, int qtyPerItem)
        {
            int n = 0;
            if (targets == null || itemNames == null) return 0;
            foreach (object e in targets)
            {
                bool ok = true;
                object cc = Component(e, _charCompType);
                object things = null;
                try { things = _thingsField.GetValue(cc); }
                catch (Exception) { ok = false; }
                if (!ok) continue;
                int before = 0;
                foreach (string name in itemNames) before += CountItem(e, name);
                foreach (string name in itemNames)
                {
                    try { _giveByName.Invoke(null, new object[] { name, qtyPerItem, things, null, 0, 0, null }); }
                    catch (Exception) { }
                }
                int after = 0;
                foreach (string name in itemNames) after += CountItem(e, name);
                if (after > before) n++;
            }
            return n;
        }

        public static int TakeItem(List<object> targets, string itemName, int qty)
        {
            int removed = 0;
            if (targets == null || string.IsNullOrEmpty(itemName) || qty < 1) return 0;
            foreach (object e in targets)
            {
                try
                {
                    int before = CountItem(e, itemName);
                    _takeByName.Invoke(null, new object[] { itemName, qty, e });
                    int after = CountItem(e, itemName);
                    if (before > after) removed += before - after;
                }
                catch (Exception)
                {
                }
            }
            return removed;
        }

        private static readonly HashSet<string> _refreshWarnings = new HashSet<string>();
        private static void LogRefreshError(string step, Exception ex)
        {
            if (_refreshWarnings.Add(step)) FTK2CheatPlugin.Warn("配给刷新失败 [" + step + "] " + Msg(ex));
        }

        public static void RefreshUI()
        {
            if (!Init() || _refreshUI == null) return;
            try
            {
                object dir = GetCurrentDirector();
                if (dir != null)
                {
                    try { _refreshUI.Invoke(dir, new object[] { false }); }
                    catch (Exception) { }
                    if (_partyMgmtType != null && _partyMgmtType.IsInstanceOfType(dir) && _pmRefreshAll != null)
                    {
                        try { _pmRefreshAll.Invoke(dir, null); } catch (Exception ex) { LogRefreshError("_pmRefreshAll.Invoke", ex); }
                    }
                    if (_partyMgmtType != null && _partyMgmtType.IsInstanceOfType(dir))
                    {
                        try { RefreshLoadoutView(dir); } catch (Exception ex) { LogRefreshError("RefreshLoadoutView", ex); }
                        try { UpdateLoadoutPointsLabel(dir); } catch (Exception ex) { LogRefreshError("UpdateLoadoutPointsLabel", ex); }
                    }
                }
            }
            catch (Exception) { }
        }

        // 配给（仓库）界面左侧“可用点数”的文本是 _showLoadOutParty 时一次性写入的，
        // 改完 LOP / 无限装备点后不会自己重算；这里在列表重建之后同步更新该 UILabel。
        private static void BindLoadoutLabelUi()
        {
            try
            {
                if (_uiLoadoutRemainingQ != null) return;
                Type cmvh = FindType("CharacterManagementViewHelper");
                if (cmvh != null) _uiLoadoutContainerField = cmvh.GetField("LoadoutPartyContainer", AllFlags);
                Type uq = FindType("UnityEngine.UIElements.UQueryExtensions");
                Type ve = FindType("UnityEngine.UIElements.VisualElement");
                Type te = FindType("UnityEngine.UIElements.TextElement");
                if (te != null) _uiLabelTextProp = te.GetProperty("text", AllFlags);
                if (uq == null || ve == null) return;
                foreach (MethodInfo m in uq.GetMethods(AllFlags))
                {
                    if (m.Name != "Q" || !m.IsGenericMethodDefinition) continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 3 && ps[0].ParameterType == ve && ps[1].ParameterType == typeof(string))
                    {
                        _uiLoadoutRemainingQ = m.MakeGenericMethod(ve);
                        break;
                    }
                }
            }
            catch (Exception) { }
        }

        private static void UpdateLoadoutPointsLabel(object dir)
        {
            if (_uiLoadoutRemainingQ == null || _uiLoadoutContainerField == null || _pmSelectedPartyIndexField == null || _pmUserDataField == null || _userPartyProp == null || _getLoadoutPoints == null) return;
            object container = _uiLoadoutContainerField.GetValue(null);
            if (container == null) return;
            object label = _uiLoadoutRemainingQ.Invoke(null, new object[] { container, "remaining-points-text", null });
            if (label == null) return;
            object user = _pmUserDataField.GetValue(dir);
            if (user == null) return;
            System.Collections.IList party = _userPartyProp.GetValue(user, null) as System.Collections.IList;
            if (party == null) return;
            int idx = Convert.ToInt32(_pmSelectedPartyIndexField.GetValue(dir));
            if (idx < 0 || idx >= party.Count) return;
            int pts = Convert.ToInt32(_getLoadoutPoints.Invoke(dir, new object[] { party[idx] }));
            PropertyInfo textProp = _uiLabelTextProp ?? label.GetType().GetProperty("text", AllFlags);
            if (textProp != null) textProp.SetValue(label, pts.ToString(), null);
        }

        // 配给界面的“可用点数/物品可见性”用的是 _showLoadOutParty 开头缓存的 loadoutPointToSpend；
        // 在配给界面里改完 LOP 或切换“无限装备点”后，重新走一次游戏的 _showLoadOutParty 让列表按新点数重建。
        private static void RefreshLoadoutView(object dir)
        {
            if (_pmShowLoadOutParty == null || _pmInLoadoutField == null || _pmSelectedPartyIndexField == null || _pmUserDataField == null || _userPartyProp == null) return;
            object inLoad = _pmInLoadoutField.GetValue(dir);
            if (!(inLoad is bool) || !(bool)inLoad) return;
            object user = _pmUserDataField.GetValue(dir);
            if (user == null) return;
            System.Collections.IList party = _userPartyProp.GetValue(user, null) as System.Collections.IList;
            if (party == null) return;
            int idx = Convert.ToInt32(_pmSelectedPartyIndexField.GetValue(dir));
            if (idx < 0 || idx >= party.Count) return;
            _pmShowLoadOutParty.Invoke(dir, new object[] { party[idx], -1, false });
        }

        private static string Msg(Exception e)
        {
            TargetInvocationException tie = e as TargetInvocationException;
            if (tie != null && tie.InnerException != null) return tie.InnerException.Message;
            return e.Message;
        }

    }
}
