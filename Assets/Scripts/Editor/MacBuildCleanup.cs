using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Après un build Mac : retire du jeu le serveur d'IA Windows (StreamingAssets/llama, environ 110 Mo),
/// inutile sur Mac, où le serveur est téléchargé au premier lancement.
/// </summary>
public class MacBuildCleanup : IPostprocessBuildWithReport
{
    const string WindowsServerFolder = "llama";

    public int callbackOrder => 0;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.StandaloneOSX) return;

        string folder = Path.Combine(report.summary.outputPath, "Contents", "Resources", "Data", "StreamingAssets",
                                     WindowsServerFolder);
        if (!Directory.Exists(folder)) return;

        Directory.Delete(folder, true);
        Debug.Log($"[Build Mac] Serveur d'IA Windows retiré du jeu : {folder}");
    }
}
