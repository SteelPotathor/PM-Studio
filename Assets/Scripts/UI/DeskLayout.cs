using UnityEngine;

namespace PMStudio.UI
{
    /// <summary>
    /// L'écran du conseiller est dessiné pour du 1920 × 1200 (16:10, les proportions de l'écran 3D),
    /// puis affiché sur l'écran 3D (MonitorDisplay) ou, sans lui, sur toute la fenêtre du jeu.
    /// </summary>
    public static class DeskLayout
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1200f;

        // Positions des panneaux, en pixels de référence.
        public static readonly Rect CallRect = new Rect(40, 40, 500, 500);
        public static readonly Rect NotesRect = new Rect(40, 570, 500, 590);
        public static readonly Rect ChatRect = new Rect(580, 40, 1300, 1120);

        /// <summary>
        /// Début de chaque OnGUI qui dessine en coordonnées de référence : sur l'écran 3D s'il y en a un,
        /// sinon sur la fenêtre du jeu. À fermer par EndGUI.
        /// </summary>
        public static void BeginGUI(MonitorDisplay display)
        {
            if (display) display.BeginGUI();
            else ApplyScale();
        }

        public static void EndGUI(MonitorDisplay display)
        {
            if (display) display.EndGUI();
            else GUI.matrix = Matrix4x4.identity;
        }

        // Sans écran 3D : la fenêtre du jeu, avec des bandes si ses proportions diffèrent.
        static void ApplyScale()
        {
            float scale = Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight);
            var offset = new Vector3((Screen.width - ReferenceWidth * scale) / 2f,
                                     (Screen.height - ReferenceHeight * scale) / 2f, 0f);
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1f));
        }

        /// <summary>
        /// Un style dont l'image d'arrière-plan s'étire sans déformer ses bords (découpe en neuf).
        /// </summary>
        /// <param name="border">Largeur des bords à ne pas étirer, en pixels de l'image.</param>
        public static GUIStyle NineSlice(Texture2D background, RectOffset border, RectOffset padding, int fontSize = 18)
        {
            var style = new GUIStyle
            {
                border = border,
                padding = padding,
                fontSize = fontSize,
                alignment = TextAnchor.MiddleCenter,
                richText = true,
                wordWrap = true
            };
            style.normal.background = background;
            style.normal.textColor = Color.white;
            return style;
        }

        /// <summary>Une texture d'une seule couleur, pour un aplat.</summary>
        public static Texture2D SolidTexture(Color color)
        {
            var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
