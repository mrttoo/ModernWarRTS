using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Coast
{
    // Source templates, not rendered sentences, are the translation keys.
    internal static class GameText
    {
        internal static readonly string[] Languages={"koreana","english","japanese","schinese","tchinese","spanish","french","german","brazilian","italian","russian","indonesian"};
        internal static readonly string[] Names={"한국어","English","日本語","简体中文","繁體中文","Español","Français","Deutsch","Português (Brasil)","Italiano","Русский","Bahasa Indonesia"};
        internal static int Index {get;private set;}
        static readonly Dictionary<string,string> entries=new(StringComparer.Ordinal);
        static readonly List<(Regex pattern,string key)> notices=new();
        static readonly Regex parameter=new(@"\{[0-9]+(?::[^}]+)?\}");
        static readonly CultureInfo[] cultures=Array.ConvertAll(new[]{"ko-KR","en-US","ja-JP","zh-CN","zh-TW","es-ES","fr-FR","de-DE","pt-BR","it-IT","ru-RU","id-ID"},CultureInfo.GetCultureInfo);

        public static string SystemDefault()=>Application.systemLanguage switch {
            SystemLanguage.Korean=>"koreana",SystemLanguage.Japanese=>"japanese",
            SystemLanguage.Chinese or SystemLanguage.ChineseSimplified=>"schinese",
            SystemLanguage.ChineseTraditional=>"tchinese",SystemLanguage.Spanish=>"spanish",
            SystemLanguage.French=>"french",SystemLanguage.German=>"german",
            SystemLanguage.Portuguese=>"brazilian",SystemLanguage.Italian=>"italian",
            SystemLanguage.Russian=>"russian",SystemLanguage.Indonesian=>"indonesian",_=>"english"
        };
        public static void Load(int index)
        {
            Index=index;
            entries.Clear();
            notices.Clear();
            if(index==0)return;
            // Keep these additions separate from the generated controls catalog.
            foreach(string catalog in new[]{"Steam/Controls","Steam/QueueControls","Steam/WarGuide","Steam/WarWalkthrough"})
            foreach(var line in Resources.Load<TextAsset>(catalog).text.Split('\n'))
            {
                if(string.IsNullOrEmpty(line))continue;
                var row=line.TrimEnd('\r').Replace("\\n","\n").Split('\t');
                if(row.Length!=Languages.Length||string.IsNullOrWhiteSpace(row[index]))
                    throw new FormatException("Invalid localization row "+row[0]);
                if(catalog=="Steam/Controls")entries.Add(row[0],row[index]);
                else entries[row[0]]=row[index];
            }
            // Existing hosts and dedicated servers emit Korean receipts. Only match
            // known network templates, never names, untrusted patterns or chat.
            foreach(var line in Resources.Load<TextAsset>("Steam/Receipts").text.Split('\n'))
            {
                string key=line.TrimEnd('\r');
                if(key.Length==0)continue;
                var segments=Array.ConvertAll(parameter.Split(key),Regex.Escape);
                notices.Add((new Regex("^"+string.Join("(.{1,80}?)",segments)+"$",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(50)),key));
            }
        }
        public static string T(string source)=>Index!=0&&source!=null&&entries.TryGetValue(source,out string text)?text:source;
        public static string F(FormattableString source)
        {
            if(Index==0)return source.ToString();
            var args=source.GetArguments();
            for(int i=0;i<args.Length;i++)if(args[i] is string s)args[i]=T(s);
            return string.Format(cultures[Index],T(source.Format),args);
        }
        public static string Display(string message)
        {
            if(Index==0||string.IsNullOrEmpty(message))return message;
            if(entries.TryGetValue(message,out var exact))return exact;
            if(message.Length>512)return message;
            foreach(char c in message)
            {
                if(c<'가'||c>'힣')continue;
                foreach(var item in notices)
                {
                    var m=item.pattern.Match(message);
                    if(!m.Success)continue;
                    var args=new object[m.Groups.Count-1];
                    for(int i=0;i<args.Length;i++)args[i]=T(m.Groups[i+1].Value);
                    return string.Format(cultures[Index],T(item.key),args);
                }
                break;
            }
            return message;
        }
    }
}
