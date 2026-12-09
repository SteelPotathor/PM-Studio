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

        // Positions des panneaux, en pixels de référence. Tout ce dont le conseiller a besoin reste à l'écran :
        // à gauche le téléphone et la fiche du client, au centre le chat, à droite les fiches techniques
        // et l'assistant IA, en bas la barre des tâches.
        public static readonly Rect CallRect = new Rect(30, 25, 500, 500);
        // Le bouton « Poser le diagnostic », sous le téléphone : bien en vue pendant tout l'appel.
        public static readonly Rect DiagnoseButtonRect = new Rect(40, 532, 480, 74);
        public static readonly Rect CustomerRect = new Rect(30, 618, 500, 522);
        public static readonly Rect ChatRect = new Rect(545, 25, 700, 1115);
        public static readonly Rect SheetsRect = new Rect(1260, 25, 630, 640);
        public static readonly Rect AssistantRect = new Rect(1260, 680, 630, 460);
        public static readonly Rect TaskbarRect = new Rect(0, 1150, ReferenceWidth, 50);
        // Les fenêtres ouvertes par-dessus le bureau.
        public static readonly Rect DecisionsWindowRect = new Rect(420, 90, 1080, 1040);
        public static readonly Rect OverlayRect = new Rect(460, 150, 1000, 880);

        /// <summary>L'orange de la DA (barres de titre, accents).</summary>
        public static readonly Color Orange = new Color32(214, 112, 1, 255);

        // Ordre de dessin (GUI.depth) : plus petit = devant.
        public const int OverlayDepth = -20;
        public const int AppWindowDepth = -10;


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

        /// <summary>Le fond d'une fenêtre (ChatboxIA.png). À appeler pendant OnGUI.</summary>
        public static GUIStyle PanelStyle(Texture2D panelTexture) => panelTexture
            ? NineSlice(panelTexture, new RectOffset(45, 40, 75, 40), new RectOffset())
            : new GUIStyle(GUI.skin.box);

        /// <summary>Le style des boutons (Bouton.png). À appeler pendant OnGUI.</summary>
        public static GUIStyle ButtonStyle(Texture2D buttonTexture)
        {
            GUIStyle style = buttonTexture
                ? NineSlice(buttonTexture, new RectOffset(32, 22, 30, 26), new RectOffset(14, 14, 8, 10))
                : new GUIStyle(GUI.skin.button) { fontSize = 18 };
            // Bouton.png a une marge transparente (ombre comprise) : l'image déborde du bouton
            // pour que la partie dessinée remplisse exactement la zone cliquable.
            if (buttonTexture) style.overflow = new RectOffset(18, 8, 18, 14);
            style.hover.background = style.normal.background;
            style.active.background = style.normal.background;
            // Texte blanc dans tous les états : lisible sur l'orange du bouton.
            return WhiteText(style);
        }

        // Positions mesurées sur ChatboxIA.png, dont les bords ne sont pas étirés.
        /// <summary>La barre de titre d'une fenêtre dessinée avec PanelStyle.</summary>
        public static Rect TitleBar(Rect panel) => new Rect(panel.x + 51, panel.y + 39, panel.width - 88, 29);

        /// <summary>La zone de contenu d'une fenêtre dessinée avec PanelStyle, sous la barre de titre.</summary>
        public static Rect ContentArea(Rect panel) =>
            new Rect(panel.x + 55, panel.y + 85, panel.width - 100, panel.height - 125);

        /// <summary>
        /// Dessine une fenêtre : le fond, puis le titre écrit sur la barre repeinte
        /// (l'image porte le texte « CHAT IA »).
        /// </summary>
        public static void DrawWindow(Rect panel, string title, GUIStyle panelStyle, Texture2D titleBarTexture, GUIStyle titleStyle)
        {
            GUI.Box(panel, GUIContent.none, panelStyle);
            Rect bar = TitleBar(panel);
            if (titleBarTexture) GUI.DrawTexture(bar, titleBarTexture);
            GUI.Label(bar, title, titleStyle);
        }

        /// <summary>
        /// Arrête les clics sur une zone : à dessiner après le contenu d'une fenêtre, pour que les clics
        /// sur son fond n'atteignent pas les panneaux dessinés derrière.
        /// </summary>
        public static void BlockClicks(Rect area) => GUI.Button(area, GUIContent.none, GUIStyle.none);

        static Texture2D _white, _rowHover, _rowSelected;

        /// <summary>Le texte d'un style en blanc pur, dans tous les états (normal, survol, clic, sélection).</summary>
        public static GUIStyle WhiteText(GUIStyle style)
        {
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = Color.white;
            style.onNormal.textColor = style.onHover.textColor = style.onActive.textColor = style.onFocused.textColor = Color.white;
            return style;
        }

        /// <summary>Fond d'une ligne cliquable survolée : on voit toute la zone de clic.</summary>
        public static Texture2D RowHover => _rowHover ? _rowHover : (_rowHover = SolidTexture(new Color(1f, 1f, 1f, 0.16f)));

        /// <summary>Fond d'une ligne choisie ou en cours : plus sombre, le texte reste blanc.</summary>
        public static Texture2D RowSelected => _rowSelected ? _rowSelected : (_rowSelected = SolidTexture(new Color(0f, 0f, 0f, 0.35f)));
        static GUIStyle _checkStyle;

        /// <summary>Un aplat blanc partagé, à teinter avec GUI.color.</summary>
        public static Texture2D White => _white ? _white : (_white = SolidTexture(Color.white));

        /// <summary>
        /// Une case à cocher dessinée, sans image : un cadre clair, l'intérieur orange et un ✓ quand elle est cochée.
        /// Le clic est géré par l'appelant.
        /// </summary>
        public static void DrawCheckbox(Rect box, bool isChecked)
        {
            if (_checkStyle == null)
                _checkStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _checkStyle.normal.textColor = Color.white;
            _checkStyle.fontSize = Mathf.RoundToInt(box.height * 0.8f);

            Color previous = GUI.color;
            GUI.color = isChecked ? Orange : new Color(1f, 1f, 1f, 0.08f);
            GUI.DrawTexture(box, White);
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            const float line = 2f;
            GUI.DrawTexture(new Rect(box.x, box.y, box.width, line), White);
            GUI.DrawTexture(new Rect(box.x, box.y + box.height - line, box.width, line), White);
            GUI.DrawTexture(new Rect(box.x, box.y, line, box.height), White);
            GUI.DrawTexture(new Rect(box.x + box.width - line, box.y, line, box.height), White);
            GUI.color = previous;
            if (isChecked) GUI.Label(box, "✓", _checkStyle);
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
