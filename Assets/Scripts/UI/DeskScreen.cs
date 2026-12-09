using PMStudio.IA;
using PMStudio.Jeu;
using UnityEngine;

namespace PMStudio.UI
{
    /// <summary>
    /// Le bureau du conseiller : le fond d'écran, la barre des tâches, et la fiche du client en ligne,
    /// toujours visible pendant l'appel (qui c'est, sa personnalité, son offre).
    /// </summary>
    public class DeskScreen : MonoBehaviour
    {
        // Plus la valeur est grande, plus le dessin est en arrière : le fond passe sous les fenêtres.
        const int BackgroundDepth = 10;
        const string CardTitle = "FICHE CLIENT";

        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;
        [SerializeField] CustomerProfiles profiles;
        [Tooltip("Le déroulé de partie : la fiche ne montre un client que lorsqu'il appelle. Vide : toujours.")]
        [SerializeField] GameSession session;
        [SerializeField] Texture2D wallpaper;
        [Tooltip("Le papier de la fiche client (Notes.png).")]
        [SerializeField] Texture2D notesTexture;
        [Tooltip("Logo imprimé en bas à droite de la fiche (optionnel). Ses proportions sont respectées.")]
        [SerializeField] Texture2D notesLogo;

        // Marges de la zone d'écriture, en fraction de l'image Notes.png : sous les trous de reliure.
        static readonly Rect WritingArea = new Rect(0.09f, 0.13f, 0.85f, 0.83f);
        // Taille et marge du logo, en fraction de la largeur de la fiche.
        const float LogoWidthRatio = 0.2f;
        const float LogoMarginRatio = 0.05f;

        GUIStyle _cardStyle, _cardTitleStyle, _emptyStyle;
        Texture2D _taskbarTexture, _taskbarLine;

        void OnDestroy()
        {
            if (_taskbarTexture) Destroy(_taskbarTexture);
            if (_taskbarLine) Destroy(_taskbarLine);
        }

        void OnGUI()
        {
            GUI.depth = BackgroundDepth;

            // Sans écran 3D, le fond couvre toute la fenêtre, bandes comprises : dessiné avant la mise à l'échelle.
            if (wallpaper && !display)
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), wallpaper, ScaleMode.ScaleAndCrop);

            DeskLayout.BeginGUI(display);
            EnsureStyles();
            if (wallpaper && display)
                GUI.DrawTexture(new Rect(0, 0, DeskLayout.ReferenceWidth, DeskLayout.ReferenceHeight),
                                wallpaper, ScaleMode.ScaleAndCrop);
            DrawTaskbar();
            DrawCustomerCard();
            DeskLayout.EndGUI(display);
        }

        void DrawTaskbar()
        {
            Rect bar = DeskLayout.TaskbarRect;
            GUI.DrawTexture(bar, _taskbarTexture);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width, 3), _taskbarLine);
        }

        void DrawCustomerCard()
        {
            Rect slot = DeskLayout.CustomerRect;
            Rect card = slot;
            if (notesTexture)
            {
                // L'image garde ses proportions (les trous de reliure resteraient ronds), centrée dans sa place.
                float width = Mathf.Min(slot.width, slot.height * notesTexture.width / notesTexture.height);
                card = new Rect(slot.center.x - width / 2f, slot.y, width, slot.height);
                GUI.DrawTexture(card, notesTexture, ScaleMode.StretchToFill);
            }

            var writing = new Rect(card.x + card.width * WritingArea.x, card.y + card.height * WritingArea.y,
                                   card.width * WritingArea.width, card.height * WritingArea.height);
            if (notesLogo)
            {
                float logoWidth = card.width * LogoWidthRatio;
                float logoHeight = logoWidth * notesLogo.height / notesLogo.width;
                float margin = card.width * LogoMarginRatio;
                var logo = new Rect(card.xMax - margin - logoWidth, card.yMax - margin - logoHeight, logoWidth, logoHeight);
                GUI.DrawTexture(logo, notesLogo, ScaleMode.ScaleToFit);
                writing.yMax = Mathf.Min(writing.yMax, logo.yMin - margin / 2f);
            }

            GUI.Label(new Rect(writing.x, writing.y, writing.width, 34), CardTitle, _cardTitleStyle);
            var body = new Rect(writing.x, writing.y + 42, writing.width, writing.height - 42);

            bool showCustomer = profiles && profiles.HasProfile && (!session || session.HasCustomer);
            if (showCustomer) GUI.Label(body, profiles.CurrentCard, _cardStyle);
            else GUI.Label(body, "<i>Aucun client en ligne.</i>", _emptyStyle);
        }

        void EnsureStyles()
        {
            if (_cardStyle != null) return;

            var ink = new Color(0.2f, 0.17f, 0.15f);
            // Style neuf, sans fond : on écrit sur le papier.
            _cardStyle = new GUIStyle { fontSize = 19, wordWrap = true, richText = true, alignment = TextAnchor.UpperLeft };
            _cardStyle.normal.textColor = ink;
            _emptyStyle = new GUIStyle(_cardStyle);
            _emptyStyle.normal.textColor = new Color(ink.r, ink.g, ink.b, 0.6f);
            _cardTitleStyle = new GUIStyle(_cardStyle) { fontSize = 22, fontStyle = FontStyle.Bold };
            _cardTitleStyle.normal.textColor = DeskLayout.Orange;

            _taskbarTexture = DeskLayout.SolidTexture(new Color(0.08f, 0.08f, 0.08f, 0.92f));
            _taskbarLine = DeskLayout.SolidTexture(DeskLayout.Orange);
        }
    }
}
