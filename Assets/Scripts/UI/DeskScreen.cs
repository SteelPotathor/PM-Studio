using UnityEngine;

namespace PMStudio.UI
{
    /// <summary>
    /// Le bureau du conseiller : le fond d'écran, derrière tout le reste, et un bloc-notes
    /// où le joueur écrit ce qu'il veut retenir pendant l'appel.
    /// </summary>
    public class DeskScreen : MonoBehaviour
    {
        // Plus la valeur est grande, plus le dessin est en arrière : le fond passe sous les fenêtres.
        const int BackgroundDepth = 10;

        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;
        [SerializeField] Texture2D wallpaper;
        [SerializeField] Texture2D notesTexture;
        [Tooltip("Logo imprimé en bas à droite du bloc-notes (optionnel). Ses proportions sont respectées.")]
        [SerializeField] Texture2D notesLogo;

        // Marges de la zone d'écriture, en fraction de l'image Notes.png : sous les trous de reliure.
        static readonly Rect NotesWritingArea = new Rect(0.09f, 0.14f, 0.85f, 0.82f);
        // Taille et marge du logo, en fraction de la largeur du bloc-notes.
        const float LogoWidthRatio = 0.22f;
        const float LogoMarginRatio = 0.05f;

        string _notes = "";
        GUIStyle _notesStyle;

        void OnGUI()
        {
            GUI.depth = BackgroundDepth;

            // Sans écran 3D, le fond couvre toute la fenêtre, bandes comprises : dessiné avant la mise à l'échelle.
            if (wallpaper && !display)
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), wallpaper, ScaleMode.ScaleAndCrop);

            DeskLayout.BeginGUI(display);
            if (wallpaper && display)
                GUI.DrawTexture(new Rect(0, 0, DeskLayout.ReferenceWidth, DeskLayout.ReferenceHeight),
                                wallpaper, ScaleMode.ScaleAndCrop);
            DrawNotes();
            DeskLayout.EndGUI(display);
        }

        void DrawNotes()
        {
            if (!notesTexture) return;
            EnsureStyles();

            // L'image garde ses proportions (les trous resteraient ronds), centrée dans sa place.
            Rect slot = DeskLayout.NotesRect;
            float width = slot.height * notesTexture.width / notesTexture.height;
            var notes = new Rect(slot.center.x - width / 2f, slot.y, width, slot.height);
            GUI.DrawTexture(notes, notesTexture, ScaleMode.StretchToFill);

            var writing = new Rect(notes.x + notes.width * NotesWritingArea.x, notes.y + notes.height * NotesWritingArea.y,
                                   notes.width * NotesWritingArea.width, notes.height * NotesWritingArea.height);

            if (notesLogo)
            {
                float logoWidth = notes.width * LogoWidthRatio;
                float logoHeight = logoWidth * notesLogo.height / notesLogo.width;
                float margin = notes.width * LogoMarginRatio;
                var logo = new Rect(notes.xMax - margin - logoWidth, notes.yMax - margin - logoHeight, logoWidth, logoHeight);
                GUI.DrawTexture(logo, notesLogo, ScaleMode.ScaleToFit);
                // Le texte s'arrête au-dessus du logo, pour ne pas écrire dessus.
                writing.yMax = Mathf.Min(writing.yMax, logo.yMin - margin / 2f);
            }

            _notes = GUI.TextArea(writing, _notes, _notesStyle);
        }

        void EnsureStyles()
        {
            if (_notesStyle != null) return;

            // Style neuf, sans fond (celui du skin garde ses images haute résolution) : on écrit sur le papier.
            _notesStyle = new GUIStyle { fontSize = 18, wordWrap = true, padding = new RectOffset(4, 4, 4, 4) };
            _notesStyle.normal.textColor = _notesStyle.hover.textColor =
                _notesStyle.focused.textColor = _notesStyle.active.textColor = new Color(0.2f, 0.17f, 0.15f);
        }
    }
}
