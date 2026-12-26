// Author: Clement PERSYN

using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.ProjectWindowCallback;
using UnityEngine;

namespace Talleyrand.Utils.Editor
{
    /// <summary>
    /// Ajoute la création directe de <c>struct</c> et d'<c>enum</c> C# uniquement dans <c>Create &gt; Scripting</c>
    /// (avec renommage inline natif d'Unity, compatible Unity 6.7+ <see cref="AssetCreationEndAction"/>).
    /// </summary>
    internal static class CSharpTypeAssetCreator
    {
        private enum CSharpTemplateKind
        {
            Struct = 0,
            Enum = 1
        }

        private const string CreateMenuStructPath = "Assets/Create/Scripting/C# Struct";
        private const string CreateMenuEnumPath = "Assets/Create/Scripting/C# Enum";

        [MenuItem(CreateMenuStructPath, priority = 80)]
        private static void CreateStructFromCreateMenu()
        {
            StartInlineScriptCreation("NewStruct.cs", CSharpTemplateKind.Struct);
        }

        [MenuItem(CreateMenuEnumPath, priority = 81)]
        private static void CreateEnumFromCreateMenu()
        {
            StartInlineScriptCreation("NewEnum.cs", CSharpTemplateKind.Enum);
        }

        private static void StartInlineScriptCreation(string defaultFileName, CSharpTemplateKind kind)
        {
            var endAction = ScriptableObject.CreateInstance<CreateTypedScriptEndAction>();
            endAction.Kind = kind;

            Texture2D icon = EditorGUIUtility.IconContent("cs Script Icon")?.image as Texture2D;

#if UNITY_6000_3_OR_NEWER
            ProjectWindowUtil.StartNameEditingIfProjectWindowExists(
                EntityId.None,
                endAction,
                defaultFileName,
                icon,
                null);
#else
            ProjectWindowUtil.StartNameEditingIfProjectWindowExists(
                instanceId: 0,
                endAction: endAction,
                pathName: defaultFileName,
                icon: icon,
                resourceFile: null);
#endif
        }

        internal static string BuildScriptContent(string rawTypeName, string rootNamespace, int kindValue)
        {
            string identifier = SanitizeIdentifier(rawTypeName);
            var kind = (CSharpTemplateKind)kindValue;

            var body = new StringBuilder();
            bool needsSystemUsing = kind == CSharpTemplateKind.Struct;

            if (kind == CSharpTemplateKind.Struct)
            {
                body.AppendLine("[Serializable]");
                body.AppendLine($"public struct {identifier}");
                body.AppendLine("{");
                body.Append("}");
            }
            else
            {
                body.AppendLine($"public enum {identifier}");
                body.AppendLine("{");
                body.AppendLine("    None = 0");
                body.Append("}");
            }

            var full = new StringBuilder();
            if (needsSystemUsing)
            {
                full.AppendLine("using System;");
                full.AppendLine();
            }

            string cleanNamespace = (rootNamespace ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cleanNamespace))
            {
                full.AppendLine(body.ToString());
                return full.ToString();
            }

            full.AppendLine($"namespace {cleanNamespace}");
            full.AppendLine("{");

            string[] lines = body.ToString().Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                full.AppendLine(lines[i].Length == 0 ? string.Empty : "    " + lines[i]);
            }

            full.AppendLine("}");
            return full.ToString();
        }

        private static string SanitizeIdentifier(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                return "NewType";
            }

            var sb = new StringBuilder(rawName.Length);
            for (int i = 0; i < rawName.Length; i++)
            {
                char c = rawName[i];
                if (char.IsLetterOrDigit(c) || c == '_')
                {
                    sb.Append(c);
                }
                else if (c == ' ' || c == '-')
                {
                    sb.Append('_');
                }
            }

            if (sb.Length == 0)
            {
                return "NewType";
            }

            if (char.IsDigit(sb[0]))
            {
                sb.Insert(0, '_');
            }

            return sb.ToString();
        }

#if UNITY_6000_3_OR_NEWER
        private sealed class CreateTypedScriptEndAction : AssetCreationEndAction
        {
            public CSharpTemplateKind Kind;

            public override void Action(EntityId entityId, string pathName, string resourceFile)
            {
                WriteAndImportAsset(pathName, Kind);
            }
        }
#else
        private sealed class CreateTypedScriptEndAction : EndNameEditAction
        {
            public CSharpTemplateKind Kind;

            public override void Action(int instanceId, string pathName, string resourceFile)
            {
                WriteAndImportAsset(pathName, Kind);
            }
        }
#endif

        private static void WriteAndImportAsset(string pathName, CSharpTemplateKind kind)
        {
            string typeName = Path.GetFileNameWithoutExtension(pathName);
            string rootNamespace = EditorSettings.projectGenerationRootNamespace;
            string content = BuildScriptContent(typeName, rootNamespace, (int)kind);

            string fullPath = Path.GetFullPath(pathName);
            File.WriteAllText(fullPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            AssetDatabase.ImportAsset(pathName);
            UnityEngine.Object createdAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(pathName);
            ProjectWindowUtil.ShowCreatedAsset(createdAsset);
        }
    }
}
