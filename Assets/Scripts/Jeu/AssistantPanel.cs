using System.Linq;
using PMStudio.UI;
using UnityEngine;

namespace PMStudio.Jeu
{
    /// <summary>
    /// La fenêtre de l'assistant IA, à part du chat. En haut, la fiche qu'il suit ; au milieu, dans un encadré,
    /// la prochaine question ou étape, prise dans la fiche ; en bas, où en est l'appel : les étapes faites, avec le texte
    /// court écrit pour chacune dans situations.txt.
    /// Un onglet garde les notes du joueur. Dans l'appel sans assistant, seules les notes sont disponibles.
    /// </summary>
    public class AssistantPanel : MonoBehaviour
    {
        const string Title = "ASSISTANT IA";
        const string DisabledTitle = "ASSISTANT IA · DÉSACTIVÉ";
        const float TabHeight = 40f;
        const int MaxDoneShown = 4;

        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;
        [Tooltip("Le logiciel Fiches techniques, où ouvrir la fiche suivie.")]
        [SerializeField] SheetLibrary sheets;

        [Header("Habillage")]
        [SerializeField] Texture2D panelTexture;
        [SerializeField] Texture2D buttonTexture;

        bool _enabled;
        bool _showNotes;
        bool _busy;
        bool _explain;
        string _opening = "";
        string _notes = "";
        Vector2 _scroll;

        GUIStyle _panelStyle, _buttonStyle, _titleStyle, _textStyle, _hintStyle, _notesStyle,
                 _boxStyle, _boxLabelStyle, _boxTextStyle, _headingStyle;
        Texture2D _titleBarTexture, _disabledBarTexture, _boxTexture;

        /// <summary>L'avancement de la fiche suivie : la prochaine étape en est tirée. Null avant que le client ait parlé.</summary>
        internal SheetProgress Progress { get; set; }

        /// <summary>Vrai pendant un appel avec l'assistant. Faux : la fenêtre ne garde que les notes.</summary>
        public void SetAssistantEnabled(bool enabled)
        {
            _enabled = enabled;
            _showNotes = !enabled;
        }

        /// <summary>Niveau facile : l'assistant dit à quoi sert la prochaine étape.</summary>
        public void SetExplain(bool explain) => _explain = explain;

        /// <summary>Ce que l'encadré propose avant que le client ait expliqué son problème.</summary>
        public void SetOpening(string text) => _opening = text ?? "";

        /// <summary>Un nouvel appel commence : plus de fiche suivie, plus de résumé, notes vides.</summary>
        public void Clear()
        {
            Progress = null;
            _notes = "";
            _busy = false;
            _scroll = Vector2.zero;
        }

        /// <summary>Vrai pendant que l'assistant analyse la dernière réponse du client.</summary>
        public void SetBusy(bool busy) => _busy = busy;

        void OnDestroy()
        {
            if (_titleBarTexture) Destroy(_titleBarTexture);
            if (_disabledBarTexture) Destroy(_disabledBarTexture);
            if (_boxTexture) Destroy(_boxTexture);
        }

        void OnGUI()
        {
            DeskLayout.BeginGUI(display);
            EnsureStyles();

            Rect panel = DeskLayout.AssistantRect;
            DeskLayout.DrawWindow(panel, _enabled ? Title : DisabledTitle, _panelStyle,
                                  _enabled ? _titleBarTexture : _disabledBarTexture, _titleStyle);
            GUILayout.BeginArea(DeskLayout.ContentArea(panel));
            if (_enabled) DrawTabs();
            if (_showNotes) DrawNotes();
            else DrawRecommendations();
            GUILayout.EndArea();
            DeskLayout.EndGUI(display);
        }

        void DrawTabs()
        {
            GUILayout.BeginHorizontal();
            if (Tab("Recommandations", !_showNotes)) _showNotes = false;
            if (Tab("Mes notes", _showNotes)) _showNotes = true;
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }

        // L'onglet actif reste net, l'autre s'estompe.
        bool Tab(string label, bool active)
        {
            Color previous = GUI.color;
            if (!active) GUI.color = new Color(1f, 1f, 1f, 0.5f);
            bool clicked = GUILayout.Button(label, _buttonStyle, GUILayout.Height(TabHeight));
            GUI.color = previous;
            return clicked;
        }

        void DrawRecommendations()
        {
            if (Progress != null)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Fiche suivie : <b>" + Progress.Sheet.titre + "</b>", _textStyle);
                if (sheets && GUILayout.Button("Ouvrir", _buttonStyle, GUILayout.Width(100), GUILayout.Height(TabHeight)))
                    sheets.Open(Progress.Sheet.titre);
                GUILayout.EndHorizontal();
            }

            DrawNextStepBox();

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            if (_busy) GUILayout.Label("<i>L'assistant analyse la réponse du client…</i>", _hintStyle);
            DrawDoneSteps();
            GUILayout.EndScrollView();
        }

        // La prochaine étape : la première ni reconnue par l'IA ni cochée à la main par le joueur.
        int NextIndex() => sheets ? sheets.NextUnchecked(Progress.Sheet) : Progress.NextIndex;

        // L'encadré : ce qu'il faut demander ou faire maintenant, pris dans la fiche suivie.
        void DrawNextStepBox()
        {
            string label;
            string text;
            string why = null;
            if (Progress == null)
            {
                label = "POUR COMMENCER";
                text = _opening;
            }
            else if (NextIndex() < 0)
            {
                label = "TOUTES LES ÉTAPES SONT FAITES";
                text = "Récapitulez, demandez s'il y a autre chose, puis concluez poliment l'appel.";
            }
            else
            {
                int index = NextIndex();
                SheetStep step = Progress.Sheet.Steps[index];
                int number = index + 1;
                label = (step.IsQuestion ? "PROCHAINE QUESTION" : "PROCHAINE ÉTAPE") + $"  ·  {number}/{Progress.Sheet.Steps.Count}";
                text = step.IsTool ? step.Text + "\n<size=17>→ bouton « Faire » dans la fiche technique</size>" : step.Text;
                why = step.IsQuestion
                    ? $"Pourquoi : cette question aide à reconnaître « {Progress.Sheet.titre} »."
                    : "Pourquoi : c'est l'étape suivante de la fiche, une fois la cause reconnue.";
            }

            GUILayout.Space(4);
            GUILayout.BeginVertical(_boxStyle);
            GUILayout.Label(label, _boxLabelStyle);
            GUILayout.Label(text, _boxTextStyle);
            if (_explain && why != null) GUILayout.Label(why, _hintStyle);
            GUILayout.EndVertical();
            GUILayout.Space(6);
        }

        // « Où on en est » : les dernières étapes faites de la fiche suivie, telles qu'écrites dans la fiche.
        void DrawDoneSteps()
        {
            if (Progress == null || Progress.DoneCount == 0) return;
            GUILayout.Label("Où on en est", _headingStyle);
            var done = Enumerable.Range(0, Progress.Sheet.Steps.Count).Where(Progress.IsDone).ToList();
            foreach (int i in done.Skip(Mathf.Max(0, done.Count - MaxDoneShown)))
                GUILayout.Label("✓  " + Progress.Sheet.Steps[i].Label, _textStyle);
        }

        void DrawNotes()
        {
            if (!_enabled)
                GUILayout.Label("Pas d'assistant pour cet appel. Notez ici ce que vous voulez retenir.", _hintStyle);
            _notes = GUILayout.TextArea(_notes, _notesStyle, GUILayout.ExpandHeight(true));
        }

        void EnsureStyles()
        {
            if (_panelStyle != null) return;

            _panelStyle = DeskLayout.PanelStyle(panelTexture);
            _buttonStyle = DeskLayout.ButtonStyle(buttonTexture);
            _textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = 18 };
            _textStyle.normal.textColor = Color.white;
            _hintStyle = new GUIStyle(_textStyle) { fontSize = 16 };
            _hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.7f);
            _headingStyle = new GUIStyle(_textStyle) { fontStyle = FontStyle.Bold, fontSize = 17 };
            _headingStyle.normal.textColor = new Color(1f, 0.7f, 0.35f);
            _titleStyle = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 20 };
            _notesStyle = new GUIStyle(GUI.skin.textArea) { fontSize = 18, wordWrap = true };

            // L'encadré de la prochaine étape : un fond orange translucide, pour qu'on le trouve d'un coup d'œil.
            _boxTexture = DeskLayout.SolidTexture(new Color(0.84f, 0.44f, 0f, 0.35f));
            _boxStyle = new GUIStyle { padding = new RectOffset(14, 14, 10, 12), margin = new RectOffset(0, 0, 4, 4) };
            _boxStyle.normal.background = _boxTexture;
            _boxLabelStyle = new GUIStyle(_textStyle) { fontStyle = FontStyle.Bold, fontSize = 15 };
            _boxLabelStyle.normal.textColor = new Color(1f, 0.8f, 0.55f);
            _boxTextStyle = new GUIStyle(_textStyle) { fontStyle = FontStyle.Bold, fontSize = 21 };

            _titleBarTexture = DeskLayout.SolidTexture(DeskLayout.Orange);
            _disabledBarTexture = DeskLayout.SolidTexture(new Color(0.35f, 0.35f, 0.35f));
        }
    }
}
