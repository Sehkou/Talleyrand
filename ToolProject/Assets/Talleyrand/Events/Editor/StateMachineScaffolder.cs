// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>Type d'architecture de State Machine à générer.</summary>
    public enum StateMachineVariant
    {
        /// <summary>Machine locale et privée (<see cref="StateMachine.FiniteStateMachine{T}"/>).</summary>
        PrivateFiniteStateMachine = 0,

        /// <summary>Machine globale connectée aux EventChannels (<see cref="StateMachine.ChannelStateMachine{T}"/>).</summary>
        ChannelStateMachine = 1
    }

    /// <summary>Paramètres complets de génération d'un dossier State Machine.</summary>
    public sealed class StateMachineScaffoldRequest
    {
        public string OutputParentFolder = "Assets";
        public string BaseName = "NewActor";
        public string EnumName = "NewActorState";
        public string EnumNamespace = string.Empty;
        public string TargetNamespace = string.Empty;
        public bool GenerateEnumScript = true;
        public StateMachineVariant Variant = StateMachineVariant.PrivateFiniteStateMachine;
        public IReadOnlyList<string> StateNames = new[] { "Idle", "Active" };
    }

    /// <summary>Fichier C# généré en mémoire avant écriture disque.</summary>
    public readonly struct GeneratedScriptFile
    {
        /// <summary>Chemin relatif au dossier de la State Machine (ex. <c>States/EnemyIdleState.cs</c>).</summary>
        public readonly string RelativePath;
        public readonly string Content;

        public GeneratedScriptFile(string relativePath, string content)
        {
            RelativePath = relativePath;
            Content = content;
        }
    }

    /// <summary>
    /// Génère un dossier complet et prêt à compiler pour une <c>FiniteStateMachine</c> ou <c>ChannelStateMachine</c>.
    /// - Les scripts de la machine, de ses états (<c>States/</c>) et de son pont <c>EventToState</c> vont dans <c>&lt;Parent&gt;/&lt;MachineName&gt;/</c>.
    /// - Si variante <c>ChannelStateMachine</c> : le script C# <c>*EventChannel.cs</c> est rangé avec tous les autres channels
    ///   dans <see cref="EventChannelScriptGenerator.DefaultOutputFolder"/> (<c>Assets/ScriptableObjects/Channels</c>),
    ///   et les 3 assets <c>.asset</c> (<c>ChangeState</c>, <c>StateEntered</c>, <c>StateExited</c>) sont créés dans <c>&lt;MachineFolder&gt;/SO/</c>.
    /// </summary>
    public static class StateMachineScaffolder
    {
        private static readonly HashSet<string> NonMachineContainerFolderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Channels",
            "ScriptableObjects",
            "Enums",
            "CustomEvents"
        };

        /// <summary>
        /// Déduit un préfixe propre à partir du nom d'un enum (ex. <c>EnemyState</c> → <c>Enemy</c>, <c>GameFlowStates</c> → <c>GameFlow</c>).
        /// </summary>
        public static string DeriveBaseNameFromEnum(string enumName)
        {
            if (string.IsNullOrWhiteSpace(enumName))
            {
                return "NewEntity";
            }

            string trimmed = enumName.Trim();

            if (trimmed.EndsWith("States", StringComparison.Ordinal) && trimmed.Length > "States".Length)
            {
                trimmed = trimmed.Substring(0, trimmed.Length - "States".Length);
            }
            else if (trimmed.EndsWith("State", StringComparison.Ordinal) && trimmed.Length > "State".Length)
            {
                trimmed = trimmed.Substring(0, trimmed.Length - "State".Length);
            }

            return char.ToUpperInvariant(trimmed[0]) + trimmed.Substring(1);
        }

        /// <summary>
        /// Remonte hors des dossiers dédiés aux channels ou aux enums (ex. <c>Assets/ScriptableObjects/Channels</c> → <c>Assets</c>)
        /// afin qu'un dossier de State Machine ne soit jamais créé par défaut à l'intérieur d'un dossier <c>Channels</c>.
        /// </summary>
        public static string ResolveCleanParentFolder(string candidateFolder)
        {
            if (string.IsNullOrWhiteSpace(candidateFolder))
            {
                return "Assets";
            }

            string current = candidateFolder.Replace('\\', '/').TrimEnd('/');
            if (!current.StartsWith("Assets", StringComparison.Ordinal))
            {
                return "Assets";
            }

            string configuredChannels = EventChannelScriptGenerator.ConfiguredOutputFolder;

            while (current.Length > "Assets".Length)
            {
                if (string.Equals(current, configuredChannels, StringComparison.OrdinalIgnoreCase))
                {
                    int parentSlash = current.LastIndexOf('/');
                    current = parentSlash > 0 ? current.Substring(0, parentSlash) : "Assets";
                    continue;
                }

                int slash = current.LastIndexOf('/');
                if (slash < 0)
                {
                    break;
                }

                string leaf = current.Substring(slash + 1);
                if (!NonMachineContainerFolderNames.Contains(leaf))
                {
                    break;
                }

                current = current.Substring(0, slash);
            }

            return string.IsNullOrEmpty(current) ? "Assets" : current;
        }

        /// <summary>Nom de la classe principale de la machine générée.</summary>
        public static string GetMachineClassName(string baseName, StateMachineVariant variant)
        {
            string pascal = ToPascalIdentifier(baseName);
            string suffix = variant == StateMachineVariant.ChannelStateMachine
                ? "ChannelStateMachine"
                : "StateMachine";

            return pascal.EndsWith(suffix, StringComparison.Ordinal) ? pascal : pascal + suffix;
        }

        /// <summary>Nom de la classe d'un état individuel (ex. <c>Enemy</c> + <c>Idle</c> → <c>EnemyIdleState</c>).</summary>
        public static string GetStateClassName(string baseName, string memberName)
        {
            string prefix = ToPascalIdentifier(baseName);
            string member = ToPascalIdentifier(memberName);

            if (member.EndsWith("State", StringComparison.Ordinal) && member.Length > "State".Length)
            {
                return prefix + member;
            }

            return $"{prefix}{member}State";
        }

        /// <summary>
        /// Parse une liste de noms d'états séparés par des virgules et vérifie qu'ils sont tous des identifiants C# valides et uniques.
        /// </summary>
        public static bool TryParseStateNames(string commaSeparated, out List<string> states, out string error)
        {
            states = new List<string>();
            error = null;

            if (string.IsNullOrWhiteSpace(commaSeparated))
            {
                error = "Specify at least one state name (e.g. 'Idle, Patrol, Chase').";
                return false;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            string[] tokens = commaSeparated.Split(',');

            for (int i = 0; i < tokens.Length; i++)
            {
                string item = tokens[i].Trim();
                if (item.Length == 0)
                {
                    continue;
                }

                if (!EnumScriptAnalyzer.IsValidIdentifier(item))
                {
                    error = $"'{item}' is not a valid C# enum identifier.";
                    return false;
                }

                if (seen.Add(item))
                {
                    states.Add(item);
                }
            }

            if (states.Count == 0)
            {
                error = "Specify at least one valid C# state identifier.";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Construit en mémoire les fichiers du dossier de la State Machine (enum éventuel, machine, EventToState et états).
        /// </summary>
        public static List<GeneratedScriptFile> BuildMachineFolderFilesInMemory(StateMachineScaffoldRequest request)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            string baseName = ToPascalIdentifier(request.BaseName);
            string enumName = ToPascalIdentifier(request.EnumName);
            string targetNs = (request.TargetNamespace ?? string.Empty).Trim();
            string enumNs = request.GenerateEnumScript
                ? targetNs
                : (request.EnumNamespace ?? string.Empty).Trim();

            string enumTypeRef = !string.IsNullOrEmpty(enumNs) && enumNs != targetNs
                ? $"{enumNs}.{enumName}"
                : enumName;

            var files = new List<GeneratedScriptFile>();

            if (request.GenerateEnumScript)
            {
                files.Add(new GeneratedScriptFile(
                    $"{enumName}.cs",
                    BuildEnumScript(enumName, targetNs, request.StateNames)));
            }

            string machineClassName = GetMachineClassName(baseName, request.Variant);
            files.Add(new GeneratedScriptFile(
                $"{machineClassName}.cs",
                BuildMachineScript(machineClassName, baseName, enumTypeRef, targetNs, request.Variant, request.StateNames)));

            string routerClassName = $"{baseName}EventToState";
            files.Add(new GeneratedScriptFile(
                $"{routerClassName}.cs",
                BuildRouterScript(routerClassName, enumTypeRef, targetNs)));

            if (request.StateNames != null)
            {
                for (int i = 0; i < request.StateNames.Count; i++)
                {
                    string stateMember = request.StateNames[i];
                    string stateClassName = GetStateClassName(baseName, stateMember);
                    files.Add(new GeneratedScriptFile(
                        $"States/{stateClassName}.cs",
                        BuildSingleStateScript(stateClassName, enumTypeRef, targetNs)));
                }
            }

            return files;
        }

        /// <summary>
        /// Construit en mémoire le script <c>*EventChannel.cs</c> destiné au dossier central des channels.
        /// </summary>
        public static GeneratedScriptFile BuildCentralChannelFileInMemory(StateMachineScaffoldRequest request)
        {
            string baseName = ToPascalIdentifier(request.BaseName);
            string enumName = ToPascalIdentifier(request.EnumName);
            string effectiveEnumNs = request.GenerateEnumScript
                ? (request.TargetNamespace ?? string.Empty).Trim()
                : (request.EnumNamespace ?? string.Empty).Trim();

            string fullEnumType = string.IsNullOrEmpty(effectiveEnumNs)
                ? enumName
                : $"{effectiveEnumNs}.{enumName}";

            string channelNs = string.IsNullOrWhiteSpace(request.TargetNamespace)
                ? EventChannelScriptGenerator.DefaultNamespace
                : request.TargetNamespace.Trim();

            string channelClassName = EventChannelScriptGenerator.BuildChannelClassName(enumName);
            string content = EventChannelScriptGenerator.BuildChannelScriptContent(
                className: channelClassName,
                payloadType: fullEnumType,
                menuCategory: $"State Machines/{baseName}",
                targetNamespace: channelNs);

            return new GeneratedScriptFile($"{channelClassName}.cs", content);
        }

        /// <summary>
        /// Écrit le dossier complet de la State Machine, génère le script Channel centralisé si nécessaire,
        /// et lance ou planifie la création des 3 ScriptableObjects dans <c>&lt;MachineFolder&gt;/SO/</c>.
        /// </summary>
        public static bool GenerateOnDisk(StateMachineScaffoldRequest request)
        {
            if (request == null)
            {
                return false;
            }

            if (!EnumScriptAnalyzer.IsValidIdentifier(request.BaseName))
            {
                Debug.LogError($"[StateMachineScaffolder] Invalid base name '{request.BaseName}'.");
                return false;
            }

            if (!EnumScriptAnalyzer.IsValidIdentifier(request.EnumName))
            {
                Debug.LogError($"[StateMachineScaffolder] Invalid enum name '{request.EnumName}'.");
                return false;
            }

            if (!string.IsNullOrWhiteSpace(request.TargetNamespace) &&
                !EventChannelScriptGenerator.IsValidTypeReference(request.TargetNamespace))
            {
                Debug.LogError($"[StateMachineScaffolder] Invalid namespace '{request.TargetNamespace}'.");
                return false;
            }

            string parentFolder = NormalizeWritableParentFolder(request.OutputParentFolder);
            string machineClassName = GetMachineClassName(request.BaseName, request.Variant);
            string rootFolder = $"{parentFolder}/{machineClassName}";

            if (Directory.Exists(rootFolder) && Directory.GetFiles(rootFolder, "*.cs", SearchOption.AllDirectories).Length > 0)
            {
                bool confirm = EditorUtility.DisplayDialog(
                    "Overwrite State Machine Folder?",
                    $"The folder '{rootFolder}' already contains C# scripts.\nOverwrite matching generated files?",
                    "Overwrite",
                    "Cancel");

                if (!confirm)
                {
                    return false;
                }
            }

            List<GeneratedScriptFile> machineFiles = BuildMachineFolderFilesInMemory(request);
            var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

            for (int i = 0; i < machineFiles.Count; i++)
            {
                string fullPath = $"{rootFolder}/{machineFiles[i].RelativePath}";
                string directory = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(fullPath, machineFiles[i].Content, utf8NoBom);
            }

            // Si ChannelStateMachine : génère le script *EventChannel.cs dans Assets/ScriptableObjects/Channels
            string channelClassName = null;
            if (request.Variant == StateMachineVariant.ChannelStateMachine)
            {
                GeneratedScriptFile channelFile = BuildCentralChannelFileInMemory(request);
                channelClassName = Path.GetFileNameWithoutExtension(channelFile.RelativePath);

                if (!ScriptClassExistsInProject(channelClassName))
                {
                    string channelFolder = EventChannelScriptGenerator.ConfiguredOutputFolder;
                    Directory.CreateDirectory(channelFolder);
                    File.WriteAllText($"{channelFolder}/{channelFile.RelativePath}", channelFile.Content, utf8NoBom);
                }
            }

            AssetDatabase.Refresh();

            // Planifie ou exécute immédiatement la création des 3 SO (.asset) dans <MachineFolder>/SO/
            if (request.Variant == StateMachineVariant.ChannelStateMachine && !string.IsNullOrEmpty(channelClassName))
            {
                PendingChannelAssetCreator.CreateOrScheduleStateMachineChannels(
                    channelClassName: channelClassName,
                    soFolder: $"{rootFolder}/SO",
                    baseName: ToPascalIdentifier(request.BaseName));
            }

            string mainScriptPath = $"{rootFolder}/{machineClassName}.cs";
            UnityEngine.Object mainAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(mainScriptPath);
            if (mainAsset != null)
            {
                Selection.activeObject = mainAsset;
                EditorGUIUtility.PingObject(mainAsset);
            }

            Debug.Log($"[StateMachineScaffolder] Created State Machine folder '{rootFolder}'.", mainAsset);
            return true;
        }

        private static bool ScriptClassExistsInProject(string className)
        {
            string[] guids = AssetDatabase.FindAssets($"{className} t:MonoScript");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (Path.GetFileNameWithoutExtension(path) == className)
                {
                    return true;
                }
            }

            return false;
        }

        private static string NormalizeWritableParentFolder(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
            {
                return "Assets";
            }

            string clean = folder.Replace('\\', '/').TrimEnd('/');
            return clean.StartsWith("Assets", StringComparison.Ordinal) ? clean : "Assets";
        }

        private static string BuildEnumScript(string enumName, string targetNamespace, IReadOnlyList<string> members)
        {
            var body = new StringBuilder();
            body.AppendLine($"public enum {enumName}");
            body.AppendLine("{");

            if (members != null)
            {
                for (int i = 0; i < members.Count; i++)
                {
                    string comma = i < members.Count - 1 ? "," : string.Empty;
                    body.AppendLine($"    {members[i]} = {i}{comma}");
                }
            }

            body.Append("}");
            return WrapInOptionalNamespace(targetNamespace, Array.Empty<string>(), body.ToString());
        }

        private static string BuildMachineScript(
            string machineClassName,
            string baseName,
            string enumTypeRef,
            string targetNamespace,
            StateMachineVariant variant,
            IReadOnlyList<string> members)
        {
            string baseClass = variant == StateMachineVariant.ChannelStateMachine
                ? $"ChannelStateMachine<{enumTypeRef}>"
                : $"FiniteStateMachine<{enumTypeRef}>";

            var body = new StringBuilder();
            body.AppendLine($"public sealed class {machineClassName} : {baseClass}");
            body.AppendLine("{");
            body.AppendLine("    protected override void InitStates()");
            body.AppendLine("    {");

            if (members != null)
            {
                for (int i = 0; i < members.Count; i++)
                {
                    string member = members[i];
                    string stateClass = GetStateClassName(baseName, member);
                    body.AppendLine($"        RegisterState({enumTypeRef}.{member}, new {stateClass}());");
                }
            }

            body.AppendLine("    }");
            body.Append("}");

            return WrapInOptionalNamespace(
                targetNamespace,
                new[] { "Talleyrand.Events.StateMachine" },
                body.ToString());
        }

        private static string BuildRouterScript(string routerClassName, string enumTypeRef, string targetNamespace)
        {
            string body = $"public sealed class {routerClassName} : EventToState<{enumTypeRef}> {{ }}";
            return WrapInOptionalNamespace(
                targetNamespace,
                new[] { "Talleyrand.Events.StateMachine" },
                body);
        }

        private static string BuildSingleStateScript(string stateClassName, string enumTypeRef, string targetNamespace)
        {
            var body = new StringBuilder();
            body.AppendLine($"public sealed class {stateClassName} : FiniteState<{enumTypeRef}>");
            body.AppendLine("{");
            body.AppendLine("    public override void Enter()");
            body.AppendLine("    {");
            body.AppendLine("    }");
            body.AppendLine();
            body.AppendLine("    public override void Execute()");
            body.AppendLine("    {");
            body.AppendLine("    }");
            body.AppendLine();
            body.AppendLine("    public override void Exit()");
            body.AppendLine("    {");
            body.AppendLine("    }");
            body.Append("}");

            return WrapInOptionalNamespace(
                targetNamespace,
                new[] { "Talleyrand.Events.StateMachine" },
                body.ToString());
        }

        private static string WrapInOptionalNamespace(string targetNamespace, string[] usings, string typeDeclaration)
        {
            var sb = new StringBuilder();

            if (usings != null && usings.Length > 0)
            {
                for (int i = 0; i < usings.Length; i++)
                {
                    sb.AppendLine($"using {usings[i]};");
                }
                sb.AppendLine();
            }

            if (string.IsNullOrWhiteSpace(targetNamespace))
            {
                sb.AppendLine(typeDeclaration);
                return sb.ToString();
            }

            sb.AppendLine($"namespace {targetNamespace.Trim()}");
            sb.AppendLine("{");

            string[] lines = typeDeclaration.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length == 0)
                {
                    sb.AppendLine();
                }
                else
                {
                    sb.AppendLine("    " + lines[i]);
                }
            }

            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string ToPascalIdentifier(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return raw;
            }

            string trimmed = raw.Trim();
            return char.ToUpperInvariant(trimmed[0]) + trimmed.Substring(1);
        }
    }
}
