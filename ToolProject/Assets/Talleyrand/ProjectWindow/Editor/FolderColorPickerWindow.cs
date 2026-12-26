// Author: Clement PERSYN

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>
    /// Petite fenêtre utilitaire de choix de couleur de dossier : palette style Unreal + couleur libre (avec pipette Unity)
    /// + réinitialisation. S'applique à tous les dossiers sélectionnés.
    /// </summary>
    /// <remarks>
    /// <see cref="EditorWindow.ShowUtility"/> plutôt que <c>ShowAsDropDown</c> : le color picker natif d'Unity vole le focus,
    /// ce qui fermerait instantanément un dropdown et casserait la mise à jour en direct.
    /// </remarks>
    internal sealed class FolderColorPickerWindow : EditorWindow
    {
        private static readonly string[] PaletteHex =
        {
            "#C79A5B", "#E8753A", "#D9534F", "#E05A9A",
            "#9B6BDF", "#5C6BC0", "#3D8BD9", "#2FB3C9",
            "#26A69A", "#4CAF50", "#9CCC65", "#E3C445",
            "#8D6E53", "#7D8A99", "#A0A0A0", "#DADADA"
        };

        private const float WindowWidth = 236f;
        private const float WindowHeight = 168f;

        [SerializeField] private List<string> _targetGuids = new List<string>();

        /// <summary>Ouvre le sélecteur pour les dossiers donnés, près de la souris (ou au centre de la fenêtre active).</summary>
        public static void Open(IReadOnlyList<string> folderGuids)
        {
            if (folderGuids == null || folderGuids.Count == 0)
            {
                return;
            }

            var window = CreateInstance<FolderColorPickerWindow>();
            window._targetGuids.Clear();
            for (int i = 0; i < folderGuids.Count; i++)
            {
                window._targetGuids.Add(folderGuids[i]);
            }

            window.titleContent = new GUIContent(folderGuids.Count > 1 ? $"Folder Color ({folderGuids.Count})" : "Folder Color");
            window.minSize = new Vector2(WindowWidth, WindowHeight);
            window.maxSize = new Vector2(WindowWidth, WindowHeight);

            Vector2 anchor = ResolveAnchorScreenPoint();
            window.position = new Rect(anchor.x - (WindowWidth * 0.5f), anchor.y - 24f, WindowWidth, WindowHeight);
            window.ShowUtility();
        }

        public void CreateGUI()
        {
            VisualElement root = rootVisualElement;
            root.style.paddingLeft = 8f;
            root.style.paddingRight = 8f;
            root.style.paddingTop = 8f;
            root.style.paddingBottom = 8f;

            root.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode == KeyCode.Escape)
                {
                    Close();
                    evt.StopPropagation();
                }
            }, TrickleDown.TrickleDown);

            var palette = new VisualElement();
            palette.style.flexDirection = FlexDirection.Row;
            palette.style.flexWrap = Wrap.Wrap;
            palette.style.marginBottom = 8f;

            for (int i = 0; i < PaletteHex.Length; i++)
            {
                if (ColorUtility.TryParseHtmlString(PaletteHex[i], out Color color))
                {
                    palette.Add(CreateSwatch(color, PaletteHex[i]));
                }
            }

            root.Add(palette);

            var custom = new ColorField("Custom")
            {
                showAlpha = false,
                value = ResolveInitialColor()
            };
            custom.labelElement.style.minWidth = 60f;
            custom.RegisterValueChangedCallback(evt => Apply(evt.newValue));
            root.Add(custom);

            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.justifyContent = Justify.FlexEnd;
            buttons.style.marginTop = 8f;

            var resetButton = new Button(() =>
            {
                Apply(null);
                Close();
            })
            {
                text = "Reset",
                tooltip = "Remove the custom color (falls back to the parent folder color or the default)."
            };

            var doneButton = new Button(Close) { text = "Done" };

            buttons.Add(resetButton);
            buttons.Add(doneButton);
            root.Add(buttons);
        }

        private VisualElement CreateSwatch(Color color, string hex)
        {
            var swatch = new Button(() =>
            {
                Apply(color);
                Close();
            })
            {
                tooltip = hex
            };

            swatch.style.width = 22f;
            swatch.style.height = 22f;
            swatch.style.marginLeft = 2f;
            swatch.style.marginRight = 2f;
            swatch.style.marginTop = 2f;
            swatch.style.marginBottom = 2f;
            swatch.style.paddingLeft = 0f;
            swatch.style.paddingRight = 0f;
            swatch.style.backgroundColor = color;
            swatch.style.borderTopLeftRadius = 4f;
            swatch.style.borderTopRightRadius = 4f;
            swatch.style.borderBottomLeftRadius = 4f;
            swatch.style.borderBottomRightRadius = 4f;
            return swatch;
        }

        private void Apply(Color? color)
        {
            ProjectWindowStateData state = ProjectWindowStore.State;
            for (int i = 0; i < _targetGuids.Count; i++)
            {
                state.SetFolderColor(_targetGuids[i], color);
            }

            ProjectWindowStore.NotifyChanged();
        }

        private Color ResolveInitialColor()
        {
            if (_targetGuids.Count > 0 && ProjectWindowStore.State.TryGetFolderColor(_targetGuids[0], out Color current))
            {
                return current;
            }

            return ProjectWindowStateData.DefaultFolderColor;
        }

        private static Vector2 ResolveAnchorScreenPoint()
        {
            if (Event.current != null)
            {
                return GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
            }

            EditorWindow focused = focusedWindow;
            return focused != null ? focused.position.center : EditorGUIUtility.GetMainWindowPosition().center;
        }
    }
}
