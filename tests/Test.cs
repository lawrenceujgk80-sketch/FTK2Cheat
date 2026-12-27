using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;
using FTK2Cheat;
class FixtureLang {
    public static string CURRENT_LANG="zh-cn";
    public static Dictionary<string,string> __translations=new Dictionary<string,string>();
    public static string __t(string n,object a, object b, object c, object d, object e, object f, bool lower) {
        string s; return __translations.TryGetValue(n,out s) ? s : n;
    }
}
class Test {
    static string[] dirs;
    static int Main(string[] args) {
        dirs=args;
        AppDomain.CurrentDomain.AssemblyResolve += delegate(object sender, ResolveEventArgs ev) {
            string file = new AssemblyName(ev.Name).Name+".dll";
            foreach(string d in dirs) { string path=Path.Combine(d,file); if(File.Exists(path)) return Assembly.LoadFrom(path); }
            return null;
        };
        try { Run(); return 0; } catch (Exception e) {Console.WriteLine(e); return 1;}
    }
    static void Assert(bool ok,string desc) {if(!ok)throw new Exception(desc); Console.WriteLine("PASS "+desc);}
    static void Bind(string field,object value) {typeof(Game).GetField(field,BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,value);}
    static void SetLang(string name) {
        FixtureLang.CURRENT_LANG=name;
        FixtureLang.__translations=new JavaScriptSerializer(){MaxJsonLength=10000000}.Deserialize<Dictionary<string,string>>(File.ReadAllText(Path.Combine(dirs[3],name+".json")));
    }
    public static Test Configs = new Test();
    public Dictionary<string,object> Things = new Dictionary<string,object>();
    static string[] Catalog() {
        var game = Assembly.LoadFrom(Path.Combine(dirs[1],"FTK2.dll"));
        var lang = game.GetType("Lang",true);
        var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        Assert(lang.GetField("CURRENT_LANG",flags).FieldType==typeof(string)
            && typeof(IDictionary<string,string>).IsAssignableFrom(lang.GetField("__translations",flags).FieldType), "game language fields");
        Bind("_itemEnumType",game.GetType("eItemNames",true));
        Bind("_statPseudoNames",new HashSet<string>(Enum.GetNames(game.GetType("eCharacterStats",true)),StringComparer.OrdinalIgnoreCase));
        Bind("_profileBound",true);
        Bind("_envConfigsField",typeof(Test).GetField("Configs"));
        Bind("_cfgThingsField",typeof(Test).GetField("Things"));
        Assert(Game.AllItemNames().Length==49,"common items before config load");
        foreach(string file in Directory.GetFiles(Path.Combine(dirs[3],"..","Things"),"*.json")){
            var cfg = new JavaScriptSerializer(){MaxJsonLength=10000000}.Deserialize<Dictionary<string,object>>(File.ReadAllText(file));
            foreach(var kv in cfg) Configs.Things[kv.Key]=kv.Value;
        }
        Assert(!Game.HasItemConfig("LANTERN_GRAVEDIGGER") && Game.HasItemConfig("LANTERN_GRAVEDIGGER_00"),"lantern config boundary");
        return Game.AllItemNames();
    }
    public static int Get(object e,string stat,bool ignored) {return ((int[])e)[0];}
    public static void Append(object e,string stat,int delta) {((int[])e)[0]+=delta;}
    public class Bag {
        public Dictionary<Type,object> Components=new Dictionary<Type,object>();
        public List<Thing> Items=new List<Thing>();
        public Bag(){Components[typeof(Bag)]=this;}
    }
    public class Thing {public string Name; public int Stack {get;set;}}
    static bool wrong;
    public static void Give(string key,int qty,List<Thing> things,object unused,int a,int b,object c) {
        things.Add(new Thing{Name=wrong?"OTHER":key,Stack=qty});
    }
    static void Run() {
        Game.Ready=true;
        Bind("_currentLangField",typeof(FixtureLang).GetField("CURRENT_LANG"));
        Bind("_translationField",typeof(FixtureLang).GetField("__translations"));
        Bind("_langTranslate",typeof(FixtureLang).GetMethod("__t"));
        string[] names=Catalog();
        Game.PrepareItemLabels(names);
        SetLang("zh-cn");
        Game.PrepareItemLabels(names);
        Assert(names.Length==1855,"catalog size");
        var missing = new List<string>();
        var rendered = new List<string>();
        var all = new List<string>();
        int kept=0;
        foreach(string n in names) {
            string s=Game.ItemDisplayName(n), label=Game.ItemButtonName(n);
            string orig;
            FixtureLang.__translations.TryGetValue(n,out orig);
            orig=(orig??"").Replace("\u200B","").Replace("\u200C","").Replace("\u200D","").Replace("\u2060","").Replace("\uFEFF","").Replace("\u00AD","").Trim();
            if(String.IsNullOrEmpty(orig)||orig==n||orig=="N/A"||orig=="不适用"||orig=="？？？？？") missing.Add(n+"\t"+orig+"\t"+s+"\t"+label);
            else if(orig==s) kept++;
            else throw new Exception("changed original: "+n+" / "+orig+" / "+s);
            if(String.IsNullOrWhiteSpace(s)||s==n||s=="不适用"||s=="N/A"||!s.Any(x=>x>=0x4e00&&x<=0x9fff)) throw new Exception("missing: "+n+" "+s);
            all.Add(n+"\t"+s+"\t"+label); rendered.Add(label);
        }
        File.WriteAllLines(Path.Combine(dirs[0],"missing.tsv"),missing,Encoding.UTF8);
        File.WriteAllLines(Path.Combine(dirs[0],"labels.tsv"),all,Encoding.UTF8);
        Assert(missing.Count==233&&kept==1622,"233 fallbacks / 1622 unmodified");
        foreach(var g in rendered.GroupBy(x=>x).Where(g=>g.Count()>1))Console.WriteLine("Duplicate "+g.Key);
        Assert(rendered.Distinct().Count()==1855,"unique simplified Chinese buttons");
        Assert(Game.ItemButtonName("BOW_BONE_LIGHT_00")=="骨弓 _00" && Game.ItemButtonName("BOW_BONE_LIGHT_03")=="骨弓 _03","bone bow variants");
        Assert(Game.ItemLabel("DEED_MERCENARY_01")=="佣兵契约 [DEED_MERCENARY_01]"&&Game.ItemDisplayName("MISC_WHEELPIECE_01")=="死亡之轮楔子","generic dynamic names");
        Assert(Game.ItemDisplayName("AXE_BISONTAUR_KINGSMAZE_01").Contains("牛头怪")&&Game.ItemButtonName("LANTERN_GRAVEDIGGER_03")=="灵魂灯笼 _03","axe and lantern");
        SetLang("en");
        Assert(Game.ItemLabel("BOW_BONE_LIGHT_00").StartsWith("Bone Bow"),"log language refresh");
        Game.PrepareItemLabels(names);
        Assert(Game.ItemButtonName("BOW_BONE_LIGHT_01")=="Bone Bow _01"&&!Game.ItemDisplayName("AXE_BISONTAUR_KINGSMAZE_01").Contains("牛头怪"),"English catalog");
        SetLang("zh-cn");Game.PrepareItemLabels(names);
        Assert(rendered.SequenceEqual(names.Select(Game.ItemButtonName)),"language round trip");
        Bind("_getCharStat",typeof(Test).GetMethod("Get"));
        Bind("_appendStat",typeof(Test).GetMethod("Append"));
        int saves=0; string msg;
        int[] a={0},b={3},c={5};
        var party=new List<object>{a};
        Func<bool> save=delegate {saves++;return true;};
        Assert(Game.AddLoadoutPoints(party,-1,save,out msg)==0&&saves==0&&a[0]==0,"no backup at zero");
        party.Add(b);party.Add(c);
        Assert(Game.AddLoadoutPoints(party,0,save,out msg)==0&&saves==0,"no backup for zero delta");
        Assert(Game.AddLoadoutPoints(party,-4,delegate{saves++;return false;},out msg)==-1&&saves==1&&b[0]==3&&c[0]==5,"failed backup stops all writes");
        saves=0;
        Assert(Game.AddLoadoutPoints(party,-4,save,out msg)==2&&saves==1&&a[0]==0&&b[0]==0&&c[0]==1,"clamp mixed selection with one backup");
        Assert(Game.AddLoadoutPoints(party,10,save,out msg)==3&&saves==2&&a[0]==10&&c[0]==11,"add across party");
        Bind("_componentsField",typeof(Bag).GetField("Components"));Bind("_charCompType",typeof(Bag));Bind("_thingsField",typeof(Bag).GetField("Items"));
        Bind("_thingConfigField",typeof(Thing).GetField("Name"));Bind("_thingStackProp",typeof(Thing).GetProperty("Stack"));Bind("_giveByName",typeof(Test).GetMethod("Give"));
        var bag=new List<object>{new Bag()};
        wrong=true;
        Assert(Game.GiveItem(bag,"HERB_TEST",2)==0,"unrelated stack not counted");
        wrong=false;
        Assert(Game.GiveItem(bag,"HERB_TEST",2)==1&&Game.CountItem(bag[0],"HERB_TEST")==2,"target stack counted");
        CheckAbilities();
    }
    class Record {
        public List<string> Tags {get;set;}
        public List<string> Passives {get;set;}
        public string Expansion {get;set;}
        public Equip Equippable {get;set;}
    }
    class Equip {public List<string> Passives {get;set;} public Dictionary<string,int> Stats {get;set;}}
    static Dictionary<string,Record> Data(string name) {
        var parser=new JavaScriptSerializer(){MaxJsonLength=30000000};
        return parser.Deserialize<Dictionary<string,Record>>(File.ReadAllText(Path.Combine(dirs[3],"..",name+".json")));
    }
    static object[] Patch(string name,params object[] args) {
        typeof(Game).GetMethod(name, BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,args);
        return args;
    }
    static void CheckAbilities() {
        var cfg = new global::Configs();
        cfg.Things=new SerializedSortedDictionary<string,ThingConfig>();
        cfg.Characters=new SerializedSortedDictionary<string,CharacterConfig>();
        cfg.SkillConfigs=new SerializedSortedDictionary<string,SkillConfig>();
        foreach(var kv in Data("Things/Traits")){
            var eq = new Equippable{Passives=kv.Value.Equippable.Passives,Slots=new eEquipmentSlots[0],Stats=new SerializedSortedDictionary<string,int>()};
            foreach(var pair in kv.Value.Equippable.Stats)eq.Stats.Add(pair.Key,pair.Value);
            cfg.Things.Add(kv.Key,new ThingConfig{Class="TRAIT",Equippable=eq,Expansion=(eExpansions)Enum.Parse(typeof(eExpansions),kv.Value.Expansion)});
        }
        foreach(var kv in Data("Characters")){
            cfg.Characters.Add(kv.Key,new CharacterConfig{Tags=kv.Value.Tags,Passives=kv.Value.Passives,Expansion=(eExpansions)Enum.Parse(typeof(eExpansions),kv.Value.Expansion)});
        }
        foreach(var kv in Data("SkillConfigs"))cfg.SkillConfigs.Add(kv.Key,new SkillConfig());
        Env.Configs=cfg;
        Bind("_envConfigsField",typeof(Env).GetField("Configs"));
        Bind("_cfgThingsField",typeof(global::Configs).GetField("Things"));
        var book=Game.Abilities();
        Assert(book!=null&&book.Skills.Count==72&&book.Traits.Count==20&&book.Classes.Count==25,"skill / trait / class counts");
        Assert(book.Talents.Values.Sum(l=>l.Count)==49&&book.Talents["HUNTER"].Count==4,"49 class talents / hunter 4");
        Assert(book.Matches("HERBALIST","团队治疗")&&book.Matches("SKILL_PARTYHEAL","partyheal")&&!book.Matches("HUNTER","团队治疗"),"role and skill search");
        Assert(book.Title("TRAIT_GIFTED")=="天才"&&book.Effects["TRAIT_GIFTED"].Contains("+3")&&book.Effects["TRAIT_TACTICIAN"].Contains("战术专家"),"trait effects from configs");
        Assert(book.Effects.Values.All(v=>!v.Contains("[[")&&!v.Contains("@@")),"clean effects");
        Assert(!Game.CanGrant(book,"TRAIT_PACKRAT")&&!Game.CanGrant(book,"SKILL_FATE")&&Game.CanGrant(book,"SKILL_CALLEDSHOT"),"expansion guard");
        SetLang("en"); Assert(Game.Abilities().Title("HUNTER")=="Hunter","ability language refresh");
        SetLang("zh-cn");
        var a=(Entity)Activator.CreateInstance(typeof(Entity),true); var b=(Entity)Activator.CreateInstance(typeof(Entity),true);
        var ca=new CharacterComponent{ConfigName="HUNTER",Things=new List<global::Thing>(),CustomData=new Dictionary<string,string>{{"keep","ok"}}};
        var cb=new CharacterComponent{ConfigName="HUNTER",Things=new List<global::Thing>()};
        a.Components[typeof(CharacterComponent)]=ca;
        b.Components[typeof(CharacterComponent)]=cb;
        var selected=new List<object>{a};
        int saves=0;
        Func<bool> save=delegate {saves++;return true;};
        string msg; const string skill="SKILL_PARTYHEAL";
        Assert(Game.ChangeAbility(selected,skill,1,save,out msg)==0&&saves==0,"incomplete patches block edits");
        Bind("<SkillHooksReady>k__BackingField",true);
        Assert(Game.ChangeAbility(selected,skill,1,delegate{return false;},out msg)==-1&&ca.CustomData.Count==1,"backup failure blocks ability changes");
        Assert(Game.ChangeAbility(selected,skill,1,save,out msg)==1&&cb.CustomData==null&&saves==1,"selected character only");
        Assert(Game.ChangeAbility(selected,skill,1,save,out msg)==0&&saves==1,"duplicate skill is a no-op");
        Assert((bool)Patch("PassivePostfix",a,skill,false)[2]&&!(bool)Patch("PassivePostfix",b,skill,false)[2],"passive isolation");
        Assert((int)Patch("SkillValuePostfix",a,eSkills.SKILL_PARTYHEAL,0)[2]==1&&(int)Patch("SkillValuePostfix",a,eSkills.SKILL_PARTYHEAL,3)[2]==3,"grant skill and retain higher level");
        var list=new List<string>{"SKILL_CALLEDSHOT"};
        Patch("SkillsPostfix",a,list);Patch("SkillsPostfix",a,list);
        Assert(list.Count==2&&list.Contains(skill),"skill list without duplicates");
        Assert(Game.ChangeAbility(selected,skill,0,save,out msg)==1&&ca.CustomData.Count==1&&ca.CustomData["keep"]=="ok","reset without touching game data");
        Assert(Game.ChangeAbility(selected,"SKILL_CALLEDSHOT",-1,save,out msg)==1&&!(bool)Patch("PassivePostfix",a,"SKILL_CALLEDSHOT",true)[2],"disable innate skill");
        Patch("SkillsPostfix",a,list);
        Assert(!list.Contains("SKILL_CALLEDSHOT")&&(int)Patch("SkillValuePostfix",a,eSkills.SKILL_CALLEDSHOT,2)[2]==0,"suppression in skill list and level");
        Assert(Game.ChangeAbility(selected,"SKILL_CALLEDSHOT",0,save,out msg)==1&&(bool)Patch("PassivePostfix",a,"SKILL_CALLEDSHOT",true)[2],"restore innate skill");
        Assert(Game.ChangeAbility(selected,"TRAIT_PACKRAT",1,save,out msg)==0&&ca.Things.Count==0,"block developer trait");
        Assert(Game.ChangeAbility(selected,"TRAIT_GIFTED",1,save,out msg)==1&&ca.Things.Count==1&&cb.Things.Count==0,"native grant trait: "+msg);
        Assert(Game.ChangeAbility(selected,"TRAIT_GIFTED",1,save,out msg)==0&&ca.Things.Count==1,"trait duplicate check");
        selected.Add(b);
        Assert(Game.ChangeAbility(selected,"TRAIT_TACTICIAN",1,save,out msg)==2&&ca.Things.Count==2&&cb.Things.Count==1,"multi-select trait");
        Assert(Game.ChangeAbility(selected,"TRAIT_GIFTED",-1,save,out msg)==1&&ca.Things.Single().ConfigName=="TRAIT_TACTICIAN"&&cb.Things.Count==1,"targeted native trait removal: "+msg);
    }
}
