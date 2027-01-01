using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Coast
{
    // War saves and the online protocol carry the original labels and battle reports.
    // Only resolve them when painting this mode. Never modify the shared simulation.
    internal static class WarText
    {
        static int language=-1;
        static readonly Dictionary<string,string> translations=new(StringComparer.Ordinal);
        static readonly Dictionary<char,List<string>> fragments=new();
        static readonly Dictionary<string,string> rendered=new(StringComparer.Ordinal);
        const char NameStart='\u0001',NameEnd='\u0002';

        // These delimiters are rejected by WarFront.ValidName and never go over the wire.
        internal static string User(string name)=>GameText.Index==0||string.IsNullOrEmpty(name)?name:NameStart+name+NameEnd;
        internal static string Company(WarSeat seat)=>seat.AI?seat.Name:User(seat.Name);

        static void Load()
        {
            translations.Clear();
            fragments.Clear();
            rendered.Clear();
            int index=GameText.Index;
            foreach(string line in Resources.Load<TextAsset>("Steam/WarMode").text.Split('\n'))
            {
                if(string.IsNullOrEmpty(line))continue;
                var cols=line.TrimEnd('\r').Replace("\\n","\n").Split('\t');
                if(cols.Length!=GameText.Languages.Length||string.IsNullOrWhiteSpace(cols[index]))
                    throw new FormatException("Invalid WarMode row "+cols[0]);
                string key=cols[0];
                translations.Add(key,cols[index]);
                if(key.Contains("{0}"))continue;
                if(!fragments.TryGetValue(key[0],out var list))fragments.Add(key[0],list=new());
                list.Add(key);
            }
            // Resolve whole messages before shared labels such as 'base' or 'defense'.
            foreach(var list in fragments.Values)list.Sort((a,b)=>b.Length.CompareTo(a.Length));
            language=index;
        }

        internal static string Display(string source)
        {
            if(GameText.Index==0||string.IsNullOrEmpty(source))return source;
            if(language!=GameText.Index)Load();
            if(translations.TryGetValue(source,out var exact))return exact;
            var shared=GameText.T(source);
            if(shared!=source)return shared;
            if(rendered.TryGetValue(source,out string text))return text;
            int first=0;
            while(first<source.Length&&source[first]!=NameStart&&!Hangul(source[first]))first++;
            if(first==source.Length)return source;
            text=Compose(source);
            if(rendered.Count>=2048)rendered.Clear();
            rendered[source]=text;
            return text;
        }

        internal static string Format(FormattableString message)=>
            string.Format(Display(message.Format),message.GetArguments());

        static bool Hangul(char c)=>c>='가'&&c<='힣';
        static string Match(string source,int start)
        {
            if(fragments.TryGetValue(source[start],out var choices))
                foreach(var key in choices)
                    if(start+key.Length<=source.Length&&string.CompareOrdinal(source,start,key,0,key.Length)==0)
                        return key;
            return null;
        }

        // Composite labels also contain live numbers, paths, team names and currency.
        // Only consume known literal parts. Do not translate the resulting text again.
        static string Compose(string source)
        {
            var output=new StringBuilder(source.Length+24);
            bool spaced=language<2||language>4;
            for(int i=0;i<source.Length;)
            {
                char c=source[i];
                if(c==NameStart)
                {
                    int end=source.IndexOf(NameEnd,i+1);
                    if(end<0)end=source.Length;
                    output.Append(source,i+1,end-i-1);
                    i=end+1;
                    continue;
                }
                // Old reports store Korean ordinal suffixes. Move the number with
                // the translated caption, including the season prefix when present.
                if(char.IsDigit(c)||c=='제')
                {
                    int start=c=='제'?i+1:i, end=start;
                    while(end<source.Length&&char.IsDigit(source[end]))end++;
                    if(end>start&&end<source.Length&&Hangul(source[end]))
                    {
                        string suffix=Match(source,end);
                        if(suffix!=null&&translations.TryGetValue((c=='제'?"제{0}":"{0}")+suffix,out string template))
                        {
                            output.AppendFormat(template,source.Substring(start,end-start));
                            i=end+suffix.Length;
                            continue;
                        }
                    }
                    if(end>i&&c!='제')
                    {
                        output.Append(source,i,end-i);
                        i=end;
                        continue;
                    }
                }
                string key=Match(source,i);
                if(key==null)
                {
                    output.Append(c);
                    i++;
                    continue;
                }
                i+=key.Length;
                string value=translations[key];
                if(spaced&&output.Length>0&&char.IsLetterOrDigit(output[output.Length-1])&&char.IsLetterOrDigit(value[0]))
                    output.Append(' ');
                output.Append(value);
                if(spaced&&i<source.Length&&char.IsLetterOrDigit(source[i])&&char.IsLetterOrDigit(value[value.Length-1]))
                    output.Append(' ');
            }
            return output.ToString();
        }

        // Legacy news and defense reports embed names without separate fields.
        static readonly Regex reportName=new(@"^((?:기지 방어 실패|기지 방어 성공|적 습격 부대 패퇴) · )(.{1,16}?)( +/ +파괴율 .*)?$");
        static readonly Regex raidName=new(@"^(.{1,16})(의 기지 습격이 시작됐습니다\.|의 합동 습격 · 기지 방어 준비)$");
        static readonly Regex newsName=new(@"^(\d+일 · )(.{1,16}?) · (.+)$");
        static readonly Regex bot=new(@"^(백호|거북|바다매|북극성|철벽|청파|해오름|번개) 1[0-9]{2}$");
        internal static string Report(string source)
        {
            if(GameText.Index==0||string.IsNullOrEmpty(source))return source;
            string Name(string value)=>bot.IsMatch(value)?value:User(value);
            var news=newsName.Match(source);
            if(news.Success)
            {
                string tail=news.Groups[3].Value;
                if(tail.EndsWith(" 합류",StringComparison.Ordinal))
                    tail=User(tail.Substring(0,tail.Length-3))+" 합류";
                return news.Groups[1].Value+Name(news.Groups[2].Value)+" · "+tail;
            }
            var raid=raidName.Match(source);
            if(raid.Success)return Name(raid.Groups[1].Value)+raid.Groups[2].Value;
            var defense=reportName.Match(source);
            return defense.Success?defense.Groups[1].Value+Name(defense.Groups[2].Value)+defense.Groups[3].Value:source;
        }
    }
}
