using System;
using UnityEngine;

namespace PMStudio.IA
{
    /// <summary>Le système sur lequel tourne le jeu : le serveur d'IA et la voix ne sont pas les mêmes sous Mac.</summary>
    static class Platform
    {
        public static bool IsMac =>
            Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;

        // Puce Apple (M1, M2...) : le serveur d'IA y tourne en natif, accéléré par Metal.
        public static bool IsAppleSilicon =>
            IsMac && SystemInfo.processorType.IndexOf("Apple", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
