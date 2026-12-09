using System;
using System.Collections.Generic;
using System.Linq;
using PMStudio.UI;
using UnityEngine;

namespace PMStudio.Jeu
{
    /// <summary>
    /// Le logiciel Fiches techniques, ouvert en permanence : toutes les fiches, rangées par thème. Chaque fiche nomme
    /// une cause et donne ses étapes dans l'ordre : les questions pour la reconnaître, puis ce qu'il faut faire.
    /// Chaque étape a une case à cocher : le joueur suit lui-même où il en est, avec ou sans assistant.
    /// Pendant un appel avec l'assistant, la fiche qu'il suit se coche aussi toute seule (étapes reconnues par l'IA),
    /// l'étape en cours est mise en avant, et « Suivre cette fiche » fait changer l'assistant de fiche.
    /// Les cases cochées à la main ne comptent pas dans le bilan : seul ce qui a été dit au client compte.
    /// </summary>
    public class SheetLibrary : MonoBehaviour
    {
        const string Title = "FICHES TECHNIQUES";
        const string RecommendedMark = "★ ";
        const float ButtonHeight = 42f;
        const float CheckboxSize = 28f;
        const float ActionButtonWidth = 96f;
        const float ActionButtonHeight = 36f;
        const float ItemHeight = 36f;

        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;

        [Header("Habillage")]
        [SerializeField] Texture2D panelTexture;
        [SerializeField] Texture2D buttonTexture;

        TechSheet[] _sheets = new TechSheet[0];
        TechSheet _open;
        string _recommended;
        Vector2 _listScroll, _sheetScroll;
        // Les cases cochées à la main, fiche par fiche, pour l'appel en cours.
        readonly Dictionary<TechSheet, SheetProgress> _manual = new Dictionary<TechSheet, SheetProgress>();
        // Les actions faites avec le bouton « Faire », fiche par fiche, pour l'appel en cours.
        readonly Dictionary<TechSheet, SheetProgress> _performed = new Dictionary<TechSheet, SheetProgress>();

        GUIStyle _panelStyle, _buttonStyle, _titleStyle, _themeStyle, _itemStyle, _textStyle, _hintStyle,
                 _sheetTitleStyle, _stepStyle, _doneStyle, _currentStyle, _doneLabelStyle;
        Texture2D _titleBarTexture;

        /// <summary>Le joueur demande à l'assistant de suivre une autre fiche (son titre).</summary>
        public event Action<string> FollowRequested;

        /// <summary>
        /// Le joueur a fait une action de fiche (bouton « Faire » : un test à distance, une modification du dossier...).
        /// Une action ne se fait pas en parlant au client : ce bouton est la seule façon de la faire.
        /// </summary>
        internal event Action<TechSheet, int> ActionDone;

        /// <summary>Vrai pendant un appel : les boutons « Faire » répondent.</summary>
        public bool ActionsEnabled { get; set; }

        /// <summary>L'avancement de la fiche suivie par l'assistant. Null : pas d'assistant dans cet appel.</summary>
        internal SheetProgress Progress { get; set; }

        /// <summary>Les fiches à proposer (voir SituationText).</summary>
        internal void SetSheets(TechSheet[] sheets) => _sheets = sheets ?? new TechSheet[0];

        /// <summary>Ouvre une fiche par son titre. Sans effet si elle n'existe pas.</summary>
        public void Open(string title)
        {
            TechSheet sheet = _sheets.FirstOrDefault(s => s.titre == title);
            if (sheet == null) return;
            _open = sheet;
            _sheetScroll = Vector2.zero;
        }

        /// <summary>La fiche conseillée par l'assistant, marquée d'une étoile dans la liste. Null : aucune.</summary>
        public void SetRecommended(string title) => _recommended = title;

        /// <summary>Un nouvel appel commence : retour à la liste, plus de fiche conseillée ni suivie.</summary>
        public void ResetForCall()
        {
            _open = null;
            _recommended = null;
            Progress = null;
            _manual.Clear();
            _performed.Clear();
            ActionsEnabled = false;
            _listScroll = Vector2.zero;
        }

        SheetProgress Manual(TechSheet sheet)
        {
            if (!_manual.TryGetValue(sheet, out SheetProgress progress))
                _manual[sheet] = progress = new SheetProgress(sheet);
            return progress;
        }

        /// <summary>Vrai si l'étape est cochée : à la main, ou par l'assistant dans la fiche qu'il suit.</summary>
        internal bool IsChecked(TechSheet sheet, int index) =>
            (Progress != null && Progress.Sheet == sheet && Progress.IsDone(index)) ||
            (_manual.TryGetValue(sheet, out SheetProgress manual) && manual.IsDone(index));

        /// <summary>La première étape pas encore cochée de la fiche, ou -1 si tout est coché.</summary>
        internal int NextUnchecked(TechSheet sheet)
        {
            for (int i = 0; i < sheet.Steps.Count; i++)
                if (!IsChecked(sheet, i)) return i;
            return -1;
        }

        void OnDestroy()
        {
            if (_titleBarTexture) Destroy(_titleBarTexture);
        }

        void OnGUI()
        {
            DeskLayout.BeginGUI(display);
            EnsureStyles();

            Rect panel = DeskLayout.SheetsRect;
            DeskLayout.DrawWindow(panel, Title, _panelStyle, _titleBarTexture, _titleStyle);
            GUILayout.BeginArea(DeskLayout.ContentArea(panel));
            if (_open != null) DrawSheet(_open);
            else DrawList();
            GUILayout.EndArea();
            DeskLayout.EndGUI(display);
        }

        void DrawList()
        {
            GUILayout.Label("Posez des questions au client, puis ouvrez la fiche de la cause qui correspond.", _hintStyle);
            GUILayout.Space(6);
            _listScroll = GUILayout.BeginScrollView(_listScroll, GUILayout.ExpandHeight(true));
            foreach (var theme in _sheets.GroupBy(s => s.theme))
            {
                GUILayout.Label(theme.Key, _themeStyle);
                foreach (TechSheet sheet in theme)
                {
                    string label = (sheet.titre == _recommended ? RecommendedMark : "•  ") + sheet.titre;
                    if (GUILayout.Button(label, _itemStyle, GUILayout.ExpandWidth(true), GUILayout.MinHeight(ItemHeight)))
                        Open(sheet.titre);
                }
                GUILayout.Space(8);
            }
            GUILayout.EndScrollView();
        }

        void DrawSheet(TechSheet sheet)
        {
            bool followed = Progress != null && Progress.Sheet == sheet;

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("◀  Toutes les fiches", _buttonStyle, GUILayout.Width(240), GUILayout.Height(ButtonHeight)))
            {
                _open = null;
                GUILayout.EndHorizontal();
                return;
            }
            GUILayout.FlexibleSpace();
            // Pendant un appel avec l'assistant, le joueur peut lui faire suivre la fiche qu'il juge bonne.
            if (Progress != null && !followed &&
                GUILayout.Button("Suivre cette fiche", _buttonStyle, GUILayout.Width(240), GUILayout.Height(ButtonHeight)))
                FollowRequested?.Invoke(sheet.titre);
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            _sheetScroll = GUILayout.BeginScrollView(_sheetScroll, GUILayout.ExpandHeight(true));
            string mark = sheet.titre == _recommended ? RecommendedMark : "";
            GUILayout.Label(mark + sheet.titre, _sheetTitleStyle);
            int checkedCount = Enumerable.Range(0, sheet.Steps.Count).Count(i => IsChecked(sheet, i));
            GUILayout.Label($"{sheet.theme}{(followed ? " · suivie par l'assistant" : "")} · {checkedCount}/{sheet.Steps.Count} étapes cochées",
                            _hintStyle);
            GUILayout.Space(8);

            int next = NextUnchecked(sheet);
            for (int i = 0; i < sheet.Steps.Count; i++) DrawStep(sheet, i, followed, followed && i == next);

            GUILayout.Space(6);
            GUILayout.Label(next < 0
                ? "<b>Toutes les étapes sont cochées :</b> récapitulez, puis concluez l'appel."
                : followed
                    ? "<i>L'assistant coche les étapes qu'il reconnaît. Cochez vous-même celles qu'il aurait manquées.</i>"
                    : "<i>Cochez les étapes au fur et à mesure. Pour une action, cliquez sur « Faire ».</i>", _hintStyle);
            GUILayout.EndScrollView();
        }

        // Une étape : sa case à cocher, puis son texte. Un clic sur l'une ou l'autre coche ou décoche.
        // Une étape cochée par l'assistant reste cochée : c'est ce qui a été dit au client.
        void DrawStep(TechSheet sheet, int index, bool followed, bool current)
        {
            SheetStep step = sheet.Steps[index];
            bool byAssistant = followed && Progress.IsDone(index);
            bool isChecked = IsChecked(sheet, index);

            GUILayout.BeginHorizontal();
            Rect box = GUILayoutUtility.GetRect(CheckboxSize, CheckboxSize, GUILayout.Width(CheckboxSize), GUILayout.Height(CheckboxSize));
            DeskLayout.DrawCheckbox(box, isChecked);
            bool clicked = GUI.Button(box, GUIContent.none, GUIStyle.none);

            string kind = step.Kind;
            string prefix = current ? "►  " : "";
            GUIStyle style = isChecked ? _doneStyle : current ? _currentStyle : _stepStyle;
            clicked |= GUILayout.Button($"{prefix}<b>{kind} :</b> {step.Text}", style, GUILayout.ExpandWidth(true));
            if (step.IsTool) DrawActionButton(sheet, index);
            GUILayout.EndHorizontal();

            if (clicked && !byAssistant) Manual(sheet).Toggle(index);
        }

        // « Faire » : fait l'action pour de vrai (une seule fois par appel) ; « ✓ Fait » ensuite.
        // Hors appel, pas de bouton : jamais de bouton grisé, illisible sur l'orange.
        void DrawActionButton(TechSheet sheet, int index)
        {
            bool performed = _performed.TryGetValue(sheet, out SheetProgress done) && done.IsDone(index);
            if (performed)
            {
                GUILayout.Label("<b>✓ Fait</b>", _doneLabelStyle, GUILayout.Width(ActionButtonWidth), GUILayout.Height(ActionButtonHeight));
                return;
            }
            if (!ActionsEnabled) return;
            if (GUILayout.Button("Faire", _buttonStyle, GUILayout.Width(ActionButtonWidth), GUILayout.Height(ActionButtonHeight)))
            {
                if (!_performed.TryGetValue(sheet, out done)) _performed[sheet] = done = new SheetProgress(sheet);
                done.MarkDone(index);
                Manual(sheet).MarkDone(index);
                ActionDone?.Invoke(sheet, index);
            }
        }

        void EnsureStyles()
        {
            if (_panelStyle != null) return;

            _panelStyle = DeskLayout.PanelStyle(panelTexture);
            _buttonStyle = DeskLayout.ButtonStyle(buttonTexture);
            _textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = 18 };
            DeskLayout.WhiteText(_textStyle);
            _hintStyle = new GUIStyle(_textStyle) { fontSize = 17 };
            _titleStyle = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 20 };
            _themeStyle = new GUIStyle(_textStyle) { fontStyle = FontStyle.Bold, fontSize = 20 };
            _sheetTitleStyle = new GUIStyle(_textStyle) { fontStyle = FontStyle.Bold, fontSize = 23 };
            // Une ligne de la liste : toute la largeur est cliquable, et s'éclaire au survol.
            _itemStyle = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 4, 6, 6) };
            _itemStyle.hover.background = _itemStyle.active.background = DeskLayout.RowHover;

            _stepStyle = new GUIStyle(_textStyle) { padding = new RectOffset(6, 4, 6, 6) };
            _stepStyle.hover.background = _stepStyle.active.background = DeskLayout.RowHover;
            _doneStyle = new GUIStyle(_stepStyle);
            // L'étape en cours : en gras sur un fond plus sombre, le texte reste blanc.
            _currentStyle = new GUIStyle(_stepStyle) { fontSize = 19, fontStyle = FontStyle.Bold };
            _currentStyle.normal.background = _currentStyle.hover.background = DeskLayout.RowSelected;

            _doneLabelStyle = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false };

            _titleBarTexture = DeskLayout.SolidTexture(DeskLayout.Orange);
        }
    }
}
