// Author: Clement PERSYN

using System.Text.RegularExpressions;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Utilitaire interne d'analyse lexicale légère pour les générateurs de code Editor.
    /// Masque commentaires, directives préprocesseur et chaînes de caractères sans modifier les offsets ni les sauts de ligne.
    /// </summary>
    internal static class CSharpSourceMasker
    {
        private static readonly Regex FileScopedNamespaceRegex = new Regex(
            @"(?:^|[\r\n])\s*namespace\s+([A-Za-z_][A-Za-z0-9_.]*)\s*;",
            RegexOptions.Compiled);

        private static readonly Regex BlockNamespaceRegex = new Regex(
            @"\bnamespace\s+([A-Za-z_][A-Za-z0-9_.]*)\s*\{",
            RegexOptions.Compiled);

        public static string ExtractNamespace(string maskedSource, int beforeIndex)
        {
            Match fileScoped = FileScopedNamespaceRegex.Match(maskedSource);
            if (fileScoped.Success && fileScoped.Index < beforeIndex)
            {
                return fileScoped.Groups[1].Value;
            }

            Match blockScoped = BlockNamespaceRegex.Match(maskedSource);
            if (blockScoped.Success && blockScoped.Index < beforeIndex)
            {
                return blockScoped.Groups[1].Value;
            }

            return string.Empty;
        }

        public static string MaskCommentsStringsAndDirectives(string source)
        {
            char[] buffer = source.ToCharArray();
            int length = buffer.Length;
            int i = 0;

            while (i < length)
            {
                char c = buffer[i];
                char next = i + 1 < length ? buffer[i + 1] : '\0';

                // Commentaire ligne : // ...
                if (c == '/' && next == '/')
                {
                    while (i < length && buffer[i] != '\r' && buffer[i] != '\n')
                    {
                        buffer[i++] = ' ';
                    }
                    continue;
                }

                // Commentaire bloc : /* ... */
                if (c == '/' && next == '*')
                {
                    buffer[i++] = ' ';
                    buffer[i++] = ' ';
                    while (i < length)
                    {
                        if (buffer[i] == '*' && i + 1 < length && buffer[i + 1] == '/')
                        {
                            buffer[i++] = ' ';
                            buffer[i++] = ' ';
                            break;
                        }

                        if (buffer[i] != '\r' && buffer[i] != '\n')
                        {
                            buffer[i] = ' ';
                        }
                        i++;
                    }
                    continue;
                }

                // Directive préprocesseur : #...
                if (c == '#')
                {
                    while (i < length && buffer[i] != '\r' && buffer[i] != '\n')
                    {
                        buffer[i++] = ' ';
                    }
                    continue;
                }

                // Chaîne verbatim : @"..."
                if (c == '@' && next == '"')
                {
                    buffer[i++] = ' ';
                    buffer[i++] = ' ';
                    while (i < length)
                    {
                        if (buffer[i] == '"')
                        {
                            if (i + 1 < length && buffer[i + 1] == '"')
                            {
                                buffer[i++] = ' ';
                                buffer[i++] = ' ';
                                continue;
                            }

                            buffer[i++] = ' ';
                            break;
                        }

                        if (buffer[i] != '\r' && buffer[i] != '\n')
                        {
                            buffer[i] = ' ';
                        }
                        i++;
                    }
                    continue;
                }

                // Chaîne ou caractère : "..." / '...'
                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    buffer[i++] = ' ';
                    while (i < length && buffer[i] != '\r' && buffer[i] != '\n')
                    {
                        if (buffer[i] == '\\' && i + 1 < length)
                        {
                            buffer[i++] = ' ';
                            if (buffer[i] != '\r' && buffer[i] != '\n')
                            {
                                buffer[i++] = ' ';
                            }
                            continue;
                        }

                        if (buffer[i] == quote)
                        {
                            buffer[i++] = ' ';
                            break;
                        }

                        buffer[i++] = ' ';
                    }
                    continue;
                }

                i++;
            }

            return new string(buffer);
        }
    }
}
