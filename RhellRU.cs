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

[BepInPlugin("local.rhell.ru","Rhell RU","1.0.0")]
[BepInProcess("Rhell.exe")]
public sealed class RhellRU : BaseUnityPlugin {
    static readonly Dictionary<string,string> map = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static readonly Regex spaces = new Regex(@"\s+");
    static readonly Regex cyr = new Regex("[А-Яа-яЁё]");
    const string alphabet = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";
    static Font ui;
    static TMP_FontAsset ru;
    static Font menu, dialogue, journal;
    static TMP_FontAsset menuSdf, dialogueSdf, journalSdf;
    static BepInEx.Logging.ManualLogSource log;
    static bool ready, test;
    static string folder;
    static readonly char[] whitespace = {' ','\t','\n','\r'};
    void Awake() {
        log = Logger;
        folder=Path.GetDirectoryName(Info.Location);
        test = File.Exists(Path.Combine(folder,"check-render.flag"));
        foreach (var path in Directory.GetFiles(Path.Combine(folder,"Translations"),"*.tsv")) {
            foreach(var row in File.ReadAllLines(path,Encoding.UTF8)) {
                if(row.Length==0) continue;
                var pair=row.Split('\t');
                if(pair.Length!=2 || pair[1].Length==0) throw new InvalidDataException(path);
                map.Add(pair[0],pair[1].Replace("\\n","\n"));
            }
        }
        Missing.Init(folder,Logger);
        var h=new Harmony("local.rhell.ru");
        h.Patch(AccessTools.Method(typeof(UIItemPickup),"FillUiInfo"),prefix:new HarmonyMethod(typeof(RhellRU),"Pickup"));
        h.Patch(AccessTools.Method(typeof(UiStoryCtrl),"Setup"),prefix:new HarmonyMethod(typeof(RhellRU),"Story"));
        h.Patch(AccessTools.Method(typeof(UISelectableSpell),"GetTitle"),postfix:new HarmonyMethod(typeof(RhellRU),"Spell"));
        h.Patch(AccessTools.Method(typeof(UISelectableSpell),"GetDescription"),postfix:new HarmonyMethod(typeof(RhellRU),"Spell"));
        h.Patch(AccessTools.Method(typeof(DialogueUI),"FeedDialouge"),prefix:new HarmonyMethod(typeof(RhellRU),"Feed"));
        h.Patch(AccessTools.PropertySetter(typeof(Text),"text"),prefix:new HarmonyMethod(typeof(RhellRU),"Legacy"));
        h.Patch(AccessTools.PropertySetter(typeof(TMP_Text),"text"),prefix:new HarmonyMethod(typeof(RhellRU),"Modern"));
        h.Patch(AccessTools.Method(typeof(Text),"OnEnable"),postfix:new HarmonyMethod(typeof(RhellRU),"Shown"));
        h.Patch(AccessTools.Method(typeof(TextMeshProUGUI),"OnEnable"),postfix:new HarmonyMethod(typeof(RhellRU),"Shown"));
        h.Patch(AccessTools.Method(typeof(DyslexicFontSetter),"SetFont"),postfix:new HarmonyMethod(typeof(RhellRU),"Restore"));
        SceneManager.sceneLoaded+=Loaded;
        log.LogInfo("RU dictionary: "+map.Count+"; hooks active");
    }
    void LateUpdate() { Missing.Flush(false); }
    void OnApplicationQuit() { Missing.Flush(true); }
    static readonly Regex tags=new Regex(@"(<[^>]+>|\[+|\]+)");
    static readonly Regex days=new Regex(@"^(\d+) days!?$",RegexOptions.IgnoreCase);
    // The final thank-you is four separate objects. Its words are not general translations.
    static bool CreditWord(string key) {
        return key.Equals("you",StringComparison.OrdinalIgnoreCase) ||
            key.Equals("for",StringComparison.OrdinalIgnoreCase) ||
            key.Equals("thank",StringComparison.OrdinalIgnoreCase) ||
            key.Equals("playing!",StringComparison.OrdinalIgnoreCase);
    }
    static string Lookup(string s,string context=null) {
        if(string.IsNullOrEmpty(s)) return s;
        string result;
        if(map.TryGetValue(s,out result) && !CreditWord(s)) return result;
        var key=s.IndexOfAny(whitespace)<0?s:spaces.Replace(s," ").Trim();
        if(CreditWord(key) && !string.Equals(context,"text "+key.TrimEnd('!'),StringComparison.OrdinalIgnoreCase)) return s;
        if(map.TryGetValue(key,out result)) return result;
        if(key=="TODAY!") return "СЕГОДНЯ!";
        if(key.EndsWith("days!",StringComparison.OrdinalIgnoreCase) || key.EndsWith("days",StringComparison.OrdinalIgnoreCase)) {
            int n;
            if(int.TryParse(days.Match(key).Groups[1].Value,out n))
                return n+(n%100>=11 && n%100<=14?" дней":n%10==1?" день":n%10>=2 && n%10<=4?" дня":" дней");
        }
        const string broken="...but it broke in your hands.";
        if(key.EndsWith(broken,StringComparison.OrdinalIgnoreCase)) return "Ой… Предмет рассыпался у вас в руках.";
        if(key.StartsWith("Slot ",StringComparison.Ordinal) || key.StartsWith("Custom Slot ",StringComparison.Ordinal))
            return key.Replace("Custom Slot ","Своя игра ").Replace("Slot ","Ячейка ");
        // Keep inline colours, pause markers, and user input icons intact.
        if(key.Contains("<") || key.Contains("[")) {
            var bits=tags.Split(s);
            for(int i=0;i<bits.Length;i+=2) {
                string piece=bits[i], clean=spaces.Replace(piece," ").Trim();
                if(clean.Length==0) continue;
                if(!CreditWord(clean) && map.TryGetValue(clean,out result))
                    bits[i]=piece.Substring(0,piece.Length-piece.TrimStart().Length)+result+piece.Substring(piece.TrimEnd().Length);
                else if(context!=null) Missing.Record(context,clean);
            }
            return string.Concat(bits);
        }
        if(context!=null) Missing.Record(context,key);
        return s;
    }
    static void Spell(ref string __result) {
        if(ready) __result=Lookup(__result,"Spell");
    }
    static void Shown(Component __instance) {
        if(!ready || __instance.name=="ActionBindingText") return;
        var t=__instance as Text;
        var p=__instance as TMP_Text;
        if(!t && !p) return;
        var s=t?t.text:p.text;
        if(string.IsNullOrEmpty(s)) return;
        var value=Lookup(s,__instance.name);
        if(s!=value) { if(t) t.text=value; else p.text=value; }
    }
    static void Pickup(UIItemPickup __instance,ref string __0,ref string __1) {
        if(!ready) return;
        __instance.ItemCollectText="Получено: ";
        __instance.RuneCollectText="Изучена руна: ";
        __0=Lookup(__0,"Pickup");
        __1=Lookup(__1,"Item description");
    }
    static void Story(UiStoryCtrl __instance) {
        if(!ready || __instance.Handles==null) return;
        foreach(var h in __instance.Handles) {
            if(!h) continue;
            if(h.storyPoints!=null) foreach(var p in h.storyPoints)
                if(p) p.StoryText=Lookup(p.StoryText,"Story");
            if(h.summaries!=null) foreach(var summary in h.summaries)
                if(summary!=null) summary.storyTxt=Lookup(summary.storyTxt,"Journal");
        }
    }
    static Font LoadFace(string name,out TMP_FontAsset sdf) {
        sdf=ru;
        try {
            var face=fontPack.LoadAsset<Font>("assets/"+name.ToLowerInvariant()+".ttf");
            if(!face) throw new InvalidDataException(name);
            // A cloned Roboto material also carries its atlas, whose UVs belong to Roboto.
            if(!face.material) face.material=new Material(ui.material.shader);
            face.material.mainTexture=fontPack.LoadAsset<Texture2D>("assets/"+name.ToLowerInvariant()+".atlas");
            face.material.hideFlags=HideFlags.HideAndDontSave;
            face.RequestCharactersInTexture(alphabet,24,FontStyle.Normal);
            var atlas=face.material.mainTexture;
            if(!atlas || atlas.width==0 || atlas==ui.material.mainTexture)
                throw new InvalidDataException("No independent UI atlas");
            log.LogInfo(name+" atlas="+atlas.GetInstanceID()+" "+atlas.width+"x"+atlas.height);
            log.LogInfo(name+" dynamic="+face.dynamic+" family="+string.Join(", ",face.fontNames)+" ascent="+face.ascent);
            foreach(char ch in alphabet)
                if(!face.HasCharacter(ch)) throw new InvalidDataException("Missing "+ch);
            log.LogInfo(name+" loaded: "+string.Join(", ",face.fontNames));
            face.name=name;
            face.hideFlags=HideFlags.HideAndDontSave;
            var asset=TMP_FontAsset.CreateFontAsset(face);
            asset.name=name+" RU";
            if(name=="BalsamiqSans-Regular") {
                asset.boldStyle=0;
                asset.italicStyle=14;
            }
            asset.hideFlags=asset.material.hideFlags=asset.atlasTexture.hideFlags=HideFlags.HideAndDontSave;
            string missing;
            if(!asset.TryAddCharacters(alphabet+"…«»—–",out missing))
                throw new InvalidDataException("TMP missing "+missing);
            asset.fallbackFontAssetTable=new List<TMP_FontAsset>{ru};
            sdf=asset;
            return face;
        } catch(Exception e) {
            log.LogWarning(name+" unavailable, using Roboto: "+e.Message);
            return ui;
        }
    }
    static AssetBundle fontPack;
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
        fontPack=AssetBundle.LoadFromFile(Path.Combine(folder,"Fonts","rhellru.bundle"));
        menu=LoadFace("MPLUSRounded1c-Bold",out menuSdf);
        dialogue=LoadFace("BalsamiqSans-Regular",out dialogueSdf);
        journal=LoadFace("Nunito-ExtraBold",out journalSdf);
    }
    static void Style(Text t) {
        if(!ui) Fonts();
        if(!ui) return;
        var face=t.font;
        string name=face?face.name:"";
        var target=face==journal || name.StartsWith("Ui_Font_01") || name.Contains("Vanilla") ? journal :
            face==dialogue || name.Contains("Kronika") ? dialogue : menu;
        if(face!=target) {
            t.font=target;
            AdjustEffects(t);
        }
        if(t.fontSize>=10 && !t.resizeTextForBestFit && t.rectTransform.rect.width>0 && t.rectTransform.rect.height>0) {
            t.resizeTextMaxSize=t.fontSize;
            t.resizeTextMinSize=Math.Max(8,t.fontSize*2/3);
            t.resizeTextForBestFit=true;
        }
    }
    static bool SageHeading(Text t) {
        return t.name=="Subheader Text" && t.transform.parent && t.transform.parent.name=="Subheader Sage";
    }
    static bool AccessibilityValue(Text t) {
        var p=t.transform.parent;
        return t.name=="Text" && p && p.name=="Fill outline" && p.parent &&
            p.parent.name.StartsWith("Ui  Accessibility ",StringComparison.Ordinal);
    }
    static void FitBookText(Text t) {
        var r=t.rectTransform;
        if(SageHeading(t)) {
            // The original 707-unit text box allows two lines in a 90-unit row.
            r.sizeDelta=new Vector2(r.sizeDelta.x,90);
            r.anchoredPosition=new Vector2(r.anchoredPosition.x,0);
        } else if(AccessibilityValue(t)) {
            var pill=(RectTransform)r.parent;
            // Keep the visual centre fixed even for left-pivoted backgrounds.
            float extra=228f-pill.rect.width;
            if(extra>0) {
                pill.sizeDelta+=new Vector2(extra,0);
                pill.anchoredPosition+=new Vector2(extra*(pill.pivot.x-0.5f)*pill.localScale.x,0);
            }
            // The text stretches across the background, including the pink rim.
            // A right-edge pivot puts the entire horizontal inset on the right.
            r.pivot=new Vector2(0.5f,0.5f);
            r.anchoredPosition=Vector2.zero;
            r.sizeDelta=new Vector2(-60,-32);
            t.alignment=TextAnchor.MiddleCenter;
        }
    }
    static void AdjustEffects(Text t) {
        bool skip=t.name=="Skip Cutscene";
        if(skip) {
            // Keep the text above the rotating 150-unit hold indicator and inside 4:3.
            var r=t.rectTransform;
            r.anchoredPosition=new Vector2(45,116);
            r.sizeDelta=new Vector2(216,54);
            r.localRotation=Quaternion.Inverse(r.parent.localRotation);
            t.alignment=TextAnchor.MiddleCenter;
            t.resizeTextMaxSize=36;
            t.resizeTextMinSize=18;
        }
        var outline=t.GetComponent<Outline>();
        foreach(var effect in t.GetComponents<Shadow>()) {
            if(effect is Outline) {
                float limit=skip?1.35f:t.resizeTextMaxSize<=40?1.0f:1.55f;
                var d=effect.effectDistance;
                effect.effectDistance=new Vector2(Mathf.Clamp(d.x,-limit,limit),Mathf.Clamp(d.y,-limit,limit));
            } else if(outline && outline.enabled) {
                effect.enabled=false;
            }
        }
    }
    static void Support(TMP_Text t) {
        if(!ru) Fonts();
        if(!ru) return;
        var font=t.font;
        if(!font || font==ru || font==menuSdf || font==journalSdf || font==dialogueSdf) return;
        string name=font.name;
        var target=name.StartsWith("Dialogue") || font.faceInfo.familyName=="Kronika" ? dialogueSdf :
            name.StartsWith("Ui_Font_02") || font.faceInfo.familyName=="Ubuntu-Title" ? menuSdf : journalSdf;
        if(target==dialogueSdf && dialogueSdf!=ru && (t.fontStyle & FontStyles.Bold)!=0)
            t.fontStyle &= ~FontStyles.Bold;
        if(font.fallbackFontAssetTable==null) font.fallbackFontAssetTable=new List<TMP_FontAsset>();
        if(!font.fallbackFontAssetTable.Contains(target)) {
            font.fallbackFontAssetTable.Insert(0,target);
            if(test) log.LogInfo("TMP "+name+" -> "+target.name);
        }
    }
    static void Legacy(Text __instance,ref string __0) {
        if(!ready || string.IsNullOrEmpty(__0) || __instance.name=="ActionBindingText") return;
        __0=Lookup(__0,__instance.name);
        if(cyr.IsMatch(__0)) Style(__instance);
    }
    static void Modern(TMP_Text __instance,ref string __0) {
        if(!ready || string.IsNullOrEmpty(__0)) return;
        __0=Lookup(__0,__instance.name);
        if(cyr.IsMatch(__0)) Support(__instance);
    }
    static void Restore(DyslexicFontSetter __instance) {
        if(!ready) return;
        var t=__instance.GetComponent<Text>();
        if(t && !string.IsNullOrEmpty(t.text) && cyr.IsMatch(t.text)) Style(t);
        var p=__instance.GetComponent<TMP_Text>();
        if(p) Support(p);
    }
    static bool HasDialogueText(string value) {
        if(string.IsNullOrEmpty(value)) return false;
        foreach(char ch in tags.Replace(value,"")) if(char.IsLetter(ch)) return true;
        return false;
    }
    static void Feed(DialogueUI __instance,List<DialogueSegment> __0) {
        if(!ready || __0==null) return;
        if(__instance.dialogueBox) Support(__instance.dialogueBox);
        int n=0,spoken=0;
        foreach(var part in __0) {
            if(part==null || string.IsNullOrEmpty(part.dialogue)) continue;
            part.dialogue=Lookup(part.dialogue,"Dialogue");
            if(!HasDialogueText(part.dialogue)) continue;
            spoken++;
            if(cyr.IsMatch(part.dialogue)) n++;
        }
        log.LogInfo("Dialogue RU "+n+"/"+spoken+"; non-text="+(__0.Count-spoken));
    }
    static Sprite pressSprite, subtitleSprite;
    static Sprite TitleSprite(string name) {
        using(var stream=typeof(RhellRU).Assembly.GetManifestResourceStream(name+".png"))
        using(var reader=new BinaryReader(stream)) {
            var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
            if(!tex.LoadImage(reader.ReadBytes((int)stream.Length),true)) {
                Destroy(tex);
                throw new InvalidDataException(name);
            }
            tex.wrapMode=TextureWrapMode.Clamp;
            var sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),200);
            sprite.name="RhellRU "+name;
            return sprite;
        }
    }
    static void Title(GameObject root) {
        foreach(var img in root.GetComponentsInChildren<Image>(true)) {
            bool press=img.name=="Press Img";
            if(!press && !(img.name=="Subheader" && img.transform.parent && img.transform.parent.name=="MainMenu Logo")) continue;
            try {
                if(press && !pressSprite) pressSprite=TitleSprite("Press");
                if(!press && !subtitleSprite) subtitleSprite=TitleSprite("Subtitle");
                img.overrideSprite=press?pressSprite:subtitleSprite;
                log.LogInfo("Title: "+img.overrideSprite.name);
            } catch(Exception e) { log.LogWarning("Title: "+e.Message); }
        }
    }
    static void Loaded(Scene sc,LoadSceneMode mode) {
        if(!ready && sc.buildIndex!=1 && sc.buildIndex!=3) return;
        try {
            Fonts();
            if(!ui || !ru) { log.LogWarning("Waiting for Roboto in next scene"); return; }
            ready=true;
            int n=0,m=0,matched=0;
            foreach(var root in sc.GetRootGameObjects()) {
                if(sc.buildIndex==1) Title(root);
                foreach(var t in root.GetComponentsInChildren<Text>(true)) {
                    if(t.name=="ActionBindingText") continue;
                    FitBookText(t);
                    var s=Lookup(t.text,t.isActiveAndEnabled?t.name:null);
                    if(s!=t.text) { Style(t); t.text=s; n++; }
                }
                foreach(var t in root.GetComponentsInChildren<TMP_Text>(true)) {
                    Support(t);
                    var s=Lookup(t.text,t.isActiveAndEnabled || t.name.StartsWith("text ",StringComparison.Ordinal)?t.name:null);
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
    // Measure the menu in its own scene, which can load before becoming active.
    static void CheckMenu(Scene scene) {
        Canvas.ForceUpdateCanvases();
        int checkedLabels=0,truncated=0;
        using(var actual=new TextGenerator())
        using(var reference=new TextGenerator()) {
            foreach(var root in scene.GetRootGameObjects()) {
                foreach(var t in root.GetComponentsInChildren<Text>()) {
                    if(!t.isActiveAndEnabled || !cyr.IsMatch(t.text) || !t.font) continue;
                    var rect=t.rectTransform.rect;
                    if(rect.width<=0 || rect.height<=0) continue;
                    var settings=t.GetGenerationSettings(rect.size);
                    if(!actual.Populate(t.text,settings)) continue;
                    if(settings.resizeTextForBestFit) {
                        if(actual.fontSizeUsedForBestFit<=0) continue;
                        settings.fontSize=actual.fontSizeUsedForBestFit;
                        settings.resizeTextForBestFit=false;
                    }
                    settings.verticalOverflow=VerticalWrapMode.Overflow;
                    if(!reference.Populate(t.text,settings)) continue;
                    checkedLabels++;
                    if(actual.characterCountVisible<reference.characterCountVisible) {
                        truncated++;
                        log.LogWarning("Menu text cut: "+t.name);
                    }
                }
                foreach(var t in root.GetComponentsInChildren<TMP_Text>()) {
                    if(!t.isActiveAndEnabled || !cyr.IsMatch(t.text)) continue;
                    checkedLabels++;
                    if(t.isTextTruncated) {
                        truncated++;
                        log.LogWarning("Menu TMP cut: "+t.name);
                    }
                }
            }
        }
        log.LogInfo("Menu layout: labels="+checkedLabels+"; truncated="+truncated);
    }
    static void CheckBookText(Scene scene) {
        using(var g=new TextGenerator()) {
            foreach(var root in scene.GetRootGameObjects())
            foreach(var t in root.GetComponentsInChildren<Text>(true)) {
                bool sage=SageHeading(t);
                if(!sage && !AccessibilityValue(t)) continue;
                var rect=t.rectTransform.rect;
                var settings=t.GetGenerationSettings(rect.size);
                settings.font=menu;
                string value=sage?t.text:Lookup("off");
                switch(t.transform.parent.parent.name) {
                    case "Ui  Accessibility D": value=Lookup("light"); break;
                    case "Ui  Accessibility G": value=Lookup("normal"); break;
                    case "Ui  Accessibility B": value=Lookup("Mild"); break;
                }
                bool fit=g.Populate(value,settings) && g.lineCount==1 && g.characterCountVisible>=value.Length;
                if(!sage) {
                    var r=t.rectTransform;
                    var pill=(RectTransform)r.parent;
                    Vector2 center=(Vector2)r.localPosition+
                        (Vector2)(r.localRotation*Vector3.Scale(rect.center,r.localScale));
                    var delta=center-pill.rect.center;
                    bool centered=delta.sqrMagnitude<0.01f && settings.textAnchor==TextAnchor.MiddleCenter;
                    log.LogInfo("Value center "+pill.parent.name+" delta="+delta+" centered="+centered);
                    if(!centered || !fit) log.LogError("Accessibility layout failed: "+value);
                }
                log.LogInfo("Book layout "+value+" "+rect.size+" size="+g.fontSizeUsedForBestFit+" fit="+fit);
            }
        }
    }
    // Optional one-shot checks. No game state is advanced.
    static void CheckRender(Scene scene) {
        test=false;
        Missing.Check();
        foreach(string word in new[]{"Thank","you","for","playing!"}) {
            if(Lookup(word,"Dialogue")!=word || !cyr.IsMatch(Lookup(word,"text "+word.TrimEnd('!'))))
                log.LogError("Credit context failed: "+word);
        }
        CheckMenu(scene);
        CheckBookText(scene);
        if(HasDialogueText(" <color=#000000>[[...]]</color>") || !HasDialogueText("Да!") || !HasDialogueText("Hi"))
            log.LogError("Dialogue text filter failed");
        int names=0,descriptions=0;
        foreach(var root in scene.GetRootGameObjects()) {
            foreach(var rune in root.GetComponentsInChildren<UISelectableSpell>(true)) {
                if(cyr.IsMatch(Lookup(rune.name))) names++;
                if(!string.IsNullOrEmpty(rune.runeDescription) && cyr.IsMatch(Lookup(rune.runeDescription))) descriptions++;
            }
        }
        log.LogInfo("Rune names="+names+" descriptions="+descriptions);
        log.LogInfo("Checks: "+Lookup("you got a <color=#000000>Coin<color=#ffffff>!")+" / "+Lookup("2 Days!")+" / "+Lookup("11 Days!"));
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
        // Check scene dialogues through the hook, then all translations (including other scenes).
        var lines=samples.ConvertAll(s=>s.dialogue);
        var go=new GameObject("RU test",typeof(RectTransform),typeof(Canvas));
        try {
            var child=new GameObject("sample",typeof(RectTransform));
            child.transform.SetParent(go.transform,false);
            var tmp=child.AddComponent<TextMeshProUGUI>();
            tmp.font=box.dialogueBox.font;
            tmp.rectTransform.sizeDelta=new Vector2(1500,800);
            CheckGlyphs(tmp,lines,"Render test");
            CheckGlyphs(tmp,map.Values,"Dictionary render test");
        } finally {go.SetActive(false); Destroy(go);}
    }
    static void CheckGlyphs(TextMeshProUGUI tmp,ICollection<string> lines,string label) {
        int total=0,bad=0,expected=0;
        foreach(var line in lines) {
            expected+=cyr.Matches(line).Count;
            tmp.text=line.Replace("[","").Replace("]","");
            tmp.ForceMeshUpdate(true,true);
            for(int i=0;i<tmp.textInfo.characterCount;i++) {
                var c=tmp.textInfo.characterInfo[i];
                if(alphabet.IndexOf(c.character)<0) continue;
                total++;
                if(!c.isVisible || c.textElement==null || c.textElement.unicode!=c.character) bad++;
            }
        }
        log.LogInfo(label+": "+lines.Count+" lines, "+total+"/"+expected+" Cyrillic glyphs, errors="+bad);
    }
}
