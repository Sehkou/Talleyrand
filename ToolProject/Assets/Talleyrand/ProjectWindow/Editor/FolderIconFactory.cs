// Author: Clement PERSYN

using UnityEditor;
using UnityEngine;

namespace Talleyrand.ProjectWindow.Editor
{
    /// <summary>Variante visuelle native d'un dossier Unity (fermé, ouvert dans l'arbre, ou vide).</summary>
    internal enum UnityFolderVisualState
    {
        Closed = 0,
        Opened = 1,
        Empty = 2
    }

    /// <summary>
    /// Extrait et met en cache un masque blanc pur <c>(255, 255, 255, alpha)</c> à partir des vraies icônes
    /// <b>flat</b> natives d'Unity (<c>Folder Icon</c>, <c>FolderOpened Icon</c>, <c>FolderEmpty Icon</c>).
    /// </summary>
    /// <remarks>
    /// Avantage clé : comme la silhouette pixel par pixel est strictement identique à l'icône qu'Unity vient
    /// de dessiner, on la superpose directement avec la couleur choisie <b>sans rectangle de masquage</b>
    /// (<c>DrawRect</c>), ce qui élimine tout carré autour des dossiers au survol, à la sélection ou au ping,
    /// tout en conservant le style plat minimaliste natif d'Unity.
    /// </remarks>
    [InitializeOnLoad]
    internal static class FolderIconFactory
    {
        private static Texture2D _closedMask;
        private static Texture2D _openedMask;
        private static Texture2D _emptyMask;

        static FolderIconFactory()
        {
            AssemblyReloadEvents.beforeAssemblyReload += DestroyMasks;
        }

        public static Texture2D GetFlatMask(UnityFolderVisualState visualState)
        {
            switch (visualState)
            {
                case UnityFolderVisualState.Opened:
                    if (_openedMask == null)
                    {
                        _openedMask = BuildWhiteAlphaMask("d_FolderOpened Icon", "FolderOpened Icon");
                    }

                    return _openedMask != null ? _openedMask : GetClosedMask();

                case UnityFolderVisualState.Empty:
                    if (_emptyMask == null)
                    {
                        _emptyMask = BuildWhiteAlphaMask("d_FolderEmpty Icon", "FolderEmpty Icon");
                    }

                    return _emptyMask != null ? _emptyMask : GetClosedMask();

                default:
                    return GetClosedMask();
            }
        }

        private static Texture2D GetClosedMask()
        {
            if (_closedMask == null)
            {
                _closedMask = BuildWhiteAlphaMask("d_Folder Icon", "Folder Icon");
            }

            return _closedMask;
        }

        private static void DestroyMasks()
        {
            DestroyTexture(ref _closedMask);
            DestroyTexture(ref _openedMask);
            DestroyTexture(ref _emptyMask);
        }

        private static void DestroyTexture(ref Texture2D tex)
        {
            if (tex != null)
            {
                Object.DestroyImmediate(tex);
                tex = null;
            }
        }

        private static Texture2D BuildWhiteAlphaMask(string darkIconName, string fallbackIconName)
        {
            Texture source = EditorGUIUtility.FindTexture(darkIconName);
            if (source == null)
            {
                source = EditorGUIUtility.FindTexture(fallbackIconName);
            }

            if (source == null)
            {
                GUIContent content = EditorGUIUtility.IconContent(fallbackIconName);
                source = content != null ? content.image : null;
            }

            if (source == null)
            {
                return null;
            }

            int width = Mathf.Max(16, source.width);
            int height = Mathf.Max(16, source.height);

            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;

            try
            {
                RenderTexture.active = rt;
                GL.Clear(true, true, Color.clear);
                Graphics.Blit(source, rt);

                var readable = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true)
                {
                    name = $"Talleyrand_FlatMask_{fallbackIconName}",
                    hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };

                readable.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, recalculateMipMaps: false);
                Color32[] pixels = readable.GetPixels32();

                // Normalise en blanc pur tout en préservant la luminance subtile / découpe alpha flat d'Unity.
                for (int i = 0; i < pixels.Length; i++)
                {
                    Color32 p = pixels[i];
                    pixels[i] = new Color32(255, 255, 255, p.a);
                }

                readable.SetPixels32(pixels);
                readable.Apply(updateMipmaps: true, makeNoLongerReadable: true);
                return readable;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
