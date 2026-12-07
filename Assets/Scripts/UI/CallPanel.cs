using PMStudio.IA;
using UnityEngine;

namespace PMStudio.UI
{
    /// <summary>
    /// Le téléphone du conseiller : un client appelle, le joueur décroche, puis raccroche.
    /// Après avoir raccroché, le client suivant appelle au bout de quelques secondes.
    /// </summary>
    public class CallPanel : MonoBehaviour
    {
        [SerializeField] ChatWindow chat;
        [SerializeField] CustomerProfiles profiles;
        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;

        [Header("Habillage")]
        [SerializeField] Texture2D panelTexture;
        [SerializeField] Texture2D callerIcon;
        [SerializeField] Texture2D pickUpTexture;
        [SerializeField] Texture2D hangUpTexture;

        [Tooltip("Temps entre un appel terminé et l'appel suivant.")]
        [SerializeField, Min(0f)] float secondsBeforeNextCall = 3f;

        // Positions mesurées sur Appel.png (526 × 527), ramenées au panneau de 500 × 500.
        static readonly Rect ScreenArea = new Rect(52, 69, 400, 316);
        static readonly Rect GreenLight = new Rect(399, 45, 28, 7);
        static readonly Rect RedLight = new Rect(430, 45, 28, 7);
        const float ButtonSize = 76f;
        const float ButtonsCenterY = 438f;

        GUIStyle _nameStyle, _statusStyle, _roundButtonStyle;
        Texture2D _dimTexture;
        float _callStartTime;
        float _nextCallTime;

        bool IsRinging => !chat.InCall && Time.time >= _nextCallTime;

        void OnDestroy()
        {
            if (_dimTexture) Destroy(_dimTexture);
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

            DrawScreen(Offset(panel, ScreenArea));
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

            if (callerIcon)
            {
                const float iconSize = 150f;
                GUI.DrawTexture(new Rect(screen.center.x - iconSize / 2f, screen.y + 40, iconSize, iconSize),
                                callerIcon, ScaleMode.ScaleToFit);
            }

            bool showCaller = chat.InCall || IsRinging;
            GUI.Label(new Rect(screen.x, screen.y + 205, screen.width, 34), showCaller ? caller : "", _nameStyle);
            GUI.Label(new Rect(screen.x, screen.y + 245, screen.width, 30), status, _statusStyle);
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
                chat.StartCall();
            }

            GUI.enabled = chat.InCall;
            if (GUI.Button(hangUp, new GUIContent(hangUpTexture, "Raccrocher"), _roundButtonStyle))
                HangUp();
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
        }

        static Rect Offset(Rect panel, Rect local) =>
            new Rect(panel.x + local.x, panel.y + local.y, local.width, local.height);
    }
}
