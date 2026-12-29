using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class SteamBuild
{
    [MenuItem("Coast/Build Bunkoon Steam Windows")]
    public static void Windows()=>Build(false);
    public static void QA()=>Build(true);

    static void Build(bool qa)
    {
        const string dll="Steamworks/steam_api64.dll";
        using(var sha=SHA256.Create())
        if(BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(dll))).Replace("-","")!=
           "8DE54D32508E216C9135B8BF025749243D44E404C1C22A8E5FE35ACECABE7A9C")
            throw new InvalidDataException("Verify Valve redistributable before changing the pinned hash.");
        var target=NamedBuildTarget.Standalone;
        if(PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Contains("BUNKOON_STEAM_QA"))
            throw new InvalidOperationException("QA define must be build-specific.");
        string name=PlayerSettings.productName,company=PlayerSettings.companyName,version=PlayerSettings.bundleVersion;
        string id=PlayerSettings.GetApplicationIdentifier(target);
        string output=qa?"Builds/SteamQA":"Builds/SteamRelease/5672881";
        if(!qa&&Directory.Exists(output)&&Directory.EnumerateFileSystemEntries(output).Any())
            throw new IOException("Archive the existing SteamRelease folder before rebuilding.");
        Directory.CreateDirectory(output);
        if(File.Exists(output+"/steam_appid.txt"))throw new InvalidOperationException("Remove development AppID override.");
        try
        {
            PlayerSettings.companyName="Bunkoon";
            PlayerSettings.productName="Bunkoon";
            PlayerSettings.bundleVersion="2.0.0";
            PlayerSettings.SetApplicationIdentifier(target,"com.bunkoon.bunkoon");
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{"Assets/Coast/Stage.unity"},locationPathName=output+"/Bunkoon.exe",
                target=BuildTarget.StandaloneWindows64,options=BuildOptions.None,
                extraScriptingDefines=qa?new[]{"BUNKOON_STEAM","BUNKOON_STEAM_QA"}:new[]{"BUNKOON_STEAM"}
            });
            if(result.summary.result!=BuildResult.Succeeded)throw new Exception("Steam build "+result.summary.result);
            File.Copy(dll,output+"/steam_api64.dll",true);
            if(!qa)foreach(string path in Directory.GetDirectories(output,"*DoNotShip*"))
                Directory.Move(path,"Builds/SteamRelease/"+Path.GetFileName(path));
            Debug.Log("BUNKOON_BUILD_OK 5672880 / 5672881 QA="+qa+" bytes="+result.summary.totalSize);
        }
        finally
        {
            PlayerSettings.companyName=company;
            PlayerSettings.productName=name;
            PlayerSettings.bundleVersion=version;
            PlayerSettings.SetApplicationIdentifier(target,id);
        }
    }
}
