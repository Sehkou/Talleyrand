// Author: Clement PERSYN

using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Crée automatiquement les 3 assets <see cref="ScriptableObject"/> (<c>ChangeState</c>, <c>StateEntered</c>, <c>StateExited</c>)
    /// dans <c>&lt;MachineFolder&gt;/SO/</c> lors de la génération d'une <c>ChannelStateMachine</c>,
    /// y compris après un Domain Reload lorsque la classe C# du channel vient tout juste d'être générée.
    /// </summary>
    [InitializeOnLoad]
    internal static class PendingChannelAssetCreator
    {
        private const string SessionKey = "Talleyrand.Events.PendingChannelStateMachineSO";

        [Serializable]
        private sealed class PendingJob
        {
            public string ChannelClassName;
            public string SoFolder;
            public string BaseName;
        }

        static PendingChannelAssetCreator()
        {
            EditorApplication.delayCall += TryProcessPendingJob;
        }

        /// <summary>
        /// Crée immédiatement les 3 assets SO si le type C# est déjà compilé, ou planifie leur création
        /// automatique juste après la fin de la compilation / Domain Reload.
        /// </summary>
        public static void CreateOrScheduleStateMachineChannels(
            string channelClassName,
            string soFolder,
            string baseName)
        {
            Type existingType = FindCompiledChannelType(channelClassName);
            if (existingType != null && !EditorApplication.isCompiling)
            {
                CreateThreeChannelAssets(existingType, soFolder, baseName);
                return;
            }

            var job = new PendingJob
            {
                ChannelClassName = channelClassName,
                SoFolder = soFolder,
                BaseName = baseName
            };

            SessionState.SetString(SessionKey, JsonUtility.ToJson(job));
        }

        private static void TryProcessPendingJob()
        {
            string json = SessionState.GetString(SessionKey, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryProcessPendingJob;
                return;
            }

            SessionState.EraseString(SessionKey);

            PendingJob job = JsonUtility.FromJson<PendingJob>(json);
            if (job == null || string.IsNullOrEmpty(job.ChannelClassName))
            {
                return;
            }

            Type channelType = FindCompiledChannelType(job.ChannelClassName);
            if (channelType == null)
            {
                Debug.LogWarning(
                    $"[PendingChannelAssetCreator] Could not find compiled EventChannel type '{job.ChannelClassName}' after reload to create SO assets in '{job.SoFolder}'.");
                return;
            }

            CreateThreeChannelAssets(channelType, job.SoFolder, job.BaseName);
        }

        private static Type FindCompiledChannelType(string shortClassName)
        {
            TypeCache.TypeCollection types = TypeCache.GetTypesDerivedFrom<EventChannelBase>();
            for (int i = 0; i < types.Count; i++)
            {
                Type candidate = types[i];
                if (!candidate.IsAbstract && string.Equals(candidate.Name, shortClassName, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static void CreateThreeChannelAssets(Type channelType, string soFolder, string baseName)
        {
            string normalizedFolder = soFolder.Replace('\\', '/').TrimEnd('/');
            EnsureAssetFolderExists(normalizedFolder);

            UnityEngine.Object changeAsset = CreateSingleAssetIfMissing(
                channelType,
                $"{normalizedFolder}/{baseName}_ChangeStateChannel.asset");

            CreateSingleAssetIfMissing(
                channelType,
                $"{normalizedFolder}/{baseName}_StateEnteredChannel.asset");

            CreateSingleAssetIfMissing(
                channelType,
                $"{normalizedFolder}/{baseName}_StateExitedChannel.asset");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (changeAsset != null)
            {
                EditorGUIUtility.PingObject(changeAsset);
            }

            Debug.Log(
                $"[PendingChannelAssetCreator] Created 3 '{channelType.Name}' ScriptableObject assets in '{normalizedFolder}'.",
                changeAsset);
        }

        private static UnityEngine.Object CreateSingleAssetIfMissing(Type channelType, string assetPath)
        {
            UnityEngine.Object existing = AssetDatabase.LoadAssetAtPath(assetPath, channelType);
            if (existing != null)
            {
                return existing;
            }

            ScriptableObject instance = ScriptableObject.CreateInstance(channelType);
            AssetDatabase.CreateAsset(instance, assetPath);
            return instance;
        }

        private static void EnsureAssetFolderExists(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            if (parts.Length == 0 || parts[0] != "Assets")
            {
                Directory.CreateDirectory(assetFolderPath);
                AssetDatabase.Refresh();
                return;
            }

            string current = "Assets";
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
