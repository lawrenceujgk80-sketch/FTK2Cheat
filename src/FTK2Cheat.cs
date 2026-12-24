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
    [BepInPlugin(GUID, "吾王2·小汐修改器", "0.8.0")]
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
        private static Rect _panelRect = new Rect(1160f, 24f, 720f, 760f);
        private static Texture2D _windowBg;
        private static int _tab = 0;
        private static Vector2 _scroll;
        private static readonly string[] TabNames = new string[] { "角色", "物品", "属性", "存档", "档案" };
        private static string _status = "就绪。先在游戏里进入一局冒险。";
        private static bool _stylesReady;
        private static Font _font;
        private static GUIStyle _windowStyle, _titleStyle, _labelStyle, _smallStyle, _buttonStyle, _textFieldStyle, _toggleStyle;
        private static GUIStyle _subButtonStyle, _subOnStyle, _subLabelStyle;
        private static Texture2D _subOnBg;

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
                int qty = ParseQty(_itemQty, 1);
                if (!EnsureAutoBackup()) return;
                int n = Game.GiveItem(targets, name, qty);
                string label = Game.ItemLabel(name);
                if (n == 0) { Notify("发放失败：物品配置名可能无效，或目标背包无法接收。"); return; }
                Game.RefreshUI();
                Notify("已给 " + n + " 名选中角色各发放 " + label + " x" + qty + "。");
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
                if (!EnsureAutoBackup()) return;
                string msg;
                int changed = Game.AddLoadoutPoints(targets, delta, out msg);
                if (changed > 0) Game.RefreshUI();
                Notify(msg);
            }
            catch (Exception e) { Fail("修改装备点", e); }
        }

        private static void ToggleUnlimitedLoadout()
        {
            _unlimitedLoadout = !_unlimitedLoadout;
            Game.RefreshUI();
            Notify(_unlimitedLoadout ? "无限装备点: 开（配给界面可用点数按至少 999 计算）" : "无限装备点: 关");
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

        private static void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;
            try
            {
                _font = Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "SimHei", "Microsoft JhengHei", "Arial" }, 14);
            }
            catch (Exception)
            {
                _font = null;
            }
            _windowStyle = new GUIStyle(GUI.skin.window);
            if (_windowBg == null)
            {
                _windowBg = new Texture2D(1, 1);
                _windowBg.SetPixel(0, 0, new Color(0.06f, 0.075f, 0.10f, 0.96f));
                _windowBg.Apply();
            }
            _windowStyle.normal.background = _windowBg;
            _windowStyle.onNormal.background = _windowBg;
            _titleStyle = new GUIStyle(GUI.skin.label);
            _labelStyle = new GUIStyle(GUI.skin.label);
            _smallStyle = new GUIStyle(GUI.skin.label);
            _buttonStyle = new GUIStyle(GUI.skin.button);
            _textFieldStyle = new GUIStyle(GUI.skin.textField);
            _toggleStyle = new GUIStyle(GUI.skin.toggle);
            _subButtonStyle = new GUIStyle(GUI.skin.button);
            _subOnStyle = new GUIStyle(GUI.skin.button);
            _subLabelStyle = new GUIStyle(GUI.skin.label);
            if (_subOnBg == null)
            {
                _subOnBg = new Texture2D(1, 1);
                _subOnBg.SetPixel(0, 0, new Color(0.42f, 0.33f, 0.13f, 0.96f));
                _subOnBg.Apply();
            }
            _subOnStyle.normal.background = _subOnBg;
            _subOnStyle.hover.background = _subOnBg;
            _subOnStyle.active.background = _subOnBg;
            _subOnStyle.focused.background = _subOnBg;
            _subOnStyle.onNormal.background = _subOnBg;
            _titleStyle.fontSize = 18;
            _titleStyle.fontStyle = FontStyle.Bold;
            _titleStyle.wordWrap = false;
            _labelStyle.fontSize = 14;
            _labelStyle.wordWrap = true;
            _smallStyle.fontSize = 12;
            _smallStyle.wordWrap = true;
            _buttonStyle.fontSize = 14;
            _buttonStyle.wordWrap = false;
            _textFieldStyle.fontSize = 14;
            _toggleStyle.fontSize = 13;
            _toggleStyle.wordWrap = false;
            _subButtonStyle.fontSize = 12;
            _subButtonStyle.wordWrap = false;
            _subLabelStyle.fontSize = 13;
            _subLabelStyle.alignment = TextAnchor.MiddleLeft;
            _subLabelStyle.wordWrap = false;
            _subLabelStyle.clipping = TextClipping.Clip;
            _subLabelStyle.normal.textColor = Color.white;
            if (_font != null)
            {
                _windowStyle.font = _font;
                _titleStyle.font = _font;
                _labelStyle.font = _font;
                _smallStyle.font = _font;
                _buttonStyle.font = _font;
                _textFieldStyle.font = _font;
                _toggleStyle.font = _font;
                _subButtonStyle.font = _font;
                _subOnStyle.font = _font;
                _subLabelStyle.font = _font;
            }
        }

        private static void DrawPanel()
        {
            if (!_showPanel) return;
            EnsureStyles();
            _panelRect = GUILayout.Window(0x46544B32, _panelRect, DrawWindow, GUIContent.none, _windowStyle);
        }

        private static void DrawWindow(int id)
        {
            GUILayout.Label("吾王2 · 小汐修改器 v0.8", _titleStyle);
            GUILayout.Label("F10 面板 | F2 金币 | F3 回满 | F4 全属性 | F5 升级 | F6 当前物品 | F7 常用道具包 | F8 无敌 | F11 秒杀", _smallStyle);
            List<object> party = Game.GetParty();
            SyncSelection(party);
            int selCount = 0;
            for (int i = 0; i < _selected.Count; i++) if (_selected[i]) selCount++;
            GUILayout.Label(Game.Summary() + "  ·  已选 " + selCount + "/" + party.Count + " 人", _labelStyle);
            if (!_patched && Game.AddHealthCoreMethod != null)
            {
                GUILayout.Label("伤害补丁尚未挂上：" + Game.LastError, _smallStyle);
            }
            GUILayout.Space(2f);

            if (party.Count > 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("操作目标（只影响勾选的角色）：", _smallStyle);
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                for (int i = 0; i < party.Count; i++)
                {
                    string label = (i + 1) + "." + Game.CharacterShortName(party[i]);
                    bool nv = GUILayout.Toggle(_selected[i], label, _toggleStyle, GUILayout.Width(168f));
                    if (nv != _selected[i]) _selected[i] = nv;
                }
                GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("全选", _buttonStyle, GUILayout.Width(60f)))
                {
                    for (int i = 0; i < _selected.Count; i++) _selected[i] = true;
                }
                if (GUILayout.Button("全不选", _buttonStyle, GUILayout.Width(60f)))
                {
                    for (int i = 0; i < _selected.Count; i++) _selected[i] = false;
                }
                GUILayout.Label("按钮/热键只作用于勾选角色；拖动面板顶部可移动位置。", _smallStyle);
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("当前没有可操作角色：进入冒险后这里会列出队伍成员。", _smallStyle);
            }

            GUILayout.BeginHorizontal();
            for (int i = 0; i < TabNames.Length; i++)
            {
                if (GUILayout.Button((_tab == i ? "● " : "") + TabNames[i], _buttonStyle, GUILayout.Height(28f)))
                {
                    if (_tab != i)
                    {
                        _tab = i;
                        _scroll = Vector2.zero;
                        _pendingRestore = "";
                        _pendingDelete = "";
                    }
                }
            }
            GUILayout.EndHorizontal();

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Width(694f), GUILayout.Height(430f));
            switch (_tab)
            {
                case 0: DrawCharacterTab(party); break;
                case 1: DrawItemTab(); break;
                case 2: DrawStatTab(); break;
                case 3: DrawSaveTab(); break;
                default: DrawProfileTab(); break;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(2f);
            GUILayout.Label("状态：" + _status, _labelStyle, GUILayout.MinHeight(36f));
            GUI.DragWindow(new Rect(0f, 0f, _panelRect.width, 26f));
        }

        private static void DrawCharacterTab(List<object> party)
        {
            GUILayout.Label("角色状态（实时）：", _labelStyle);
            if (party.Count == 0)
            {
                GUILayout.Label("未进入冒险或未找到角色。", _smallStyle);
            }
            for (int i = 0; i < party.Count; i++)
            {
                GUILayout.Box(Game.CharacterLine(party[i]), _labelStyle, GUILayout.Width(688f));
            }
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("加金币 +" + _cfgGold.Value + " (F2)", _buttonStyle)) AddGold();
            if (GUILayout.Button("回满/复活 (F3)", _buttonStyle)) HealParty();
            if (GUILayout.Button("行动力 +" + _cfgMove.Value, _buttonStyle)) AddMovement();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("目标等级:", _labelStyle, GUILayout.Width(70f));
            _levelTarget = GUILayout.TextField(_levelTarget, _textFieldStyle, GUILayout.Width(46f));
            if (GUILayout.Button("升到目标等级", _buttonStyle)) LevelUpToTarget();
            if (GUILayout.Button("升 1 级 (F5)", _buttonStyle)) LevelUpParty(false);
            if (GUILayout.Button("升到等级上限", _buttonStyle)) LevelUpParty(true);
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("装备点:", _labelStyle, GUILayout.Width(60f));
            _loadoutDeltaText = GUILayout.TextField(_loadoutDeltaText, _textFieldStyle, GUILayout.Width(46f));
            if (GUILayout.Button("装备点 +", _buttonStyle)) AddLoadoutPoints(1);
            if (GUILayout.Button("装备点 -", _buttonStyle)) AddLoadoutPoints(-1);
            if (GUILayout.Button(_unlimitedLoadout ? "无限装备点：开" : "无限装备点：关", _buttonStyle)) ToggleUnlimitedLoadout();
            GUILayout.EndHorizontal();
            GUILayout.Label("“装备点”写入角色 LOP 属性（仓库/配给准备界面的可用点数，负数不低于 0）；“无限装备点”开启时准备界面可用点数按至少 999 计算。", _smallStyle);
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_godMode ? "无敌：开 (F8)" : "无敌：关 (F8)", _buttonStyle)) ToggleGod();
            if (GUILayout.Button(_oneHit ? "秒杀：开 (F11)" : "秒杀：关 (F11)", _buttonStyle)) ToggleOneHit();
            if (GUILayout.Button("刷新游戏界面", _buttonStyle)) { Game.RefreshUI(); Notify("已请求刷新游戏界面。"); }
            GUILayout.EndHorizontal();
            GUILayout.Label("无敌保护操作目标中 GroupIndex=0 的友方角色；秒杀让 GroupIndex=1 的敌人受到的伤害变为 -99999。", _smallStyle);
            GUILayout.Label("升级走的是游戏原生的“发放当前等级所需经验”流程（逐级发放，不会溢出等级）；升级后会自动回满生命/专注并清空之前的属性撤销记录（升级前的属性加成仍按游戏原生规则生效）。", _smallStyle);
        }

        private static void DrawItemTab()
        {
            string[] all = _itemAllScope ? Game.AllItemNames() : Game.ItemNames();
            string[] common = Game.ItemNames();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button((_itemAllScope ? "" : "● ") + "常用表(" + common.Length + ")", _buttonStyle, GUILayout.Width(130f))) { _itemAllScope = false; _itemPage = 0; }
            if (GUILayout.Button((_itemAllScope ? "● " : "") + "全部物品(" + Game.AllItemNames().Length + ")", _buttonStyle, GUILayout.Width(150f))) { _itemAllScope = true; _itemPage = 0; }
            GUILayout.Label("全部物品 = 游戏物品配置与常用表合并（已隐藏纯属性占位项）。", _smallStyle);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("分类:", _labelStyle, GUILayout.Width(42f));
            int newCat = GUILayout.Toolbar(_itemCategory, ItemCategoryNames, _buttonStyle, GUILayout.Height(24f));
            if (newCat != _itemCategory)
            {
                _itemCategory = newCat;
                _itemCategoryLast = newCat;
                _itemSub = 0;
                _itemSubLast = 0;
                _itemPage = 0;
            }
            GUILayout.EndHorizontal();
            ItemSubGroup[] subGroups = GetSubGroups(_itemCategory);
            if (subGroups != null && Game.HasItemTypeLookup) DrawItemSubcategories(subGroups);
            GUILayout.BeginHorizontal();
            GUILayout.Label("搜索:", _labelStyle, GUILayout.Width(42f));
            _itemSearch = GUILayout.TextField(_itemSearch ?? "", _textFieldStyle, GUILayout.Width(220f));
            if (GUILayout.Button("清空搜索", _buttonStyle, GUILayout.Width(80f))) _itemSearch = "";
            GUILayout.Label("（中文名或英文代码均可）", _smallStyle);
            GUILayout.EndHorizontal();
            string subText = subGroups != null ? (" / " + SubGroupLabel(subGroups, _itemSub)) : "";
            GUILayout.Label("当前: " + Game.ItemLabel(_itemName ?? ""), _labelStyle);
            GUILayout.Label("来源: " + (_itemAllScope ? "全部物品" : "常用表（eItemNames）") + "    分类: " + ItemCategoryNames[_itemCategory] + subText, _smallStyle);

            string search = (_itemSearch ?? "").Trim();
            if (search != _itemSearchLast || _itemAllScope != _itemScopeLast || _itemCategory != _itemCategoryLast || _itemSub != _itemSubLast)
            {
                _itemSearchLast = search;
                _itemScopeLast = _itemAllScope;
                _itemCategoryLast = _itemCategory;
                _itemSubLast = _itemSub;
                _itemPage = 0;
            }
            if (subGroups != null && (_itemSub < 0 || _itemSub >= subGroups.Length)) _itemSub = 0;
            bool useSub = subGroups != null && _itemSub > 0 && Game.HasItemTypeLookup;
            List<string> filtered = new List<string>();
            for (int i = 0; i < all.Length; i++)
            {
                if (_itemCategory > 0 && Game.ItemCategory(all[i]) != _itemCategory) continue;
                if (useSub && !SubGroupMatches(subGroups, _itemSub, Game.GetItemType(all[i]))) continue;
                if (search.Length > 0)
                {
                    bool hit = all[i].IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) hit = Game.ItemDisplayName(all[i]).IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) continue;
                }
                filtered.Add(all[i]);
            }
            const int pageSize = 30;
            int pages = Math.Max(1, (filtered.Count + pageSize - 1) / pageSize);
            if (_itemPage < 0) _itemPage = 0;
            if (_itemPage >= pages) _itemPage = pages - 1;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("上一页", _buttonStyle, GUILayout.Width(70f)) && _itemPage > 0) _itemPage--;
            GUILayout.Label("第 " + (_itemPage + 1) + " / " + pages + " 页（匹配 " + filtered.Count + " 项）", _labelStyle, GUILayout.Width(190f));
            if (GUILayout.Button("下一页", _buttonStyle, GUILayout.Width(70f)) && _itemPage < pages - 1) _itemPage++;
            GUILayout.Label("每页 " + pageSize + " 项；装备按配置材质区间发放。", _smallStyle);
            GUILayout.EndHorizontal();
            if (filtered.Count == 0) GUILayout.Label("没有匹配的物品。", _smallStyle);
            int pageStart = _itemPage * pageSize;
            int pageEnd = Math.Min(filtered.Count, pageStart + pageSize);
            for (int row = pageStart; row < pageEnd; row += 3)
            {
                GUILayout.BeginHorizontal();
                for (int col = 0; col < 3; col++)
                {
                    int idx = row + col;
                    if (idx >= pageEnd) continue;
                    string n = filtered[idx];
                    string label = (n == _itemName ? "▶ " : "") + Game.ItemDisplayName(n);
                    if (GUILayout.Button(label, _buttonStyle, GUILayout.Width(224f))) _itemName = n;
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("数量:", _labelStyle, GUILayout.Width(42f));
            _itemQty = GUILayout.TextField(_itemQty, _textFieldStyle, GUILayout.Width(60f));
            if (GUILayout.Button("给选中角色发放 (F6)", _buttonStyle)) GiveItem();
            if (GUILayout.Button("从选中角色移除", _buttonStyle)) RemoveItem();
            GUILayout.EndHorizontal();

            List<object> party = Game.GetParty();
            SyncSelection(party);
            string counts = "";
            for (int i = 0; i < party.Count; i++)
            {
                if (!_selected[i]) continue;
                if (counts.Length > 0) counts += "   ";
                counts += Game.CharacterShortName(party[i]) + "=" + Game.CountItem(party[i], _itemName ?? "");
            }
            if (counts.Length == 0) GUILayout.Label("选中角色后，这里会显示当前物品在他们背包里的数量。", _smallStyle);
            else GUILayout.Label("选中角色背包数量：" + counts, _smallStyle);

            GUILayout.Space(4f);
            GUILayout.Label("一键套组（给选中角色，每样 x3）：", _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("常用道具包 (F7)", _buttonStyle)) GivePack(Game.PackItems, "常用道具包");
            if (GUILayout.Button("全部草药", _buttonStyle)) GivePack(Game.HerbPack, "草药包");
            if (GUILayout.Button("卷轴", _buttonStyle)) GivePack(Game.ScrollPack, "卷轴包");
            if (GUILayout.Button("工具", _buttonStyle)) GivePack(Game.ToolPack, "工具包");
            GUILayout.EndHorizontal();
            GUILayout.Label("常用 " + Game.PackItems.Length + " 种；草药 " + Game.HerbPack.Length + " 种；卷轴 " + Game.ScrollPack.Length + " 种；工具 " + Game.ToolPack.Length + " 种。全部物品里的装备按配置材质区间与当前 GameRandom 发放，其余走基础物品；移除物品会调用游戏的 TakeByName。", _smallStyle);
        }

        private static void DrawItemSubcategories(ItemSubGroup[] groups)
        {
            if (groups == null || groups.Length == 0) return;
            if (_itemSub < 0 || _itemSub >= groups.Length) _itemSub = 0;
            int n = groups.Length;
            int perRow = n;
            if (n > 7) perRow = n <= 16 ? (n + 1) / 2 : 7;
            float btnW = (float)Math.Floor((628f - (perRow - 1) * 2f) / perRow);
            if (btnW > 108f) btnW = 108f;
            GUILayout.BeginHorizontal();
            GUILayout.Label("细类:", _labelStyle, GUILayout.Width(42f));
            GUILayout.BeginVertical();
            for (int i = 0; i < n; i++)
            {
                if (i % perRow == 0) GUILayout.BeginHorizontal();
                bool active = (_itemSub == i);
                Rect r = GUILayoutUtility.GetRect(btnW, 32f);
                if (GUI.Button(r, GUIContent.none, active ? _subOnStyle : _subButtonStyle))
                {
                    if (_itemSub != i)
                    {
                        _itemSub = i;
                        _itemPage = 0;
                    }
                }
                Texture2D icon = GetSubGroupIcon(_itemCategory, i);
                float tx = r.x + 4f;
                if (icon != null)
                {
                    GUI.DrawTexture(new Rect(r.x + 5f, r.y + 4f, 24f, 24f), icon, ScaleMode.ScaleToFit, true);
                    tx = r.x + 32f;
                }
                GUI.Label(new Rect(tx, r.y, r.x + r.width - tx - 2f, r.height), groups[i].Label, _subLabelStyle);
                if ((i + 1) % perRow == 0 || i == n - 1) GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private static void DrawStatTab()
        {
            GUILayout.Label("勾选要修改的属性；正数加成前会自动记录快照，可一键撤销。", _labelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("增量:", _labelStyle, GUILayout.Width(42f));
            _statDeltaText = GUILayout.TextField(_statDeltaText ?? "", _textFieldStyle, GUILayout.Width(60f));
            if (GUILayout.Button("全属性 +" + _cfgStat.Value + " (F4)", _buttonStyle)) BuffStats();
            GUILayout.Label("（F4 固定使用配置 StatDelta=" + _cfgStat.Value + "）", _smallStyle);
            GUILayout.EndHorizontal();
            GUILayout.Space(2f);

            for (int row = 0; row < StatKeyArr.Length; row += 3)
            {
                GUILayout.BeginHorizontal();
                for (int col = 0; col < 3; col++)
                {
                    int idx = row + col;
                    if (idx >= StatKeyArr.Length) continue;
                    string k = StatKeyArr[idx];
                    bool oldv = _statPick.ContainsKey(k) ? _statPick[k] : true;
                    bool nv = GUILayout.Toggle(oldv, StatLabelArr[idx], _toggleStyle, GUILayout.Width(224f));
                    if (nv != oldv) _statPick[k] = nv;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("所选属性 +增量", _buttonStyle)) BuffPicked(false);
            if (GUILayout.Button("所选属性 -增量", _buttonStyle)) BuffPicked(true);
            if (GUILayout.Button("生命/专注上限 +增量 并回满", _buttonStyle)) GrowMaxVitals();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("撤销上次属性加成", _buttonStyle)) UndoStats();
            if (GUILayout.Button("刷新游戏界面", _buttonStyle)) { Game.RefreshUI(); Notify("已请求刷新游戏界面。"); }
            GUILayout.EndHorizontal();
            GUILayout.Label("负增量直接扣属性，不记录快照；“上限 +增量并回满”会提高 HP（生命上限）并把 FOC（专注上限，游戏封顶 9）补满，再回满当前生命/专注。撤销会恢复上次正数加成前的 BaseStatModifiers 快照。", _smallStyle);
        }

        private static void DrawSaveTab()
        {
            GUILayout.Label("存档目录: " + SaveDir, _smallStyle);
            GUILayout.Label("备份目录: " + BackupRootDir, _smallStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("立即备份存档", _buttonStyle)) ManualBackup();
            GUILayout.Label(_autoBackupDone ? "本次会话已完成首次修改前自动备份。" : "首次修改角色数据前会自动备份一次。", _smallStyle);
            GUILayout.EndHorizontal();
            if (_lastBackup.Length > 0) GUILayout.Label("最近备份: " + _lastBackup, _smallStyle);
            GUILayout.Space(4f);
            GUILayout.Label("已有备份（恢复会覆盖 User.ftk2 与 GameRuns；恢复前会自动再做一次 pre_restore 备份）：", _labelStyle);
            string[] backups = GetBackups();
            if (backups.Length == 0) GUILayout.Label("还没有备份。", _smallStyle);
            for (int i = 0; i < backups.Length; i++)
            {
                string dir = backups[i];
                string name = Path.GetFileName(dir);
                bool pending = _pendingRestore == dir;
                bool pendingDel = _pendingDelete == dir;
                GUILayout.BeginHorizontal();
                GUILayout.Label(name, _labelStyle, GUILayout.Width(310f));
                if (GUILayout.Button(pending ? "确认恢复（覆盖）" : "恢复此备份", _buttonStyle, GUILayout.Width(170f)))
                {
                    StageOrConfirmRestore(dir);
                }
                if (!pending)
                {
                    if (GUILayout.Button(pendingDel ? "确认删除" : "删除", _buttonStyle, GUILayout.Width(80f)))
                    {
                        StageOrConfirmDelete(dir);
                    }
                    if (pendingDel && GUILayout.Button("取消", _buttonStyle, GUILayout.Width(60f)))
                    {
                        _pendingDelete = "";
                        Notify("已取消删除。");
                    }
                }
                else if (GUILayout.Button("取消", _buttonStyle, GUILayout.Width(60f)))
                {
                    _pendingRestore = "";
                    Notify("已取消恢复。");
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("删除备份会连同该目录里的 User.ftk2 与 GameRuns 一起永久移除；删除前会先要求确认。", _smallStyle);
            GUILayout.Label("恢复后请回到主菜单重新读取该存档，或重启游戏；当前已加载的进度仍留在内存里。备份保存在插件目录 BepInEx/plugins/FTK2Cheat/backups。", _smallStyle);
        }

        private static void DrawProfileTab()
        {
            GUILayout.Label("档案与收集（学识档案，保存在 User.ftk2）", _titleStyle);
            if (Time.realtimeSinceStartup >= _profileNextAt)
            {
                _profileText = Game.ProfileSummary();
                _profileNextAt = Time.realtimeSinceStartup + 1.5f;
            }
            GUILayout.Label(_profileText, _labelStyle);
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("解锁全部皮肤", _buttonStyle)) UnlockAllSkins();
            if (GUILayout.Button("解锁全部学识商店", _buttonStyle)) UnlockAllLore();
            if (GUILayout.Button("刷新档案", _buttonStyle)) { _profileNextAt = 0f; Notify("已刷新档案显示。"); }
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("总学识 +", _labelStyle, GUILayout.Width(72f));
            _loreAmountText = GUILayout.TextField(_loreAmountText ?? "", _textFieldStyle, GUILayout.Width(90f));
            if (GUILayout.Button("加学识", _buttonStyle, GUILayout.Width(120f))) AddLore();
            GUILayout.Label("直接加到游戏的总学识（TOTAL_LORE）。", _smallStyle);
            GUILayout.EndHorizontal();
            GUILayout.Space(4f);
            GUILayout.Label("只处理当前档案已启用扩展（含本体）的条目；未安装/未拥有 DLC 的条目由游戏自身锁定，重启后会还原，不纳入统计。解锁皮肤只处理密钥以 SKIN_ 开头的条目；解锁学识商店会逐条按 MaxState 补齐状态并同步已花费学识/购买次数计数。", _smallStyle);
            GUILayout.Label("修改前会先把 User.ftk2 与 GameRuns 自动备份一次；修改后调用游戏自己的 SaveUserAsync 保存档案。回到主菜单或重进学识商店查看结果；若未刷新，请重新读档或重启游戏。", _smallStyle);
            GUILayout.Label("解锁会直接改写档案拥有状态，可能影响成就与收集体验；需要还原时可在“存档”页恢复修改前备份。", _smallStyle);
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
                if (lp > -99999) line += "  装备点 " + lp;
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

        /// <summary>物品显示名：优先游戏当前语言的本地化名称，取不到时回退到配置名。</summary>
        public static string ItemDisplayName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string cached;
            if (_displayNameCache.TryGetValue(name, out cached)) return cached;
            string display = null;
            if (!Init()) return name;
            if (EnsureLang())
            {
                try
                {
                    object r = _langTranslate.Invoke(null, new object[] { name, null, null, null, null, null, null, false });
                    display = CleanDisplayName(r as string);
                }
                catch (Exception) { return name; }
            }
            if (string.IsNullOrEmpty(display)) display = name;
            _displayNameCache[name] = display;
            return display;
        }

        /// <summary>中文名 [CONFIG_NAME]；无翻译时只返回配置名。</summary>
        public static string ItemLabel(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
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

        private static int AllItemsCount(object e)
        {
            try
            {
                object cc = Component(e, _charCompType);
                if (cc == null || _thingsField == null || _thingStackProp == null) return 0;
                IEnumerable list = _thingsField.GetValue(cc) as IEnumerable;
                if (list == null) return 0;
                int total = 0;
                foreach (object t in list)
                {
                    if (t == null) continue;
                    total += Convert.ToInt32(_thingStackProp.GetValue(t, null));
                }
                return total;
            }
            catch (Exception) { return 0; }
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
            if (thingsDict != null) _allItemNamesCache = names.ToArray();
            return names.ToArray();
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

        public static int AddLoadoutPoints(List<object> targets, int delta, out string msg)
        {
            msg = "";
            if (targets == null || targets.Count == 0) { msg = "没有可修改装备点的角色。"; return 0; }
            int changed = 0;
            int errors = 0;
            int totalActual = 0;
            string firstErr = "";
            foreach (object e in targets)
            {
                try
                {
                    int cur = GetCharStatInt(e, "LOP");
                    int next = cur + delta;
                    if (next < 0) next = 0;
                    int apply = next - cur;
                    if (apply != 0)
                    {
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
                    int before = AllItemsCount(e);
                    // 普通物品按参考修改器的做法：随机数为 null、材质升降档填 0，直接创建基础物品。
                    // 武器/防具按配置材质区间并用当前 GameRandom 生成，否则后期处理拿不到随机源会失败。
                    object giveRandom = IsEquipmentName(itemName) ? GetGiveGameRandom() : null;
                    int minTier = 0, maxTier = 0;
                    if (giveRandom != null) GetTierRange(itemName, out minTier, out maxTier);
                    _giveByName.Invoke(null, new object[] { itemName, qty, things, null, minTier, maxTier, giveRandom });
                    if (AllItemsCount(e) > before) n++;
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
                        try { _pmRefreshAll.Invoke(dir, null); }
                        catch (Exception) { }
                    }
                    if (_partyMgmtType != null && _partyMgmtType.IsInstanceOfType(dir))
                    {
                        try { RefreshLoadoutView(dir); } catch (Exception) { }
                        try { UpdateLoadoutPointsLabel(dir); } catch (Exception) { }
                    }
                }
            }
            catch (Exception) { }
        }

        // 配给（仓库）界面左侧“可用点数”的文本是 _showLoadOutParty 时一次性写入的，
        // 改完 LOP / 无限装备点后不会自己重算；这里直接找到该 UILabel 更新文本，避免重走 _showLoadOutParty。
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
