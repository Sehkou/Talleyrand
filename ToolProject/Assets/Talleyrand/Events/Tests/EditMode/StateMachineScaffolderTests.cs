// Author: Clement PERSYN

using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Talleyrand.Events.Editor;

namespace Talleyrand.Events.Tests.EditMode
{
    public sealed class StateMachineScaffolderTests
    {
        [Test]
        public void EnumAnalyzer_ExtractsNamespaceAndMembers_IgnoringAttributesValuesAndComments()
        {
            const string source =
@"using UnityEngine;

namespace MyGame.AI
{
    // public enum FakeCommentEnum { A, B }
    public enum EnemyState : byte
    {
        [InspectorName(""Idle, Waiting"")]
        Idle = 0,
        Patrol = 1 << 0,
        /* HiddenMember, */
        Chase = 5,
        Attack,
    }
}";
            EnumAnalysisResult result = EnumScriptAnalyzer.Analyze(source);

            Assert.IsTrue(result.ContainsEnum);
            Assert.IsTrue(result.IsPublic);
            Assert.IsTrue(result.IsValidForStateMachine);
            Assert.AreEqual("EnemyState", result.EnumName);
            Assert.AreEqual("MyGame.AI", result.NamespaceName);
            CollectionAssert.AreEqual(new[] { "Idle", "Patrol", "Chase", "Attack" }, result.Members);
        }

        [Test]
        public void ResolveCleanParentFolder_ClimbsOutOfChannelsAndScriptableObjectsFolders()
        {
            Assert.AreEqual("Assets", StateMachineScaffolder.ResolveCleanParentFolder("Assets/ScriptableObjects/Channels"));
            Assert.AreEqual("Assets", StateMachineScaffolder.ResolveCleanParentFolder("Assets/CustomEvents/Channels"));
            Assert.AreEqual("Assets/Gameplay", StateMachineScaffolder.ResolveCleanParentFolder("Assets/Gameplay/Enums"));
            Assert.AreEqual("Assets/Gameplay/AI", StateMachineScaffolder.ResolveCleanParentFolder("Assets/Gameplay/AI"));
        }

        [Test]
        public void BuildMachineFolderFilesInMemory_FromExistingEnum_GeneratesPrivateMachineRouterAndStates()
        {
            var request = new StateMachineScaffoldRequest
            {
                BaseName = "Enemy",
                EnumName = "EnemyState",
                EnumNamespace = "MyGame.AI",
                TargetNamespace = "MyGame.AI",
                GenerateEnumScript = false,
                Variant = StateMachineVariant.PrivateFiniteStateMachine,
                StateNames = new[] { "Idle", "Patrol", "Chase" }
            };

            List<GeneratedScriptFile> files = StateMachineScaffolder.BuildMachineFolderFilesInMemory(request);
            string[] paths = files.Select(f => f.RelativePath).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "EnemyStateMachine.cs",
                "EnemyEventToState.cs",
                "States/EnemyIdleState.cs",
                "States/EnemyPatrolState.cs",
                "States/EnemyChaseState.cs"
            }, paths);

            GeneratedScriptFile machineFile = files.First(f => f.RelativePath == "EnemyStateMachine.cs");
            StringAssert.Contains("namespace MyGame.AI", machineFile.Content);
            StringAssert.Contains("class EnemyStateMachine : FiniteStateMachine<EnemyState>", machineFile.Content);
            StringAssert.Contains("RegisterState(EnemyState.Idle, new EnemyIdleState());", machineFile.Content);
        }

        [Test]
        public void BuildCentralChannelFileInMemory_PlacesChannelInCentralNamespace_WithQualifiedEnumType()
        {
            var request = new StateMachineScaffoldRequest
            {
                BaseName = "GameFlow",
                EnumName = "GameFlowState",
                EnumNamespace = "MyGame.Flow",
                TargetNamespace = "MyGame.Flow",
                GenerateEnumScript = true,
                Variant = StateMachineVariant.ChannelStateMachine,
                StateNames = new[] { "Boot", "Playing" }
            };

            List<GeneratedScriptFile> machineFiles = StateMachineScaffolder.BuildMachineFolderFilesInMemory(request);
            string[] machinePaths = machineFiles.Select(f => f.RelativePath).ToArray();

            // Le script *EventChannel.cs n'est plus mélangé dans le dossier de la State Machine
            CollectionAssert.AreEqual(new[]
            {
                "GameFlowState.cs",
                "GameFlowChannelStateMachine.cs",
                "GameFlowEventToState.cs",
                "States/GameFlowBootState.cs",
                "States/GameFlowPlayingState.cs"
            }, machinePaths);

            GeneratedScriptFile centralChannel = StateMachineScaffolder.BuildCentralChannelFileInMemory(request);
            Assert.AreEqual("GameFlowStateEventChannel.cs", centralChannel.RelativePath);
            StringAssert.Contains("class GameFlowStateEventChannel : EventChannel<MyGame.Flow.GameFlowState>", centralChannel.Content);
            Assert.AreEqual("Assets/Channels", EventChannelScriptGenerator.DefaultOutputFolder);

            // Vérifie que la génération sans namespace ne produit aucun bloc 'namespace'
            string noNamespaceScript = EventChannelScriptGenerator.BuildChannelScriptContent("DamageEventChannel", "DamageInfo", "Combat", "");
            Assert.IsFalse(noNamespaceScript.Contains("namespace "));
            StringAssert.Contains("class DamageEventChannel : EventChannel<DamageInfo>", noNamespaceScript);
            Assert.IsTrue(TalleyrandEventsSettings.IsValidChannelsSubfolder("Assets/Channels", out _));
            Assert.IsFalse(TalleyrandEventsSettings.IsValidChannelsSubfolder("Assets", out _));
            Assert.IsFalse(TalleyrandEventsSettings.IsValidChannelsSubfolder("Assets/Talleyrand/Events/Channels", out _));
        }
    }
}
