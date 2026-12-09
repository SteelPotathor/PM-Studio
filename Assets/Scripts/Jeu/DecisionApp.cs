using System;
using System.Linq;
using PMStudio.UI;
using UnityEngine;

namespace PMStudio.Jeu
{
    /// <summary>
    /// Le diagnostic : un grand bouton orange sous le téléphone, « Terminer : poser le diagnostic », ouvre la fenêtre
    /// où le joueur choisit le problème qu'il a résolu (une fiche, une seule), puis valide. Valider enregistre le choix
    /// sans raccrocher : le joueur conclut l'appel lui-même.
    /// </summary>
    public class DecisionApp : MonoBehaviour
    {
        const string Title = "QUEL PROBLÈME AVEZ-VOUS RÉSOLU ?";
        const float RowHeight = 44f;
        const float ButtonHeight = 50f;
        const float CheckboxSize = 24f;

        [Tooltip("L'écran 3D où dessiner. Vide : toute la fenêtre du jeu.")]
        [SerializeField] MonitorDisplay display;

        [Header("Habillage")]
        [SerializeField] Texture2D panelTexture;
        [SerializeField] Texture2D buttonTexture;

        TechSheet[] _sheets = new TechSheet[0];
        string _selected;
        string _validated;
        bool _open;
        bool _forced;
        Vector2 _scroll;

        GUIStyle _panelStyle, _buttonStyle, _titleStyle, _textStyle, _themeStyle, _rowStyle, _selectedRowStyle, _diagnoseStyle, _diagnoseIdleStyle;
        Texture2D _titleBarTexture, _diagnoseTexture, _diagnoseHoverTexture, _diagnoseIdleTexture;

        /// <summary>Le joueur a validé son choix.</summary>
        public event Action Validated;

        /// <summary>Vrai quand le bouton du diagnostic répond (pendant un appel).</summary>
        public bool Enabled { get; set; }
        public bool IsOpen => _open;
        public bool HasValidated => _validated != null;

        /// <summary>Le titre de la fiche validée, ou null.</summary>
        internal string ValidatedSheet => _validated;

        /// <summary>Les problèmes proposés : les titres des fiches techniques, rangés par thème.</summary>
        internal void SetSheets(TechSheet[] sheets) => _sheets = sheets ?? new TechSheet[0];

        /// <summary>Un nouvel appel commence : rien de choisi, fenêtre fermée.</summary>
        public void ResetForCall()
        {
            _selected = null;
            _validated = null;
            _open = false;
            _forced = false;
            _scroll = Vector2.zero;
        }

        /// <summary>Ouvre la fenêtre sans possibilité de la fermer : l'appel est fini, il faut choisir pour voir le bilan.</summary>
        public void OpenForced()
        {
            _open = true;
            _forced = true;
        }

        void OnDestroy()
        {
            if (_titleBarTexture) Destroy(_titleBarTexture);
            if (_diagnoseTexture) Destroy(_diagnoseTexture);
            if (_diagnoseHoverTexture) Destroy(_diagnoseHoverTexture);
            if (_diagnoseIdleTexture) Destroy(_diagnoseIdleTexture);
        }

        void OnGUI()
        {
            GUI.depth = DeskLayout.AppWindowDepth;
            DeskLayout.BeginGUI(display);
            EnsureStyles();

            DrawDiagnoseButton();
            if (_open) DrawWindow();
            DeskLayout.EndGUI(display);
        }

        // Le bouton du diagnostic, sous le téléphone : orange vif pendant l'appel, fond sombre en dehors.
        // Jamais grisé par Unity : le texte reste blanc et lisible.
        void DrawDiagnoseButton()
        {
            string text = HasValidated
                ? "✓  DIAGNOSTIC POSÉ\n<size=16>" + _validated + " · cliquer pour modifier</size>"
                : "TERMINER : POSER LE DIAGNOSTIC\n<size=16>Quel problème avez-vous résolu ?</size>";
            bool active = Enabled || _open;
            if (GUI.Button(DeskLayout.DiagnoseButtonRect, new GUIContent(text), active ? _diagnoseStyle : _diagnoseIdleStyle)
                && active && !_forced)
                _open = !_open;
        }

        void DrawWindow()
        {
            Rect panel = DeskLayout.DecisionsWindowRect;
            DeskLayout.DrawWindow(panel, Title, _panelStyle, _titleBarTexture, _titleStyle);

            GUILayout.BeginArea(DeskLayout.ContentArea(panel));
            GUILayout.Label(_forced
                ? "L'appel est terminé. Cliquez sur le problème que vous avez résolu, puis validez pour voir le bilan."
                : "Cliquez sur le problème que vous avez résolu, puis validez. Valider ne raccroche pas : " +
                  "concluez ensuite l'appel poliment.", _textStyle);
            GUILayout.Space(8);

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            foreach (var theme in _sheets.GroupBy(s => s.theme))
            {
                GUILayout.Label(theme.Key, _themeStyle);
                foreach (TechSheet sheet in theme) DrawChoice(sheet.titre);
                GUILayout.Space(8);
            }
            GUILayout.EndScrollView();

            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.Label(_selected != null ? "Votre choix : <b>" + _selected + "</b>" : "<i>Aucun problème choisi.</i>", _textStyle);
            GUILayout.FlexibleSpace();
            if (!_forced && GUILayout.Button("Fermer", _buttonStyle, GUILayout.Width(150), GUILayout.Height(ButtonHeight)))
                _open = false;
            // Toujours cliquable (un bouton grisé serait illisible) : sans choix, il ne fait rien.
            if (GUILayout.Button("Valider", _buttonStyle, GUILayout.Width(170), GUILayout.Height(ButtonHeight)) && _selected != null)
                Validate();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            DeskLayout.BlockClicks(panel);
        }

        // Un seul choix possible : cliquer une ligne la sélectionne, à la place de la précédente.
        void DrawChoice(string title)
        {
            bool selected = title == _selected;
            if (GUILayout.Button(title, selected ? _selectedRowStyle : _rowStyle, GUILayout.Height(RowHeight), GUILayout.ExpandWidth(true)))
                _selected = title;
            Rect row = GUILayoutUtility.GetLastRect();
            DeskLayout.DrawCheckbox(new Rect(row.x + 8, row.y + (row.height - CheckboxSize) / 2f, CheckboxSize, CheckboxSize), selected);
        }

        void Validate()
        {
            _validated = _selected;
            _open = false;
            _forced = false;
            if (Validated != null) Validated();
        }

        void EnsureStyles()
        {
            if (_panelStyle != null) return;

            _panelStyle = DeskLayout.PanelStyle(panelTexture);
            _buttonStyle = DeskLayout.ButtonStyle(buttonTexture);
            _textStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = true, fontSize = 19 };
            DeskLayout.WhiteText(_textStyle);
            _titleStyle = new GUIStyle(_textStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 20 };
            _themeStyle = new GUIStyle(_textStyle) { fontStyle = FontStyle.Bold, fontSize = 21 };
            _rowStyle = new GUIStyle(_textStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                // La case à cocher est dessinée dans la marge de gauche.
                padding = new RectOffset(44, 6, 4, 4),
                wordWrap = false
            };
            // Toute la ligne est cliquable et s'éclaire au survol ; la ligne choisie a un fond sombre, en gras.
            _rowStyle.hover.background = _rowStyle.active.background = DeskLayout.RowHover;
            _selectedRowStyle = new GUIStyle(_rowStyle) { fontStyle = FontStyle.Bold };
            _selectedRowStyle.normal.background = _selectedRowStyle.hover.background = DeskLayout.RowSelected;

            _titleBarTexture = DeskLayout.SolidTexture(DeskLayout.Orange);
            // Le bouton du diagnostic : aplat orange, plus clair au survol, texte blanc en gras.
            _diagnoseTexture = DeskLayout.SolidTexture(DeskLayout.Orange);
            _diagnoseHoverTexture = DeskLayout.SolidTexture(new Color(1f, 0.6f, 0.15f));
            _diagnoseStyle = new GUIStyle(_textStyle)
            {
                alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 23, wordWrap = false
            };
            _diagnoseStyle.normal.background = _diagnoseTexture;
            _diagnoseStyle.hover.background = _diagnoseHoverTexture;
            _diagnoseStyle.active.background = _diagnoseTexture;
            DeskLayout.WhiteText(_diagnoseStyle);
            // Hors appel : même bouton sur fond sombre, texte toujours blanc.
            _diagnoseIdleTexture = DeskLayout.SolidTexture(new Color(0.3f, 0.22f, 0.15f));
            _diagnoseIdleStyle = new GUIStyle(_diagnoseStyle);
            _diagnoseIdleStyle.normal.background = _diagnoseIdleStyle.hover.background =
                _diagnoseIdleStyle.active.background = _diagnoseIdleTexture;
        }
    }
}
