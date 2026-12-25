// Author: Clement PERSYN

using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Ajoute une action unifiée dans <c>Create &gt; Talleyrand &gt; Event Channel (From Struct)</c>
    /// pour générer un <see cref="EventChannel{T}"/> dans <c>Assets/ScriptableObjects/Channels</c>
    /// et proposer l'ajout automatique de <c>[System.Serializable]</c>.
    /// </summary>
    internal static class EventChannelContextMenu
    {
        private const string MenuPath = "Assets/Create/Talleyrand/Event Channel (From Struct)";

        [MenuItem(MenuPath, isValidateFunction: true)]
        private static bool ValidateCreateEventChannelFromStruct()
        {
            if (!(Selection.activeObject is MonoScript monoScript))
            {
                return false;
            }

            string assetPath = AssetDatabase.GetAssetPath(monoScript);
            if (string.IsNullOrEmpty(assetPath) || !assetPath.EndsWith(".cs"))
            {
                return false;
            }

            StructAnalysisResult analysis = StructScriptAnalyzer.Analyze(monoScript.text);
            return analysis.ContainsStruct;
        }

        [MenuItem(MenuPath, isValidateFunction: false, priority = -20)]
        private static void CreateEventChannelFromStruct()
        {
            if (!(Selection.activeObject is MonoScript monoScript))
            {
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(monoScript);
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
            {
                Debug.LogError($"[EventChannelContextMenu] Cannot resolve file on disk for '{monoScript.name}'.");
                return;
            }

            string sourceCode = File.ReadAllText(assetPath);
            StructAnalysisResult analysis = StructScriptAnalyzer.Analyze(sourceCode);

            if (!analysis.ContainsStruct)
            {
                EditorUtility.DisplayDialog(
                    "No Struct Found",
                    $"No C# struct declaration was found in '{assetPath}'.",
                    "OK");
                return;
            }

            if (analysis.IsRefStruct)
            {
                EditorUtility.DisplayDialog(
                    "Unsupported Ref Struct",
                    $"'{analysis.StructName}' is a 'ref struct' and cannot be used as a generic type argument in EventChannel<T>.",
                    "OK");
                return;
            }

            if (analysis.IsGeneric)
            {
                EditorUtility.DisplayDialog(
                    "Unsupported Generic Struct",
                    $"'{analysis.StructName}' is an open generic struct. EventChannel<T> assets require a concrete closed payload type.",
                    "OK");
                return;
            }

            if (!analysis.IsPublic)
            {
                EditorUtility.DisplayDialog(
                    "Struct Must Be Public",
                    $"'{analysis.StructName}' is not declared 'public'. Because generated EventChannel classes are public, the payload struct must also be public.",
                    "OK");
                return;
            }

            if (!analysis.HasSerializableAttribute)
            {
                bool isWritableProjectAsset = assetPath.Replace('\\', '/').StartsWith("Assets/");

                if (isWritableProjectAsset)
                {
                    int choice = EditorUtility.DisplayDialogComplex(
                        "Missing [System.Serializable]",
                        $"The struct '{analysis.StructName}' does not have [System.Serializable].\n\n" +
                        "Without it, Unity cannot display or edit its Debug Payload fields in the EventChannel Inspector.\n\n" +
                        $"Do you want to add [System.Serializable] directly to '{Path.GetFileName(assetPath)}'?",
                        "Add [System.Serializable] & Create",
                        "Cancel",
                        "Create Without Adding");

                    if (choice == 1)
                    {
                        return;
                    }

                    if (choice == 0)
                    {
                        string patchedSource = StructScriptAnalyzer.InjectSerializableAttribute(sourceCode, in analysis);
                        WritePreservingBom(assetPath, patchedSource);
                        Debug.Log($"[EventChannelContextMenu] Added [System.Serializable] to '{analysis.StructName}' in '{assetPath}'.", monoScript);
                    }
                    else
                    {
                        Debug.LogWarning(
                            $"[EventChannelContextMenu] '{analysis.StructName}' is missing [System.Serializable]; its '_debugPayload' field will not be editable in the Inspector.",
                            monoScript);
                    }
                }
                else
                {
                    Debug.LogWarning(
                        $"[EventChannelContextMenu] '{analysis.StructName}' (in read-only path '{assetPath}') is missing [System.Serializable]; its '_debugPayload' field will not be editable in the Inspector.",
                        monoScript);
                }
            }

            EventChannelScriptGenerator.TryCreateChannelScript(
                payloadType: analysis.FullTypeName,
                outputFolder: EventChannelScriptGenerator.ConfiguredOutputFolder,
                menuCategory: EventChannelScriptGenerator.DefaultMenuCategory,
                targetNamespace: EventChannelScriptGenerator.DefaultNamespace);
        }

        private static void WritePreservingBom(string filePath, string content)
        {
            byte[] existingBytes = File.ReadAllBytes(filePath);
            bool hasUtf8Bom = existingBytes.Length >= 3
                && existingBytes[0] == 0xEF
                && existingBytes[1] == 0xBB
                && existingBytes[2] == 0xBF;

            File.WriteAllText(filePath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: hasUtf8Bom));
        }
    }
}
