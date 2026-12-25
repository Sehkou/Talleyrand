// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Résultat de l'analyse statique d'un fichier C# contenant une déclaration d'<c>enum</c>.
    /// </summary>
    public readonly struct EnumAnalysisResult
    {
        public readonly bool ContainsEnum;
        public readonly string EnumName;
        public readonly string NamespaceName;
        public readonly bool IsPublic;
        public readonly IReadOnlyList<string> Members;

        public string FullTypeName => string.IsNullOrEmpty(NamespaceName)
            ? EnumName
            : $"{NamespaceName}.{EnumName}";

        public bool IsValidForStateMachine => ContainsEnum && IsPublic && Members != null && Members.Count > 0;

        public EnumAnalysisResult(
            bool containsEnum,
            string enumName,
            string namespaceName,
            bool isPublic,
            IReadOnlyList<string> members)
        {
            ContainsEnum = containsEnum;
            EnumName = enumName;
            NamespaceName = namespaceName;
            IsPublic = isPublic;
            Members = members;
        }
    }

    /// <summary>
    /// Analyseur léger de code source C# extrayant le nom, le namespace, la visibilité et les valeurs d'un <c>enum</c>.
    /// </summary>
    public static class EnumScriptAnalyzer
    {
        private static readonly Regex EnumDeclarationRegex = new Regex(
            @"(?:^|(?<=\n))[ \t]*((?:(?:public|internal|private|protected)\s+)*)enum\s+([A-Za-z_][A-Za-z0-9_]*)\b",
            RegexOptions.Compiled);

        /// <summary>
        /// Analyse le contenu d'un fichier <c>.cs</c> pour extraire la première déclaration d'<c>enum</c> et ses membres.
        /// </summary>
        public static EnumAnalysisResult Analyze(string sourceCode)
        {
            if (string.IsNullOrWhiteSpace(sourceCode))
            {
                return default;
            }

            string masked = CSharpSourceMasker.MaskCommentsStringsAndDirectives(sourceCode);
            Match match = EnumDeclarationRegex.Match(masked);
            if (!match.Success)
            {
                return default;
            }

            string modifiers = match.Groups[1].Value;
            string enumName = match.Groups[2].Value;
            bool isPublic = Regex.IsMatch(modifiers, @"\bpublic\b");
            string namespaceName = CSharpSourceMasker.ExtractNamespace(masked, match.Index);

            int openBrace = masked.IndexOf('{', match.Index + match.Length);
            if (openBrace < 0)
            {
                return default;
            }

            int closeBrace = FindMatchingBrace(masked, openBrace);
            if (closeBrace < 0)
            {
                return default;
            }

            string rawBody = masked.Substring(openBrace + 1, closeBrace - openBrace - 1);
            IReadOnlyList<string> members = ParseEnumMembers(rawBody);

            return new EnumAnalysisResult(
                containsEnum: true,
                enumName: enumName,
                namespaceName: namespaceName,
                isPublic: isPublic,
                members: members);
        }

        private static int FindMatchingBrace(string text, int openBraceIndex)
        {
            int depth = 0;
            for (int i = openBraceIndex; i < text.Length; i++)
            {
                if (text[i] == '{')
                {
                    depth++;
                }
                else if (text[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        private static IReadOnlyList<string> ParseEnumMembers(string maskedBody)
        {
            // Supprime d'abord les attributs [InspectorName(...), ...] pouvant contenir des virgules
            string withoutAttributes = StripBracketBlocks(maskedBody);
            string[] entries = withoutAttributes.Split(',');
            var members = new List<string>(entries.Length);

            for (int i = 0; i < entries.Length; i++)
            {
                string entry = entries[i];
                int equalsIndex = entry.IndexOf('=');
                if (equalsIndex >= 0)
                {
                    entry = entry.Substring(0, equalsIndex);
                }

                string candidate = entry.Trim();
                if (candidate.StartsWith("@"))
                {
                    candidate = candidate.Substring(1);
                }

                if (IsValidIdentifier(candidate))
                {
                    members.Add(candidate);
                }
            }

            return members.Count == 0 ? Array.Empty<string>() : members;
        }

        private static string StripBracketBlocks(string input)
        {
            var sb = new StringBuilder(input.Length);
            int bracketDepth = 0;

            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '[')
                {
                    bracketDepth++;
                    continue;
                }

                if (c == ']')
                {
                    if (bracketDepth > 0)
                    {
                        bracketDepth--;
                    }
                    continue;
                }

                if (bracketDepth == 0)
                {
                    sb.Append(c);
                }
            }

            return sb.ToString();
        }

        internal static bool IsValidIdentifier(string candidate)
        {
            if (string.IsNullOrEmpty(candidate))
            {
                return false;
            }

            if (!(char.IsLetter(candidate[0]) || candidate[0] == '_'))
            {
                return false;
            }

            for (int i = 1; i < candidate.Length; i++)
            {
                if (!(char.IsLetterOrDigit(candidate[i]) || candidate[i] == '_'))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
