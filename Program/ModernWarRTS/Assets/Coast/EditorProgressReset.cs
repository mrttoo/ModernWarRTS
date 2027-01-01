#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Coast
{
    public sealed partial class CoastGame
    {
        const string ResetMenu = "Coast/게임 진행 데이터 초기화...";
        const string UnlockMenu = "Coast/캠페인 및 스토리 캠페인 전체 스테이지 해금";
        const string UnlockPreference = "Coast.Editor.UnlockAllStages";
        const string SkinMenu = "Coast/모든 DLC 스킨 해금";
        const string FundsMenu = "Coast/아군 기지 자금 무제한";
        const string FundsPreference = "Coast.Editor.UnlimitedBaseFunds";

        [InitializeOnLoadMethod]
        static void LoadEditorPreviews()
        {
            PreviewAllStages = PlayerPrefs.GetInt(UnlockPreference) == 1;
            BunkoonSteam.LoadSkinPreview();
            StrategyBase.EditorUnlimitedFunds = PlayerPrefs.GetInt(FundsPreference) == 1;
            EditorApplication.delayCall += () =>
            {
                Menu.SetChecked(UnlockMenu, PreviewAllStages);
                Menu.SetChecked(SkinMenu, BunkoonSteam.PreviewAllSkins);
                Menu.SetChecked(FundsMenu, StrategyBase.EditorUnlimitedFunds);
            };
        }

        [MenuItem(UnlockMenu, true)]
        [MenuItem(SkinMenu, true)]
        static bool CanTogglePreview() =>
            !EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling &&
            !BuildPipeline.isBuildingPlayer;

        [MenuItem(UnlockMenu, false, 101)]
        static void ToggleStagePreview()
        {
            if (!CanTogglePreview()) return;
            SetStagePreview(!PreviewAllStages);
            PlayerPrefs.Save();
            Debug.Log(PreviewAllStages
                ? $"캠페인 {TheaterOperation.All.Length}개와 스토리 캠페인 {StoryBook.Total}개를 모두 해금했습니다. 해금 중에는 캠페인 진행 기록을 저장하지 않습니다."
                : "전체 스테이지 해금을 해제했습니다. 기존 진행 기록을 사용합니다.");
        }

        static void SetStagePreview(bool enabled)
        {
            PreviewAllStages = enabled;
            if (enabled) PlayerPrefs.SetInt(UnlockPreference, 1);
            else PlayerPrefs.DeleteKey(UnlockPreference);
            Menu.SetChecked(UnlockMenu, enabled);
        }

        [MenuItem(SkinMenu, false, 102)]
        static void ToggleSkinPreview()
        {
            if (!CanTogglePreview()) return;
            bool enabled = !BunkoonSteam.PreviewAllSkins;
            SetSkinPreview(enabled);
            PlayerPrefs.Save();
            Debug.Log(enabled
                ? "모든 DLC 스킨을 해금했습니다. 타이틀 화면의 DLC 상점에서 스킨을 장착하세요."
                : "DLC 스킨 해금을 해제했습니다. 기존 스킨 설정을 사용합니다.");
        }

        static void SetSkinPreview(bool enabled)
        {
            BunkoonSteam.SetEditorSkins(enabled);
            Menu.SetChecked(SkinMenu, enabled);
        }

        [MenuItem(FundsMenu, true)]
        static bool CanToggleFunds() => !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer;

        [MenuItem(FundsMenu, false, 103)]
        static void ToggleUnlimitedFunds()
        {
            if (!CanToggleFunds()) return;
            SetUnlimitedFunds(!StrategyBase.EditorUnlimitedFunds);
            PlayerPrefs.Save();
            Debug.Log(StrategyBase.EditorUnlimitedFunds
                ? "캠페인, 스토리 캠페인, 훈련에서 아군 기지 자금을 무제한으로 사용합니다."
                : "아군 기지 자금 무제한을 해제했습니다. 각 기지의 실제 잔액을 사용합니다.");
        }

        static void SetUnlimitedFunds(bool enabled)
        {
            StrategyBase.EditorUnlimitedFunds = enabled;
            if (enabled) PlayerPrefs.SetInt(FundsPreference, 1);
            else PlayerPrefs.DeleteKey(FundsPreference);
            Menu.SetChecked(FundsMenu, enabled);
        }

        [MenuItem(ResetMenu, true)]
        static bool CanResetProgress() => CanTogglePreview() && !BunkoonSteam.Enabled;

        [MenuItem(ResetMenu, false, 100)]
        static void ResetEditorProgress()
        {
            if (!CanResetProgress()) return;
            if (!EditorUtility.DisplayDialog("게임 진행 데이터 초기화",
                "에디터의 캠페인·훈련 기록, 튜토리얼 진행 상태, 스토리 진행도와 이어하기 데이터를 초기화합니다. 스테이지 해금, DLC 스킨 해금, 무제한 자금도 해제합니다.\n\n" +
                "게임 설정, 로그인 정보, 온라인 전적과 Steam 계정 데이터는 유지됩니다.\n이 작업은 되돌릴 수 없습니다.",
                "초기화", "취소")) return;

            try
            {
                ResetLocalProgress(Application.persistentDataPath);
                Debug.Log("Bunkoon 에디터 게임 진행 데이터를 초기화했습니다.");
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorUtility.DisplayDialog("초기화 미완료", "일부 진행 데이터가 남아 있을 수 있습니다.\n" + error.Message, "확인");
            }
        }

        static void ResetLocalProgress(string root)
        {
            string folder = BunkoonSteam.ResetEditorStory(root);
            if (Directory.Exists(folder))
            {
                for (int chapter = 1; chapter <= StoryBook.Total; chapter++)
                {
                    string file = Path.Combine(folder, BattleFile(chapter));
                    File.Delete(file + ".bak");
                    File.Delete(file + ".tmp");
                    File.Delete(file);
                }
            }
            SetStagePreview(false);
            SetSkinPreview(false);
            SetUnlimitedFunds(false);
            PlayerPrefs.DeleteKey(MissionKey);
            PlayerPrefs.DeleteKey(ClearKey);
            PlayerPrefs.DeleteKey(LessonKey);
            PlayerPrefs.DeleteKey(WarScreen.GuideKey);
            PlayerPrefs.DeleteKey(CampaignLevelKey);
            PlayerPrefs.DeleteKey(TrainingLevelPreference);
            DeleteRecords(TrainingRecordKey);
            for (int i = 0; i < TheaterOperation.All.Length; i++) DeleteRecords(BestLevelKey(i));
            PlayerPrefs.Save();

            void DeleteRecords(string scope)
            {
                PlayerPrefs.DeleteKey(scope);
                for (int level = 1; level <= StrategyMatch.MaxDifficulty; level++)
                    PlayerPrefs.DeleteKey(ClearTimeKey(scope, level));
            }
        }
    }

    internal static partial class BunkoonSteam
    {
        // Keep preview equipment separate even when a Steam profile is loaded.
        const string SkinPreference = "Coast.Editor.UnlockAllSkins";
        static SteamProgress previewSkins;
        internal static bool PreviewAllSkins => previewSkins != null;

        internal static void LoadSkinPreview()
        {
            previewSkins = PlayerPrefs.HasKey(SkinPreference) ? new SteamProgress
            {
                skin = PlayerPrefs.GetInt(SkinPreference),
                ironCitadel = PlayerPrefs.GetInt(SkinPreference + ".Citadel") == 1,
                vanguardHeadquarters = PlayerPrefs.GetInt(SkinPreference + ".Vanguard") == 1
            } : null;
        }

        internal static void SetEditorSkins(bool enabled)
        {
            if (enabled) PlayerPrefs.SetInt(SkinPreference, 0);
            else
            {
                PlayerPrefs.DeleteKey(SkinPreference);
                PlayerPrefs.DeleteKey(SkinPreference + ".Citadel");
                PlayerPrefs.DeleteKey(SkinPreference + ".Vanguard");
            }
            LoadSkinPreview();
        }

        static void SavePreviewSkins()
        {
            PlayerPrefs.SetInt(SkinPreference, previewSkins.skin);
            PlayerPrefs.SetInt(SkinPreference + ".Citadel", previewSkins.ironCitadel ? 1 : 0);
            PlayerPrefs.SetInt(SkinPreference + ".Vanguard", previewSkins.vanguardHeadquarters ? 1 : 0);
            PlayerPrefs.Save();
        }

        internal static string ResetEditorStory(string root)
        {
            // Profile zero is the editor's local profile. Never enumerate Steam accounts.
            Load(root, 0);
            var previous = Progress;
            Progress = new SteamProgress
            {
                version = 2, skin = previous.skin, ironCitadel = previous.ironCitadel,
                vanguardHeadquarters = previous.vanguardHeadquarters
            };
            // A fresh v2 record prevents the read-only v1 fallback from restoring old progress.
            if (Directory.Exists(DirectoryPath) || Directory.Exists(Path.Combine(root, "steam-v1", "0")))
            {
                Directory.CreateDirectory(DirectoryPath);
                string file = Path.Combine(DirectoryPath, "content.json");
                File.WriteAllText(file + ".tmp", JsonUtility.ToJson(Progress));
                if (File.Exists(file)) File.Replace(file + ".tmp", file, null);
                else File.Move(file + ".tmp", file);
                File.Delete(file + ".bak");
            }
            return DirectoryPath;
        }
    }
}
#endif
