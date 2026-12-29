#if BUNKOON_STEAM_QA
using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        IEnumerator CheckLanguages()
        {
            string root=Path.Combine(captures,"lang-"+Guid.NewGuid().ToString("N"));
            BunkoonSteam.Fixture(root,371,31);
            int errors=0;
            IEnumerator Inspect(string screen,bool capture=false)
            {
                if(capture)yield return Capture("lang-"+GameText.Languages[GameText.Index]+"-"+screen);
                else {yield return null;yield return null;yield return new WaitForEndOfFrame();}
                foreach(var label in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None))
                {
                    var s=label.text;
                    if(GameText.Index!=0&&Regex.IsMatch(s,"[가-힣]")||Regex.IsMatch(s,@"\{\d"))
                    {
                        Debug.LogError($"LANG_LEAK {GameText.Index} {screen} {s}");
                        errors++;
                    }
                    if(label.cachedTextGenerator.characterCountVisible==0&&!string.IsNullOrWhiteSpace(s))
                    {
                        Debug.LogError($"LANG_EMPTY {GameText.Index} {screen} {s}");
                        errors++;
                    }
                }
            }
            openedAt-=2;
            yield return null;
            yield return null;
            for(int i=0;i<GameText.Languages.Length;i++)
            {
                yield return null;
                yield return new WaitForEndOfFrame();
                Tap(LocaleKey.center);
                if(i==0)yield return Capture("languages");
                yield return null;
                yield return new WaitForEndOfFrame();
                Tap(LanguageKey(i).center);
                if(GameText.Index!=i||languageOpen)throw new Exception("Language selection "+i);
                if(i!=0&&Regex.IsMatch(GameText.Display("서부항에 43 G가 더 필요합니다."),"[가-힣]"))
                    throw new Exception("Production receipt "+i);
                if(i!=0)
                {
                    void CheckText(string key)
                    {
                        string value=GameText.Display(key);
                        if(string.IsNullOrWhiteSpace(value)||Regex.IsMatch(value,"[가-힣]"))
                            throw new Exception($"Missing {GameText.Languages[i]} text for {key}");
                    }
                    foreach(var region in TheaterOperation.Regions)CheckText(region);
                    foreach(var op in TheaterOperation.All)
                    {
                        CheckText(op.name);
                        CheckText(op.port);
                        CheckText(op.forward);
                        CheckText(op.situation);
                        CheckText(op.orders);
                        CheckText(Rules.Name(op.support));
                        CheckText(Rules.Name(op.opposition));
                    }
                }
                yield return Inspect("title",true);
                OpenSurvivalLobby(false);
                yield return Inspect("ranked",i is 1 or 7);
                OpenAccount(true);
                yield return Inspect("account",i is 1 or 10);
                CloseAccount();LobbyBack();
                OpenSurvivalLobby(true);
                yield return Inspect("training",i is 1 or 3);
                LobbyBack();
                OpenFront(Front.Store);
                yield return Inspect("store",i==4);
                OpenFront(Front.Chapters);
                yield return Inspect("chapters");
                BriefStory(1);
                yield return Inspect("story",i==6);
                LeaveStrategy();
                BunkoonSteam.Progress.storyCleared=299;
                BriefStory(300);
                yield return Inspect("final",i is 1 or 2 or 4 or 7);
                LeaveStrategy();
                BunkoonSteam.Progress.storyCleared=0;
                OpenCampaign();
                yield return Inspect("brief",true);
                AcceptMission();
                yield return Inspect("battle",true);
                BeginTutorial();
                yield return Inspect("tutorial",i is 1 or 9);
                EndLesson();
                ToggleStrategyPause();
                yield return Inspect("help",i is 1 or 7);
                LeaveStrategy();
                yield return null;
                Debug.Log("LANG_OK "+GameText.Languages[i]);
            }
            if(errors>0)throw new Exception("Localization leaks "+errors);
            Debug.Log("BUNKOON_LANGUAGE_PASS");
        }
    }
}
#endif
