// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>
    /// Applique un facteur d'échelle (icône + hauteur de ligne + taille de police) à l'arbre des dossiers de gauche
    /// (<c>ProjectBrowser.m_FolderTree</c>) sans toucher aux styles globaux partagés avec la fenêtre Hierarchy.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Pourquoi cette approche ? En Unity 6, <c>TreeViewGUI&lt;EntityId&gt;.Styles.lineStyle</c> est partagé avec
    /// <c>GameObjectTreeViewGUI</c> (Hierarchy), et <c>OnContentGUI</c> réassigne <c>this.lineStyle</c> à chaque ligne
    /// juste avant d'invoquer le délégué d'instance <c>this.iconOverlayGUI</c>, puis appelle <c>this.lineStyle.Draw</c>.
    /// </para>
    /// <para>
    /// En greffant un délégué compilé typé sur <c>m_FolderTree.gui.iconOverlayGUI</c>, on substitue uniquement le
    /// <c>GUIStyle</c> d'instance de <c>m_FolderTree</c> (0 réflexion et 0 allocation pendant <c>OnGUI</c>), et si
    /// Unity modifie ces membres internes dans une version future, le module bascule silencieusement en no-op.
    /// </para>
    /// </remarks>
    [InitializeOnLoad]
    internal static class ProjectFolderTreeScaler
    {
        private const float BaseLineHeight = 16f;
        private const float BaseIconWidth = 16f;
        private const float BaseIndentWidth = 14f;
        private const float BaseIconTextSpace = 2f;
        private const double ScanIntervalSeconds = 0.4;

        private static readonly Type ProjectBrowserType;
        private static readonly FieldInfo FolderTreeField;
        private static readonly FieldInfo FolderTreeStateField;

        private static readonly ConditionalWeakTable<object, GuiHook> HookedGuis = new ConditionalWeakTable<object, GuiHook>();
        private static readonly ConditionalWeakTable<object, StateHook> HookedStates = new ConditionalWeakTable<object, StateHook>();
        private static readonly HashSet<string> ExpandedFolderGuids = new HashSet<string>(StringComparer.Ordinal);

        private static double _nextScanTime;
        private static float _lastAppliedScale = -1f;

        /// <summary>Indique si les membres internes de <c>ProjectBrowser</c> ont été trouvés sur cette version d'Unity.</summary>
        public static bool IsSupported => FolderTreeField != null;

        static ProjectFolderTreeScaler()
        {
            const BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

            ProjectBrowserType = typeof(EditorWindow).Assembly.GetType("UnityEditor.ProjectBrowser");
            if (ProjectBrowserType != null)
            {
                FolderTreeField = ProjectBrowserType.GetField("m_FolderTree", InstanceNonPublic);
                FolderTreeStateField = ProjectBrowserType.GetField("m_FolderTreeState", InstanceNonPublic);
            }

            if (!IsSupported)
            {
                return;
            }

            EditorApplication.update += OnEditorUpdate;
            ProjectWindowStore.Changed += ApplyNow;
        }

        /// <summary>O(1), zéro allocation : indique si un dossier est actuellement déplié dans l'arbre gauche.</summary>
        public static bool IsFolderExpandedInTree(string guid)
        {
            return !string.IsNullOrEmpty(guid) && ExpandedFolderGuids.Contains(guid);
        }

        /// <summary>Force l'application immédiate de l'échelle sur toutes les fenêtres Project ouvertes.</summary>
        public static void ApplyNow()
        {
            _nextScanTime = 0;
            ScanAndApply();
        }

        private static void OnEditorUpdate()
        {
            double now = EditorApplication.timeSinceStartup;
            ProjectWindowStateData state = ProjectWindowStore.State;
            float targetScale = state.EnableContentDrawerMode ? state.FolderTreeScale : 1.0f;

            // Si le mode Content Drawer est désactivé et qu'aucun scaling n'a été appliqué, on ne touche pas à ProjectBrowser.
            if (!state.EnableContentDrawerMode && (_lastAppliedScale < 0f || Mathf.Approximately(_lastAppliedScale, 1.0f)))
            {
                _lastAppliedScale = 1.0f;
                return;
            }

            if (now < _nextScanTime && Mathf.Approximately(targetScale, _lastAppliedScale))
            {
                return;
            }

            _nextScanTime = now + ScanIntervalSeconds;
            ScanAndApply();
        }

        private static void ScanAndApply()
        {
            if (!IsSupported)
            {
                return;
            }

            ProjectWindowStateData state = ProjectWindowStore.State;
            float scale = state.EnableContentDrawerMode ? state.FolderTreeScale : 1.0f;
            if (!state.EnableContentDrawerMode && (_lastAppliedScale < 0f || Mathf.Approximately(_lastAppliedScale, 1.0f)))
            {
                _lastAppliedScale = 1.0f;
                return;
            }

            _lastAppliedScale = scale;

            UnityEngine.Object[] browsers = Resources.FindObjectsOfTypeAll(ProjectBrowserType);
            if (browsers == null || browsers.Length == 0)
            {
                return;
            }

            for (int i = 0; i < browsers.Length; i++)
            {
                if (!(browsers[i] is EditorWindow browser) || browser == null)
                {
                    continue;
                }

                ApplyToBrowser(browser, scale);
            }
        }

        private static void ApplyToBrowser(EditorWindow browser, float scale)
        {
            try
            {
                object folderTree = FolderTreeField.GetValue(browser);
                if (folderTree == null)
                {
                    return;
                }

                PropertyInfo guiProp = folderTree.GetType().GetProperty("gui", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                object gui = guiProp?.GetValue(folderTree);
                if (gui != null)
                {
                    if (!HookedGuis.TryGetValue(gui, out GuiHook hook))
                    {
                        hook = GuiHook.TryCreate(gui);
                        if (hook != null)
                        {
                            HookedGuis.Add(gui, hook);
                        }
                    }

                    if (hook != null && hook.ApplyScale(gui, scale))
                    {
                        browser.Repaint();
                    }
                }

                SyncExpandedState(browser, folderTree);
            }
            catch
            {
                // Tolérance stricte aux changements internes futurs d'Unity : aucun spam console.
            }
        }

        private static void SyncExpandedState(EditorWindow browser, object folderTree)
        {
            if (FolderTreeStateField == null)
            {
                return;
            }

            object treeState = FolderTreeStateField.GetValue(browser);
            if (treeState == null)
            {
                return;
            }

            if (!HookedStates.TryGetValue(folderTree, out StateHook stateHook))
            {
                stateHook = StateHook.TryAttach(folderTree, treeState);
                if (stateHook != null)
                {
                    HookedStates.Add(folderTree, stateHook);
                    stateHook.RebuildExpandedSet(ExpandedFolderGuids);
                }
            }
        }

        // ==================== PER-INSTANCE COMPILED HOOKS ====================

        private sealed class StateHook
        {
            private readonly object _treeState;
            private readonly PropertyInfo _expandedIdsProp;

            private StateHook(object treeState, PropertyInfo expandedIdsProp)
            {
                _treeState = treeState;
                _expandedIdsProp = expandedIdsProp;
            }

            public static StateHook TryAttach(object folderTree, object treeState)
            {
                PropertyInfo expandedProp = FindPropertyInHierarchy(treeState.GetType(), "expandedIDs");
                if (expandedProp == null)
                {
                    return null;
                }

                var hook = new StateHook(treeState, expandedProp);

                PropertyInfo callbackProp = FindPropertyInHierarchy(folderTree.GetType(), "expandedStateChanged");
                if (callbackProp != null && callbackProp.PropertyType == typeof(Action))
                {
                    var existing = callbackProp.GetValue(folderTree) as Action;
                    Action handler = () =>
                    {
                        hook.RebuildExpandedSet(ExpandedFolderGuids);
                        EditorApplication.RepaintProjectWindow();
                    };
                    callbackProp.SetValue(folderTree, (Action)Delegate.Combine(existing, handler));
                }

                return hook;
            }

            public void RebuildExpandedSet(HashSet<string> destination)
            {
                destination.Clear();
                if (_treeState == null)
                {
                    return;
                }

#if UNITY_6000_3_OR_NEWER
                if (_expandedIdsProp.GetValue(_treeState) is IList<EntityId> entityIds)
                {
                    for (int i = 0; i < entityIds.Count; i++)
                    {
                        string path = AssetDatabase.GetAssetPath(entityIds[i]);
                        if (!string.IsNullOrEmpty(path))
                        {
                            string guid = AssetDatabase.AssetPathToGUID(path);
                            if (!string.IsNullOrEmpty(guid))
                            {
                                destination.Add(guid);
                            }
                        }
                    }
                }
#else
                if (_expandedIdsProp.GetValue(_treeState) is IList<int> instanceIds)
                {
                    for (int i = 0; i < instanceIds.Count; i++)
                    {
                        string path = AssetDatabase.GetAssetPath(instanceIds[i]);
                        if (!string.IsNullOrEmpty(path))
                        {
                            string guid = AssetDatabase.AssetPathToGUID(path);
                            if (!string.IsNullOrEmpty(guid))
                            {
                                destination.Add(guid);
                            }
                        }
                    }
                }
#endif
            }
        }

        private abstract class GuiHook
        {
            public static GuiHook TryCreate(object gui)
            {
                Type treeViewGuiType = FindBaseTypeStartingWith(gui.GetType(), "TreeViewGUI");
                if (treeViewGuiType == null)
                {
                    return null;
                }

                FieldInfo lineHeight = treeViewGuiType.GetField("m_LineHeight", BindingFlags.Instance | BindingFlags.NonPublic);
                FieldInfo iconWidth = treeViewGuiType.GetField("k_IconWidth", BindingFlags.Instance | BindingFlags.Public);
                FieldInfo indentWidth = treeViewGuiType.GetField("k_IndentWidth", BindingFlags.Instance | BindingFlags.Public);
                FieldInfo spaceBetween = treeViewGuiType.GetField("k_SpaceBetweenIconAndText", BindingFlags.Instance | BindingFlags.Public);
                FieldInfo foldoutOffset = treeViewGuiType.GetField("customFoldoutYOffset", BindingFlags.Instance | BindingFlags.Public);
                PropertyInfo lineStyleProp = treeViewGuiType.GetProperty("lineStyle", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                PropertyInfo iconOverlayProp = treeViewGuiType.GetProperty("iconOverlayGUI", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                if (lineHeight == null || iconWidth == null || lineStyleProp == null || iconOverlayProp == null)
                {
                    return null;
                }

                Type overlayDelegateType = iconOverlayProp.PropertyType;
                if (!overlayDelegateType.IsGenericType || overlayDelegateType.GetGenericArguments().Length != 2)
                {
                    return null;
                }

                Type itemType = overlayDelegateType.GetGenericArguments()[0];
                Type concreteHookType = typeof(TypedGuiHook<,>).MakeGenericType(treeViewGuiType, itemType);
                return Activator.CreateInstance(
                    concreteHookType,
                    gui,
                    lineHeight,
                    iconWidth,
                    indentWidth,
                    spaceBetween,
                    foldoutOffset,
                    lineStyleProp,
                    iconOverlayProp) as GuiHook;
            }

            public abstract bool ApplyScale(object gui, float scale);
        }

        private sealed class TypedGuiHook<TGui, TItem> : GuiHook where TGui : class
        {
            private readonly TGui _gui;
            private readonly FieldInfo _lineHeightField;
            private readonly FieldInfo _iconWidthField;
            private readonly FieldInfo _indentWidthField;
            private readonly FieldInfo _spaceBetweenField;
            private readonly FieldInfo _foldoutOffsetField;
            private readonly Func<TGui, GUIStyle> _getLineStyle;
            private readonly Action<TGui, GUIStyle> _setLineStyle;

            private float _appliedScale = -1f;
            private int _targetFontSize;
            private GUIStyle _normalSource;
            private GUIStyle _normalScaled;
            private GUIStyle _boldSource;
            private GUIStyle _boldScaled;

            public TypedGuiHook(
                object gui,
                FieldInfo lineHeightField,
                FieldInfo iconWidthField,
                FieldInfo indentWidthField,
                FieldInfo spaceBetweenField,
                FieldInfo foldoutOffsetField,
                PropertyInfo lineStyleProp,
                PropertyInfo iconOverlayProp)
            {
                _gui = (TGui)gui;
                _lineHeightField = lineHeightField;
                _iconWidthField = iconWidthField;
                _indentWidthField = indentWidthField;
                _spaceBetweenField = spaceBetweenField;
                _foldoutOffsetField = foldoutOffsetField;

                MethodInfo getter = lineStyleProp.GetGetMethod(nonPublic: true);
                MethodInfo setter = lineStyleProp.GetSetMethod(nonPublic: true);
                if (getter != null && setter != null)
                {
                    _getLineStyle = (Func<TGui, GUIStyle>)Delegate.CreateDelegate(typeof(Func<TGui, GUIStyle>), getter);
                    _setLineStyle = (Action<TGui, GUIStyle>)Delegate.CreateDelegate(typeof(Action<TGui, GUIStyle>), setter);

                    var existing = iconOverlayProp.GetValue(gui) as Delegate;
                    Action<TItem, Rect> ourOverlay = OnIconOverlay;
                    iconOverlayProp.SetValue(gui, Delegate.Combine(existing, ourOverlay));
                }
            }

            public override bool ApplyScale(object gui, float scale)
            {
                if (Mathf.Approximately(_appliedScale, scale))
                {
                    return false;
                }

                _appliedScale = scale;

                float lineHeight = Mathf.Round(BaseLineHeight * scale);
                float iconSize = Mathf.Round(BaseIconWidth * scale);
                float indent = Mathf.Round(BaseIndentWidth * Mathf.Lerp(1f, scale, 0.55f));
                float space = Mathf.Round(BaseIconTextSpace + ((scale - 1f) * 4f));
                float foldoutY = Mathf.Round((lineHeight - BaseLineHeight) * 0.5f);

                _lineHeightField.SetValue(gui, lineHeight);
                _iconWidthField.SetValue(gui, iconSize);
                _indentWidthField?.SetValue(gui, indent);
                _spaceBetweenField?.SetValue(gui, space);
                _foldoutOffsetField?.SetValue(gui, foldoutY);

                // Invalide les styles mis en cache pour recalculer la taille de police au prochain Repaint
                _targetFontSize = scale <= 1.01f ? 0 : Mathf.RoundToInt(12f * scale);
                _normalScaled = null;
                _boldScaled = null;
                return true;
            }

            private void OnIconOverlay(TItem item, Rect iconOverlayRect)
            {
                if (_targetFontSize <= 0 || _getLineStyle == null || _setLineStyle == null)
                {
                    return;
                }

                GUIStyle current = _getLineStyle(_gui);
                if (current == null)
                {
                    return;
                }

                bool isBold = current.fontStyle == FontStyle.Bold || current.fontStyle == FontStyle.BoldAndItalic;
                if (isBold)
                {
                    if (_boldScaled == null || !ReferenceEquals(_boldSource, current))
                    {
                        _boldSource = current;
                        _boldScaled = CreateScaledStyle(current, _targetFontSize);
                    }

                    _setLineStyle(_gui, _boldScaled);
                }
                else
                {
                    if (_normalScaled == null || !ReferenceEquals(_normalSource, current))
                    {
                        _normalSource = current;
                        _normalScaled = CreateScaledStyle(current, _targetFontSize);
                    }

                    _setLineStyle(_gui, _normalScaled);
                }
            }

            private static GUIStyle CreateScaledStyle(GUIStyle source, int fontSize)
            {
                return new GUIStyle(source)
                {
                    fontSize = fontSize,
                    fixedHeight = 0f,
                    alignment = TextAnchor.MiddleLeft
                };
            }
        }

        private static Type FindBaseTypeStartingWith(Type type, string prefix)
        {
            Type current = type;
            while (current != null && current != typeof(object))
            {
                if (current.Name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return current;
                }

                current = current.BaseType;
            }

            return null;
        }

        private static PropertyInfo FindPropertyInHierarchy(Type type, string propertyName)
        {
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Type current = type;
            while (current != null && current != typeof(object))
            {
                PropertyInfo prop = current.GetProperty(propertyName, Flags);
                if (prop != null)
                {
                    return prop;
                }

                current = current.BaseType;
            }

            return null;
        }
    }
}
