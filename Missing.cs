using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

// Local-only, deduplicated diagnostics. Nothing from the log is used as a translation.
internal static class Missing {
    static readonly HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static readonly List<string> pending = new List<string>();
    static readonly Regex words = new Regex("[a-zA-Z]{2,}");
    static readonly Regex numbers = new Regex(@"\d+");
    static readonly Regex whitespace = new Regex(@"\s+");
    static readonly Regex shortcut = new Regex(@"^(?:[LR][BTS]|[LR]S (?:Up|Down|Left|Right)|F\d+|Num \d+|FPS|ESC|Ctrl|Alt|Tab|Shift|Enter|Space|Xbox|D-Pad.*|Rhell|Steam|Discord)$", RegexOptions.IgnoreCase);
    static string path;
    static float next;
    static ManualLogSource log;
    static string Key(string text) {return numbers.Replace(text,"#");}
    internal static void Init(string dir,ManualLogSource output) {
        log=output;
        path=Path.Combine(dir,"untranslated.tsv");
        try {
            if(File.Exists(path)) {
                foreach(string line in File.ReadLines(path,Encoding.UTF8)) {
                    var fields=line.Split('\t');
                    if(fields.Length==3 && fields[0]!="Scene") seen.Add(Key(fields[2]));
                    if(seen.Count>=10000) break;
                }
            } else File.WriteAllText(path,"Scene\tContext\tEnglish\n",new UTF8Encoding(false));
        } catch(Exception e) {Disable(e);}
    }
    static void Disable(Exception e) {
        log.LogWarning("Cannot write untranslated.tsv: "+e.Message);
        path=null;
        pending.Clear();
    }
    internal static void Record(string context,string s) {
        if(path==null || string.IsNullOrEmpty(s) || seen.Count>=10000 || s.Length>4096 || seen.Contains(s)) return;
        if(!words.IsMatch(s) || shortcut.IsMatch(s) || s.Contains("://") || s.Contains("@") || s.Contains(@":\")) return;
        if(!seen.Add(Key(s))) return;
        pending.Add(whitespace.Replace(SceneManager.GetActiveScene().name," ")+"\t"+whitespace.Replace(context," ")+"\t"+s);
    }
    internal static void Flush(bool force) {
        if(path==null || pending.Count==0 || (!force && Time.realtimeSinceStartup<next)) return;
        try {
            File.AppendAllLines(path,pending,new UTF8Encoding(false));
            pending.Clear();
            next=Time.realtimeSinceStartup+2;
        } catch(Exception e) {Disable(e);}
    }
    internal static void Check() {
        int before=pending.Count;
        const string probe="RhellRU diagnostic sample";
        Record("Check",probe);
        Record("Check",probe);
        Record("Check","Русская строка");
        Record("Check","12345");
        bool ok=pending.Count==before+1;
        if(pending.Count>before) pending.RemoveRange(before,pending.Count-before);
        seen.Remove(probe);
        log.LogInfo("Untranslated filter and deduplication: "+ok);
    }
}
