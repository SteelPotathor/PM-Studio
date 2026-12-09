using PMStudio.IA;
using PMStudio.Jeu;
using UnityEngine;

namespace PMStudio.UI
{
    /// <summary>
    /// Le téléphone du conseiller : un client appelle, le joueur décroche, puis raccroche.
    /// Pendant une partie (GameSession), c'est elle qui fait sonner le téléphone et termine les appels,
    /// et l'écran du téléphone montre l'humeur du client (un smiley), sa jauge de patience, et une bulle
    /// verte ou rouge après chaque réplique du conseiller (le retour immédiat).
    /// Sans GameSession, le client suivant appelle quelques secondes après avoir raccroché.
    /// </summary>
    public class CallPanel : MonoBehaviour
    {
        [SerializeField] ChatWindow chat;
        [SerializeField] CustomerProfiles profiles;
        [Tooltip("Le déroulé de partie. Vide : les clients s'enchaînent sans fin, pour les tests.")]
        [SerializeField] GameSession session;
        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;

        [Header("Habillage")]
        [SerializeField] Texture2D panelTexture;
        [SerializeField] Texture2D callerIcon;
        [SerializeField] Texture2D pickUpTexture;
        [SerializeField] Texture2D hangUpTexture;
        [Tooltip("Les 5 humeurs du client pendant les appels avec l'assistant IA, de 1 (excédé) à 5 (ravi). Vide : l'icône d'appel reste affichée.")]
        [SerializeField] Texture2D[] moodTextures = new Texture2D[5];

        [Tooltip("Temps entre un appel terminé et l'appel suivant (sans GameSession).")]
        [SerializeField, Min(0f)] float secondsBeforeNextCall = 3f;

        // Positions mesurées sur Appel.png (526 × 527), ramenées au panneau de 500 × 500.
        static readonly Rect ScreenArea = new Rect(52, 69, 400, 316);
        static readonly Rect GreenLight = new Rect(399, 45, 28, 7);
        static readonly Rect RedLight = new Rect(430, 45, 28, 7);
        const float ButtonSize = 76f;
        const float ButtonsCenterY = 438f;
        // La jauge de patience, en bas de l'écran du téléphone.
        const float GaugeTop = 282f;
        const float GaugeHeight = 26f;
        const float GaugeMargin = 24f;

        // Les bulles de retour, en haut de l'écran du téléphone, au-dessus du smiley.
        const float BubbleTop = 8f;
        const float BubbleHeight = 30f;
        const float BubbleGap = 4f;
        const float BubbleMargin = 50f;
        // Pendant l'appel, le smiley laisse la place aux bulles au-dessus de lui.
        const float MoodTop = 76f;
        const float MoodSize = 118f;

        GUIStyle _nameStyle, _statusStyle, _roundButtonStyle, _bubbleStyle;
        Texture2D _dimTexture, _goodBubble, _badBubble;
        float _callStartTime;
        float _nextCallTime;

        bool IsRinging => session ? session.IsRinging && !chat.InCall : !chat.InCall && Time.time >= _nextCallTime;

        void OnDestroy()
        {
            if (_dimTexture) Destroy(_dimTexture);
            if (_goodBubble) Destroy(_goodBubble);
            if (_badBubble) Destroy(_badBubble);
        }

        void OnGUI()
        {
            if (!chat) return;
            DeskLayout.BeginGUI(display);
            EnsureStyles();

            Rect panel = DeskLayout.CallRect;
            if (panelTexture) GUI.DrawTexture(panel, panelTexture, ScaleMode.StretchToFill);

            // Voyant vert pendant l'appel, rouge sinon : l'autre est assombri.
            GUI.DrawTexture(Offset(panel, chat.InCall ? RedLight : GreenLight), _dimTexture);

            Rect screen = Offset(panel, ScreenArea);
            DrawScreen(screen);
            if (session && session.InCall)
            {
                DrawPatience(screen);
                DrawBubbles(screen);
            }
            DrawButtons(panel);
            DeskLayout.EndGUI(display);
        }

        void DrawScreen(Rect screen)
        {
            string caller = profiles && profiles.CurrentName != null ? profiles.CurrentName : "Client";
            string status;
            if (chat.InCall)
            {
                int seconds = Mathf.FloorToInt(Time.time - _callStartTime);
                status = $"En ligne  {seconds / 60:00}:{seconds % 60:00}";
            }
            else if (IsRinging)
            {
                // Clignote une seconde sur deux pour attirer l'œil.
                status = Mathf.FloorToInt(Time.time * 2f) % 2 == 0 ? "Appel entrant..." : "";
                if (!chat.CanStartCall) status = "Préparation de l'IA...";
            }
            else
            {
                status = "Appel terminé";
            }

            Texture2D mood = MoodTexture();
            if (mood)
                GUI.DrawTexture(new Rect(screen.center.x - MoodSize / 2f, screen.y + MoodTop, MoodSize, MoodSize),
                                mood, ScaleMode.ScaleToFit);
            else if (callerIcon)
            {
                // Pendant un appel, l'icône descend comme le smiley : les bulles de retour passent au-dessus.
                bool inCall = session && session.InCall;
                float iconSize = inCall ? MoodSize : 150f;
                float iconTop = inCall ? MoodTop : 40f;
                GUI.DrawTexture(new Rect(screen.center.x - iconSize / 2f, screen.y + iconTop, iconSize, iconSize),
                                callerIcon, ScaleMode.ScaleToFit);
            }

            bool showCaller = chat.InCall || IsRinging;
            GUI.Label(new Rect(screen.x, screen.y + 205, screen.width, 34), showCaller ? caller : "", _nameStyle);
            GUI.Label(new Rect(screen.x, screen.y + 245, screen.width, 30), status, _statusStyle);
        }

        // La jauge se vide de droite à gauche, et passe du vert au rouge.
        void DrawPatience(Rect screen)
        {
            var frame = new Rect(screen.x + GaugeMargin, screen.y + GaugeTop, screen.width - 2f * GaugeMargin, GaugeHeight);
            float value = Mathf.Clamp01(session.Patience);

            Color previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            GUI.DrawTexture(frame, DeskLayout.White);
            GUI.color = Color.Lerp(new Color(0.9f, 0.25f, 0.2f), new Color(0.35f, 0.85f, 0.35f), value);
            GUI.DrawTexture(new Rect(frame.x, frame.y, frame.width * value, frame.height), DeskLayout.White);
            GUI.color = previous;
        }

        // Le smiley de l'humeur : un outil de l'assistant, seulement pendant les appels avec l'IA.
        Texture2D MoodTexture()
        {
            if (!session || !session.CallHasAssistant || moodTextures == null) return null;
            int index = session.Mood - 1;
            return index >= 0 && index < moodTextures.Length ? moodTextures[index] : null;
        }

        // Le retour immédiat : une bulle par effet de la réplique (« + Question utile », « − Ton sec »),
        // la plus récente en bas, qui s'efface en fondu.
        void DrawBubbles(Rect screen)
        {
            float y = screen.y + BubbleTop;
            Color previous = GUI.color;
            foreach (var shown in session.VisibleBubbles)
            {
                GUI.color = new Color(1f, 1f, 1f, shown.Value);
                var rect = new Rect(screen.x + BubbleMargin, y, screen.width - 2f * BubbleMargin, BubbleHeight);
                GUI.DrawTexture(rect, shown.Key.Positive ? _goodBubble : _badBubble);
                GUI.Label(rect, shown.Key.Text, _bubbleStyle);
                y += BubbleHeight + BubbleGap;
            }
            GUI.color = previous;
        }

        void DrawButtons(Rect panel)
        {
            float y = panel.y + ButtonsCenterY - ButtonSize / 2f;
            var pickUp = new Rect(panel.x + panel.width * 0.32f - ButtonSize / 2f, y, ButtonSize, ButtonSize);
            var hangUp = new Rect(panel.x + panel.width * 0.68f - ButtonSize / 2f, y, ButtonSize, ButtonSize);

            GUI.enabled = IsRinging && chat.CanStartCall;
            if (GUI.Button(pickUp, new GUIContent(pickUpTexture, "Décrocher"), _roundButtonStyle))
            {
                _callStartTime = Time.time;
                if (session) session.PickUp();
                else chat.StartCall();
            }

            GUI.enabled = chat.InCall;
            if (GUI.Button(hangUp, new GUIContent(hangUpTexture, "Raccrocher"), _roundButtonStyle))
            {
                if (session) session.HangUpByPlayer();
                else HangUp();
            }
            GUI.enabled = true;
        }

        void HangUp()
        {
            chat.EndCall();
            // Le client suivant est choisi tout de suite, pour que son nom s'affiche quand il appelle.
            if (profiles && profiles.Count > 1) profiles.SelectRandom();
            _nextCallTime = Time.time + secondsBeforeNextCall;
        }

        void EnsureStyles()
        {
            if (_nameStyle != null) return;

            _nameStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter, fontSize = 24, fontStyle = FontStyle.Bold
            };
            _nameStyle.normal.textColor = Color.white;
            _statusStyle = new GUIStyle(_nameStyle) { fontSize = 18, fontStyle = FontStyle.Normal };
            _statusStyle.normal.textColor = new Color(0.75f, 0.75f, 0.75f);
            // Bouton sans fond : l'image ronde est tout le bouton.
            _roundButtonStyle = new GUIStyle { imagePosition = ImagePosition.ImageOnly };
            _dimTexture = DeskLayout.SolidTexture(new Color(0f, 0f, 0f, 0.65f));
            _bubbleStyle = new GUIStyle(_nameStyle) { fontSize = 18 };
            _goodBubble = DeskLayout.SolidTexture(new Color(0.18f, 0.55f, 0.25f, 0.92f));
            _badBubble = DeskLayout.SolidTexture(new Color(0.72f, 0.2f, 0.16f, 0.92f));
        }

        static Rect Offset(Rect panel, Rect local) =>
            new Rect(panel.x + local.x, panel.y + local.y, local.width, local.height);
    }
}
