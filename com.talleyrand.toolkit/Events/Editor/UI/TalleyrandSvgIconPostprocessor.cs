// Author: Clement PERSYN

using System;
using UnityEditor;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Configure automatiquement l'option <c>Preserve Viewport</c> (<c>m_ViewportOptions = 1</c>) sur les icônes SVG
    /// internes de l'éditeur Talleyrand afin qu'elles conservent toutes leur grille 24x24 sans recadrage déformant.
    /// </summary>
    internal sealed class TalleyrandSvgIconPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessAsset()
        {
            if (string.IsNullOrEmpty(assetPath) ||
                !assetPath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string normalized = assetPath.Replace('\\', '/');
            if (normalized.IndexOf("/Talleyrand/Events/Editor/UI/Icons/", StringComparison.OrdinalIgnoreCase) < 0 &&
                normalized.IndexOf("com.talleyrand.events/Editor/UI/Icons/", StringComparison.OrdinalIgnoreCase) < 0 &&
                normalized.IndexOf("com.talleyrand.toolkit/Events/Editor/UI/Icons/", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return;
            }

            using var serializedImporter = new SerializedObject(assetImporter);
            SerializedProperty viewportProp = serializedImporter.FindProperty("m_ViewportOptions");
            if (viewportProp != null && viewportProp.intValue != 1)
            {
                viewportProp.intValue = 1;
                serializedImporter.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
