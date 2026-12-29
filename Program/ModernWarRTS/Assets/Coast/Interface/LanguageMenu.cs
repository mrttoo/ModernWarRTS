using UnityEngine;
using static Coast.Hud;

namespace Coast
{
    public sealed partial class CoastGame
    {
        bool languageOpen;
        Rect LocaleKey=>R(ui.W-581,22,200,53);
        Rect LanguageKey(int i)=>R(Left+342+i%3*311,PanelY+296+i/3*88,292,74);
        static readonly string[] AutoLanguage={"자동","Automatic","自動","自动","自動","Automático","Automatique","Automatisch","Automático","Automatico","Автоматически","Otomatis"};
        void LanguageMenu()
        {
            ui.Button(LocaleKey,GameText.Names[GameText.Index]+"  ▾",()=>languageOpen=true,Skin.Panel,20,Aqua);
            if(!languageOpen)return;
            ui.Block();
            ui.Fill(R(0,0,ui.W,ui.H),Hex(0x000914,.73f));
            ui.Panel(R(Left+300,PanelY+155,1000,590),Skin.Panel);
            ui.Panel(Mid(Left+386,PanelY+225,77,77),Skin.Crest);
            ui.Label(R(Left+449,PanelY+186,595,72),GameText.Names[GameText.Index],37,White,TextAnchor.MiddleLeft);
            ui.Button(R(Left+1133,PanelY+194,119,58),"Esc",Back,Skin.Dark,21);
            void Pick(int index)
            {
                BunkoonSteam.ChooseLanguage(index,!testing);
                languageOpen=false;
                toast=null;
            }
            for(int i=0;i<GameText.Names.Length;i++)
            {
                int index=i;
                ui.Button(LanguageKey(i),GameText.Names[i],()=>Pick(index),GameText.Index==i?Skin.Gold:Skin.Card,24);
            }
            ui.Button(Mid(Left+800,PanelY+681,500,64),AutoLanguage[GameText.Index]+(BunkoonSteam.Connected?"  ·  Steam":""),()=>Pick(-1),Skin.Cobalt,22);
        }
    }
}
