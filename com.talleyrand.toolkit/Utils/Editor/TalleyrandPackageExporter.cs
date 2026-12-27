// Author: Clement PERSYN

using System;
using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Talleyrand.Utils.Editor
{
    /// <summary>
    /// Utilitaires de package UPM dans le menu <c>Talleyrand</c> :
    /// ouverture de la documentation interactive à slides (<c>Documentation~/index.html</c>)
    /// et export en archive portable <c>.tgz</c> via <see cref="Client.Pack(string, string)"/>.
    /// </summary>
    internal static class TalleyrandPackageExporter
    {
        private static PackRequest _activePackRequest;

        [MenuItem("Talleyrand/Open Documentation", priority = 89)]
        private static void OpenDocumentation()
        {
            UnityEditor.PackageManager.PackageInfo pkgInfo =
                UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TalleyrandPackageExporter).Assembly);

            if (pkgInfo != null && !string.IsNullOrEmpty(pkgInfo.resolvedPath))
            {
                string localHtml = Path.Combine(pkgInfo.resolvedPath, "Documentation~", "index.html");
                if (File.Exists(localHtml))
                {
                    Application.OpenURL(new Uri(localHtml).AbsoluteUri);
                    return;
                }
            }

            Application.OpenURL("https://github.com/Sehkou/Talleyrand/tree/main/com.talleyrand.toolkit#readme");
        }

        [MenuItem("Talleyrand/Export Package (.tgz)...", priority = 90)]
        private static void ExportTarball()
        {
            if (_activePackRequest != null && !_activePackRequest.IsCompleted)
            {
                Debug.LogWarning("[Talleyrand] A package export is already in progress.");
                return;
            }

            UnityEditor.PackageManager.PackageInfo pkgInfo =
                UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TalleyrandPackageExporter).Assembly);

            if (pkgInfo == null || string.IsNullOrEmpty(pkgInfo.resolvedPath))
            {
                EditorUtility.DisplayDialog(
                    "Export Failed",
                    "Could not locate 'com.talleyrand.toolkit' via PackageManager.",
                    "OK");
                return;
            }

            string defaultDir = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string targetFolder = EditorUtility.OpenFolderPanel(
                $"Select destination folder for {pkgInfo.name}-{pkgInfo.version}.tgz",
                defaultDir,
                string.Empty);

            if (string.IsNullOrEmpty(targetFolder))
            {
                return;
            }

            _activePackRequest = Client.Pack(pkgInfo.resolvedPath, targetFolder);
            EditorApplication.update += PollPackRequest;
        }

        private static void PollPackRequest()
        {
            if (_activePackRequest == null || !_activePackRequest.IsCompleted)
            {
                return;
            }

            EditorApplication.update -= PollPackRequest;
            PackRequest finished = _activePackRequest;
            _activePackRequest = null;

            if (finished.Status == StatusCode.Success && finished.Result != null)
            {
                string tarballPath = finished.Result.tarballPath;
                Debug.Log($"[Talleyrand] Package exported to: {tarballPath}");
                EditorUtility.RevealInFinder(tarballPath);
            }
            else
            {
                string msg = finished.Error != null ? finished.Error.message : "Unknown error during Client.Pack.";
                Debug.LogError($"[Talleyrand] Package export failed: {msg}");
                EditorUtility.DisplayDialog("Package Export Failed", msg, "OK");
            }
        }
    }
}
