using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[BepInPlugin("local.rhell.demo.ru","Rhell RU Demo","0.1.0")]
[BepInProcess("Rhell.exe")]
public sealed class RhellRU : BaseUnityPlugin {
    static readonly Dictionary<string,string> map = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static readonly Regex spaces = new Regex(@"\s+");
    static readonly Regex cyr = new Regex("[А-Яа-яЁё]");
    const string alphabet = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";
    static Font ui;
    static TMP_FontAsset ru;
    static BepInEx.Logging.ManualLogSource log;
    static bool ready, test;
    static readonly char[] whitespace = {' ','\t','\n','\r'};
    void Awake() {
        log = Logger;
        test = File.Exists(Path.Combine(Path.GetDirectoryName(Info.Location),"check-render.flag"));
        foreach (var row in File.ReadAllLines(Path.Combine(Path.GetDirectoryName(Info.Location),"ru.tsv"),Encoding.UTF8)) {
            if(row.Length==0) continue;
            var pair=row.Split('\t');
            map.Add(pair[0],pair[1].Replace("\\n","\n"));
        }
        var h=new Harmony("local.rhell.demo.ru");
        h.Patch(AccessTools.Method(typeof(DialogueUI),"FeedDialouge"),prefix:new HarmonyMethod(typeof(RhellRU),"Feed"));
        h.Patch(AccessTools.PropertySetter(typeof(Text),"text"),prefix:new HarmonyMethod(typeof(RhellRU),"Legacy"));
        h.Patch(AccessTools.PropertySetter(typeof(TMP_Text),"text"),prefix:new HarmonyMethod(typeof(RhellRU),"Modern"));
        h.Patch(AccessTools.Method(typeof(DyslexicFontSetter),"SetFont"),postfix:new HarmonyMethod(typeof(RhellRU),"Restore"));
        SceneManager.sceneLoaded+=Loaded;
        log.LogInfo("RU dictionary: "+map.Count+"; hooks active");
    }
    static string Lookup(string s) {
        if(string.IsNullOrEmpty(s) || s.Length>2048) return s;
        string result;
        if(map.TryGetValue(s,out result)) return result;
        if(s.IndexOfAny(whitespace)<0) return s;
        return map.TryGetValue(spaces.Replace(s," ").Trim(),out result)?result:s;
    }
    static void Fonts() {
        if(ui && ru && ru.material && ru.atlasTexture) return;
        ui=null;
        foreach(var f in Resources.FindObjectsOfTypeAll<Font>()) {
            if(f.name=="Roboto-Bold" && f.dynamic && f.HasCharacter('Ё')) {ui=f;break;}
            if(!ui && f.name.StartsWith("Roboto") && f.dynamic && f.HasCharacter('Ё')) ui=f;
        }
        if(!ui) return;
        ui.hideFlags |= HideFlags.DontUnloadUnusedAsset;
        ru=TMP_FontAsset.CreateFontAsset(ui);
        if(!ru) return;
        ru.name="Rhell RU SDF";
        ru.hideFlags=ru.material.hideFlags=ru.atlasTexture.hideFlags=HideFlags.HideAndDontSave;
        string missing;
        ru.TryAddCharacters(alphabet+"…«»—–ёЁ",out missing);
        int count=0;
        foreach(char ch in alphabet) if(ui.HasCharacter(ch) && ru.HasCharacter(ch)) count++;
        log.LogInfo("Font "+ui.name+"; UI+TMP Cyrillic "+count+"/66; missing="+missing);
    }
    static void Style(Text t) {
        if(!ui) Fonts();
        if(!ui) return;
        if(t.font!=ui) t.font=ui;
        if(t.fontSize>=10 && !t.resizeTextForBestFit && t.rectTransform.rect.width>0 && t.rectTransform.rect.height>0) {
            t.resizeTextMaxSize=t.fontSize;
            t.resizeTextMinSize=Math.Max(8,t.fontSize*2/3);
            t.resizeTextForBestFit=true;
        }
    }
    static void Support(TMP_Text t) {
        if(!ru) Fonts();
        if(!ru) return;
        var font=t.font;
        if(!font || font==ru) return;
        if(font.fallbackFontAssetTable==null) font.fallbackFontAssetTable=new List<TMP_FontAsset>();
        if(!font.fallbackFontAssetTable.Contains(ru)) font.fallbackFontAssetTable.Insert(0,ru);
    }
    static void Legacy(Text __instance,ref string __0) {
        if(!ready || string.IsNullOrEmpty(__0) || __instance.name=="ActionBindingText") return;
        __0=Lookup(__0);
        if(cyr.IsMatch(__0)) Style(__instance);
    }
    static void Modern(TMP_Text __instance,ref string __0) {
        if(!ready || string.IsNullOrEmpty(__0)) return;
        __0=Lookup(__0);
        if(cyr.IsMatch(__0)) Support(__instance);
    }
    static void Restore(DyslexicFontSetter __instance) {
        if(!ready) return;
        var t=__instance.GetComponent<Text>();
        if(t && !string.IsNullOrEmpty(t.text) && cyr.IsMatch(t.text)) Style(t);
        var p=__instance.GetComponent<TMP_Text>();
        if(p) Support(p);
    }
    static void Feed(DialogueUI __instance,List<DialogueSegment> __0) {
        if(!ready || __0==null) return;
        if(__instance.dialogueBox) Support(__instance.dialogueBox);
        int n=0;
        foreach(var part in __0) {
            if(part==null || string.IsNullOrEmpty(part.dialogue)) continue;
            part.dialogue=Lookup(part.dialogue);
            if(cyr.IsMatch(part.dialogue)) n++;
        }
        log.LogInfo("Dialogue RU "+n+"/"+__0.Count);
    }
    static void Loaded(Scene sc,LoadSceneMode mode) {
        if(!ready && sc.buildIndex!=1 && sc.buildIndex!=3) return;
        try {
            Fonts();
            if(!ui || !ru) { log.LogWarning("Waiting for Roboto in next scene"); return; }
            ready=true;
            int n=0,m=0,matched=0;
            foreach(var root in sc.GetRootGameObjects()) {
                foreach(var t in root.GetComponentsInChildren<Text>(true)) {
                    if(t.name=="ActionBindingText") continue;
                    var s=Lookup(t.text);
                    if(s!=t.text) { Style(t); t.text=s; n++; }
                }
                foreach(var t in root.GetComponentsInChildren<TMP_Text>(true)) {
                    Support(t);
                    var s=Lookup(t.text);
                    if(s!=t.text) {t.text=s;m++;}
                }
                foreach(var d in root.GetComponentsInChildren<InteractDialogue>(true)) {
                    if(d.dialogues!=null) foreach(var part in d.dialogues)
                        if(part!=null && Lookup(part.dialogue)!=part.dialogue) matched++;
                }
            }
            log.LogInfo(sc.name+" UI="+n+" TMP="+m+" dialogue matches="+matched);
            if(test && sc.buildIndex==1) CheckRender(sc);
        } catch(Exception e) { log.LogError(e); }
    }
    // Optional one-shot check on a temporary, offscreen text object. No game state is advanced.
    static void CheckRender(Scene scene) {
        test=false;
        DialogueUI box=null;
        var samples=new List<DialogueSegment>();
        foreach(var root in scene.GetRootGameObjects()) {
            if(!box) box=root.GetComponentInChildren<DialogueUI>(true);
            foreach(var d in root.GetComponentsInChildren<InteractDialogue>(true))
                if(d.dialogues!=null) foreach(var part in d.dialogues)
                    if(part!=null && Lookup(part.dialogue)!=part.dialogue)
                        samples.Add(new DialogueSegment {dialogue=part.dialogue});
        }
        if(!box || !box.dialogueBox) {log.LogWarning("Missing dialogue UI");return;}
        Feed(box,samples);
        var go=new GameObject("RU test",typeof(RectTransform),typeof(Canvas));
        try {
            var child=new GameObject("sample",typeof(RectTransform));
            child.transform.SetParent(go.transform,false);
            var tmp=child.AddComponent<TextMeshProUGUI>();
            tmp.font=box.dialogueBox.font;
            tmp.rectTransform.sizeDelta=new Vector2(1500,800);
            int total=0,bad=0,expected=0;
            foreach(var s in samples) {
                expected+=cyr.Matches(s.dialogue).Count;
                tmp.text=s.dialogue.Replace("[","").Replace("]","");
                tmp.ForceMeshUpdate(true,true);
                for(int i=0;i<tmp.textInfo.characterCount;i++) {
                    var c=tmp.textInfo.characterInfo[i];
                    if(alphabet.IndexOf(c.character)<0) continue;
                    total++;
                    if(!c.isVisible || c.textElement==null || c.textElement.unicode!=c.character) bad++;
                }
            }
            log.LogInfo("Render test: "+samples.Count+" lines, "+total+"/"+expected+" Cyrillic glyphs, errors="+bad);
        } finally {go.SetActive(false); Destroy(go);}
    }
}
