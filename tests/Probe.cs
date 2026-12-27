using System;
using System.Collections.Generic;
using HarmonyLib;
using FTK2Cheat;
class Probe {
    static int Main(){
        try{
            var h = new Harmony("com.xiaoxi.ftk2cheat.offlinetest");
            Game.PatchSkills(h);
            foreach(var m in h.GetPatchedMethods())Console.WriteLine("PATCHED "+m);
            if(!Game.SkillHooksReady)return 2;
            Console.WriteLine("PASS Unity Mono registration");
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
