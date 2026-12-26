// Author: Clement PERSYN

using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Générateur de scripts <see cref="EventChannel{T}"/> concrets pour les types personnalisés du projet.
    /// Le namespace est entièrement optionnel (vide par défaut).
    /// </summary>
    public static class EventChannelScriptGenerator
    {
        public const string DefaultOutputFolder = TalleyrandEventsSettings.DefaultChannelsFolder;
        public const string DefaultMenuCategory = "Custom";
        public const string DefaultNamespace = "";
        private const string ClassSuffix = "EventChannel";

        /// <summary>Dossier cible actif configuré pour le projet (<c>Assets/Channels</c> par défaut).</summary>
        public static string ConfiguredOutputFolder => TalleyrandEventsSettings.Instance.GeneratedChannelsFolder;

        /// <summary>
        /// Génère un fichier C# définissant une sous-classe concrète de <see cref="EventChannel{T}"/>.
        /// <paramref name="targetNamespace"/> est optionnel (chaîne vide ou <c>null</c> = pas de bloc <c>namespace</c>).
        /// </summary>
        public static bool TryCreateChannelScript(
            string payloadType,
            string outputFolder = null,
            string menuCategory = DefaultMenuCategory,
            string targetNamespace = DefaultNamespace)
        {
            if (!IsValidTypeReference(payloadType))
            {
                Debug.LogError($"[EventChannelScriptGenerator] Invalid C# payload type '{payloadType}'.");
                return false;
            }

            string effectiveFolder = string.IsNullOrWhiteSpace(outputFolder) ? ConfiguredOutputFolder : outputFolder;

            if (!effectiveFolder.Replace('\\', '/').StartsWith("Assets"))
            {
                Debug.LogError($"[EventChannelScriptGenerator] Output folder must be inside 'Assets/' (got '{effectiveFolder}').");
                return false;
            }

            string cleanNamespace = (targetNamespace ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(cleanNamespace) && !IsValidTypeReference(cleanNamespace))
            {
                Debug.LogError($"[EventChannelScriptGenerator] Invalid target namespace '{cleanNamespace}'.");
                return false;
            }

            string cleanCategory = string.IsNullOrWhiteSpace(menuCategory) ? DefaultMenuCategory : menuCategory.Trim('/');
            string className = BuildChannelClassName(payloadType);
            string normalizedFolder = effectiveFolder.Replace('\\', '/').TrimEnd('/');
            string fullPath = $"{normalizedFolder}/{className}.cs";

            if (File.Exists(fullPath))
            {
                bool overwrite = EditorUtility.DisplayDialog(
                    "Overwrite Event Channel Script?",
                    $"The file '{fullPath}' already exists.\nDo you want to overwrite it?",
                    "Overwrite",
                    "Cancel");

                if (!overwrite)
                {
                    return false;
                }
            }

            Directory.CreateDirectory(normalizedFolder);

            string content = BuildChannelScriptContent(
                className,
                payloadType.Trim(),
                cleanCategory,
                cleanNamespace);

            File.WriteAllText(fullPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            AssetDatabase.Refresh();

            UnityEngine.Object generatedAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(fullPath);
            if (generatedAsset != null)
            {
                EditorGUIUtility.PingObject(generatedAsset);
            }

            Debug.Log($"[EventChannelScriptGenerator] Generated '{fullPath}'.", generatedAsset);
            return true;
        }

        /// <summary>Construit le code source C# d'un script <c>EventChannel&lt;T&gt;</c> concret (avec ou sans namespace).</summary>
        public static string BuildChannelScriptContent(
            string className,
            string payloadType,
            string menuCategory = DefaultMenuCategory,
            string targetNamespace = DefaultNamespace)
        {
            string cleanCategory = string.IsNullOrWhiteSpace(menuCategory) ? DefaultMenuCategory : menuCategory.Trim('/');
            string cleanNs = (targetNamespace ?? string.Empty).Trim();

            var sb = new StringBuilder();
            sb.AppendLine("using Talleyrand.Events;");
            sb.AppendLine("using UnityEngine;");
            sb.AppendLine();

            if (string.IsNullOrEmpty(cleanNs))
            {
                sb.AppendLine($"/// <summary>Canal d'événement transportant une valeur de type <see cref=\"{payloadType}\"/>.</summary>");
                sb.AppendLine($"[CreateAssetMenu(fileName = \"{className}\", menuName = \"Talleyrand/Events/{cleanCategory}/{className}\")]");
                sb.AppendLine($"public sealed class {className} : EventChannel<{payloadType}> {{ }}");
                return sb.ToString();
            }

            sb.AppendLine($"namespace {cleanNs}");
            sb.AppendLine("{");
            sb.AppendLine($"    /// <summary>Canal d'événement transportant une valeur de type <see cref=\"{payloadType}\"/>.</summary>");
            sb.AppendLine($"    [CreateAssetMenu(fileName = \"{className}\", menuName = \"Talleyrand/Events/{cleanCategory}/{className}\")]");
            sb.AppendLine($"    public sealed class {className} : EventChannel<{payloadType}> {{ }}");
            sb.AppendLine("}");
            return sb.ToString();
        }

        /// <summary>Construit un nom de classe valide à partir d'un nom de type (qualifié ou simple).</summary>
        public static string BuildChannelClassName(string payloadType)
        {
            string trimmed = payloadType.Trim();
            int lastDot = trimmed.LastIndexOf('.');
            string shortName = lastDot >= 0 ? trimmed.Substring(lastDot + 1) : trimmed;

            string pascalName = char.ToUpperInvariant(shortName[0]) + shortName.Substring(1);
            return pascalName.EndsWith(ClassSuffix) ? pascalName : pascalName + ClassSuffix;
        }

        /// <summary>Vérifie qu'une chaîne correspond à un identifiant ou nom qualifié C# valide (sans génériques ouverts).</summary>
        public static bool IsValidTypeReference(string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return false;
            }

            string[] segments = candidate.Trim().Split('.');
            for (int s = 0; s < segments.Length; s++)
            {
                string segment = segments[s];
                if (segment.Length == 0)
                {
                    return false;
                }

                if (!(char.IsLetter(segment[0]) || segment[0] == '_'))
                {
                    return false;
                }

                for (int i = 1; i < segment.Length; i++)
                {
                    if (!(char.IsLetterOrDigit(segment[i]) || segment[i] == '_'))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}
