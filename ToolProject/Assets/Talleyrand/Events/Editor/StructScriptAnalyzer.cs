// Author: Clement PERSYN

using System.Text.RegularExpressions;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Résultat de l'analyse statique d'un fichier source C# pour la génération d'un <see cref="EventChannel{T}"/>.
    /// </summary>
    public readonly struct StructAnalysisResult
    {
        public readonly bool ContainsStruct;
        public readonly string StructName;
        public readonly string NamespaceName;
        public readonly bool IsPublic;
        public readonly bool IsGeneric;
        public readonly bool IsRefStruct;
        public readonly bool HasSerializableAttribute;
        public readonly int StructLineStartIndex;
        public readonly string LeadingIndent;

        public string FullTypeName => string.IsNullOrEmpty(NamespaceName)
            ? StructName
            : $"{NamespaceName}.{StructName}";

        public bool IsValidEventPayload => ContainsStruct && IsPublic && !IsGeneric && !IsRefStruct;

        public StructAnalysisResult(
            bool containsStruct,
            string structName,
            string namespaceName,
            bool isPublic,
            bool isGeneric,
            bool isRefStruct,
            bool hasSerializableAttribute,
            int structLineStartIndex,
            string leadingIndent)
        {
            ContainsStruct = containsStruct;
            StructName = structName;
            NamespaceName = namespaceName;
            IsPublic = isPublic;
            IsGeneric = isGeneric;
            IsRefStruct = isRefStruct;
            HasSerializableAttribute = hasSerializableAttribute;
            StructLineStartIndex = structLineStartIndex;
            LeadingIndent = leadingIndent;
        }
    }

    /// <summary>
    /// Analyseur léger de code source C# détectant une déclaration de <c>struct</c> (en ignorant commentaires et chaînes)
    /// et capable d'y injecter proprement <c>[System.Serializable]</c>.
    /// </summary>
    public static class StructScriptAnalyzer
    {
        private static readonly Regex StructDeclarationRegex = new Regex(
            @"(?:^|(?<=\n))([ \t]*)((?:(?:public|internal|private|protected|readonly|ref|partial)\s+)*)struct\s+([A-Za-z_][A-Za-z0-9_]*)(\s*<)?",
            RegexOptions.Compiled);

        private static readonly Regex SerializableAttributeRegex = new Regex(
            @"\[\s*(?:global::)?(?:System\s*\.\s*)?Serializable(?:Attribute)?\b",
            RegexOptions.Compiled);

        /// <summary>
        /// Analyse le contenu d'un fichier <c>.cs</c> pour identifier la première déclaration de <c>struct</c>.
        /// Coût : O(L) où L est la taille en caractères du fichier.
        /// </summary>
        public static StructAnalysisResult Analyze(string sourceCode)
        {
            if (string.IsNullOrWhiteSpace(sourceCode))
            {
                return default;
            }

            string masked = CSharpSourceMasker.MaskCommentsStringsAndDirectives(sourceCode);

            Match structMatch = StructDeclarationRegex.Match(masked);
            if (!structMatch.Success)
            {
                return default;
            }

            string indent = structMatch.Groups[1].Value;
            string modifiers = structMatch.Groups[2].Value;
            string structName = structMatch.Groups[3].Value;
            bool isGeneric = structMatch.Groups[4].Success;

            bool isPublic = Regex.IsMatch(modifiers, @"\bpublic\b");
            bool isRefStruct = Regex.IsMatch(modifiers, @"\bref\b");

            string namespaceName = CSharpSourceMasker.ExtractNamespace(masked, structMatch.Index);
            bool hasSerializable = CheckHasSerializableAttribute(masked, structMatch.Index);

            return new StructAnalysisResult(
                containsStruct: true,
                structName: structName,
                namespaceName: namespaceName,
                isPublic: isPublic,
                isGeneric: isGeneric,
                isRefStruct: isRefStruct,
                hasSerializableAttribute: hasSerializable,
                structLineStartIndex: structMatch.Index,
                leadingIndent: indent);
        }

        /// <summary>
        /// Insère <c>[System.Serializable]</c> juste au-dessus de la ligne de déclaration de la struct,
        /// en préservant l'indentation exacte, les commentaires XML <c>///</c> et le type de fin de ligne (<c>CRLF</c> ou <c>LF</c>).
        /// </summary>
        public static string InjectSerializableAttribute(string sourceCode, in StructAnalysisResult analysis)
        {
            if (string.IsNullOrEmpty(sourceCode) || !analysis.ContainsStruct || analysis.HasSerializableAttribute)
            {
                return sourceCode;
            }

            string newline = DetectNewLine(sourceCode);
            string insertion = $"{analysis.LeadingIndent}[System.Serializable]{newline}";
            return sourceCode.Insert(analysis.StructLineStartIndex, insertion);
        }

        private static bool CheckHasSerializableAttribute(string maskedSource, int structLineStartIndex)
        {
            int boundary = 0;
            for (int i = structLineStartIndex - 1; i >= 0; i--)
            {
                char c = maskedSource[i];
                if (c == '{' || c == '}' || c == ';')
                {
                    boundary = i + 1;
                    break;
                }
            }

            if (boundary >= structLineStartIndex)
            {
                return false;
            }

            string precedingAttributesSpan = maskedSource.Substring(boundary, structLineStartIndex - boundary);
            return SerializableAttributeRegex.IsMatch(precedingAttributesSpan);
        }

        private static string DetectNewLine(string sourceCode)
        {
            int lfIndex = sourceCode.IndexOf('\n');
            if (lfIndex > 0 && sourceCode[lfIndex - 1] == '\r')
            {
                return "\r\n";
            }

            return "\n";
        }
    }
}
