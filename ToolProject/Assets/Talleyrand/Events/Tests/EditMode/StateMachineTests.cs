// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Talleyrand.Events.StateMachine;
using UnityEngine;
using UnityEngine.TestTools;

namespace Talleyrand.Events.Tests.EditMode
{
    public enum TestActorState
    {
        Idle = 0,
        Patrol = 1,
        Chase = 2,
        Attack = 3
    }

    internal sealed class TestActorStateEventChannel : EventChannel<TestActorState> { }

    internal sealed class TrackingActorState : FiniteState<TestActorState>
    {
        private readonly List<string> _log;
        private readonly string _label;
        private readonly TestActorState? _autoTransitionOnEnter;

        public int EnterCount { get; private set; }
        public int ExecuteCount { get; private set; }
        public int FixedExecuteCount { get; private set; }
        public int ExitCount { get; private set; }

        public TrackingActorState(string label, List<string> log = null, TestActorState? autoTransitionOnEnter = null)
        {
            _label = label;
            _log = log;
            _autoTransitionOnEnter = autoTransitionOnEnter;
        }

        public void TriggerTransition(TestActorState next) => RequestTransition(next);

        public override void Enter()
        {
            EnterCount++;
            _log?.Add($"{_label}.Enter.Begin");
            if (_autoTransitionOnEnter.HasValue)
            {
                RequestTransition(_autoTransitionOnEnter.Value);
            }
            _log?.Add($"{_label}.Enter.End");
        }

        public override void Execute() => ExecuteCount++;

        public override void FixedExecute() => FixedExecuteCount++;

        public override void Exit()
        {
            ExitCount++;
            _log?.Add($"{_label}.Exit");
        }
    }

    internal sealed class TestActorFsm : FiniteStateMachine<TestActorState>
    {
        public TrackingActorState IdleState { get; private set; }
        public TrackingActorState PatrolState { get; private set; }
        public TrackingActorState ChaseState { get; private set; }

        private Action<TestActorFsm> _customSetup;

        public void Configure(TestActorState startState, Action<TestActorFsm> customSetup = null)
        {
            m_StartState = startState;
            _customSetup = customSetup;
        }

        public void RegisterCustom(TestActorState key, FiniteState<TestActorState> state) => RegisterState(key, state);

        public void TickUpdate() => Update();

        public void TickFixedUpdate() => FixedUpdate();

        protected override void InitStates()
        {
            if (_customSetup != null)
            {
                _customSetup.Invoke(this);
                return;
            }

            IdleState = new TrackingActorState("Idle");
            PatrolState = new TrackingActorState("Patrol");
            ChaseState = new TrackingActorState("Chase");

            RegisterState(TestActorState.Idle, IdleState);
            RegisterState(TestActorState.Patrol, PatrolState);
            RegisterState(TestActorState.Chase, ChaseState);
        }
    }

    internal sealed class TestChannelFsm : ChannelStateMachine<TestActorState>
    {
        public void ConfigureChannels(
            TestActorState startState,
            EventChannel<TestActorState> changeChannel,
            EventChannel<TestActorState> enteredChannel,
            EventChannel<TestActorState> exitedChannel)
        {
            m_StartState = startState;
            m_ChangeStatesChannel = changeChannel;
            m_StateEnteredChannel = enteredChannel;
            m_StateExitedChannel = exitedChannel;
        }

        // En EditMode hors Play Mode, Unity n'invoque pas automatiquement OnEnable/OnDisable sur AddComponent.
        public void SimulateOnEnable() => OnEnable();

        public void SimulateOnDisable() => OnDisable();

        protected override void InitStates()
        {
            RegisterState(TestActorState.Idle, new TrackingActorState("Idle"));
            RegisterState(TestActorState.Patrol, new TrackingActorState("Patrol"));
            RegisterState(TestActorState.Chase, new TrackingActorState("Chase"));
        }
    }

    internal sealed class TestEventToStateRouter : EventToState<TestActorState>
    {
        public void SimulateOnEnable() => OnEnable();

        public void SimulateOnDisable() => OnDisable();
    }

    public sealed class StateMachineTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        private GameObject CreateTrackedObject(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go;
        }

        private TAsset CreateTrackedAsset<TAsset>() where TAsset : ScriptableObject
        {
            TAsset asset = ScriptableObject.CreateInstance<TAsset>();
            _createdObjects.Add(asset);
            return asset;
        }

        [Test]
        public void PrivateFsm_TransitionsViaInternalAction_AndIsolatesMultipleActorInstances()
        {
            TestActorFsm actorA = CreateTrackedObject("ActorA").AddComponent<TestActorFsm>();
            TestActorFsm actorB = CreateTrackedObject("ActorB").AddComponent<TestActorFsm>();

            actorA.Configure(TestActorState.Idle);
            actorB.Configure(TestActorState.Idle);

            actorA.InitializeIfNeeded();
            actorB.InitializeIfNeeded();

            var observedTransitionsA = new List<(TestActorState from, TestActorState to)>();
            actorA.StateChanged += (from, to) => observedTransitionsA.Add((from, to));

            actorA.IdleState.TriggerTransition(TestActorState.Chase);
            actorA.TickUpdate();
            actorA.TickFixedUpdate();

            Assert.AreEqual(TestActorState.Chase, actorA.CurrentState);
            Assert.AreEqual(TestActorState.Idle, actorA.PreviousState);
            Assert.AreEqual(1, actorA.IdleState.ExitCount);
            Assert.AreEqual(1, actorA.ChaseState.EnterCount);
            Assert.AreEqual(1, actorA.ChaseState.ExecuteCount);
            Assert.AreEqual(1, actorA.ChaseState.FixedExecuteCount);
            CollectionAssert.AreEqual(new[] { (TestActorState.Idle, TestActorState.Chase) }, observedTransitionsA);

            Assert.AreEqual(TestActorState.Idle, actorB.CurrentState);
            Assert.AreEqual(0, actorB.IdleState.ExitCount);
        }

        [Test]
        public void SelfTransition_IsIgnoredUnlessForceRestartIsTrue()
        {
            TestActorFsm actor = CreateTrackedObject("Actor").AddComponent<TestActorFsm>();
            actor.Configure(TestActorState.Idle);
            actor.InitializeIfNeeded();

            Assert.AreEqual(1, actor.IdleState.EnterCount);

            actor.IdleState.TriggerTransition(TestActorState.Idle);
            Assert.AreEqual(1, actor.IdleState.EnterCount);
            Assert.AreEqual(0, actor.IdleState.ExitCount);

            actor.DebugForceTransition(TestActorState.Idle, forceRestart: true);
            Assert.AreEqual(2, actor.IdleState.EnterCount);
            Assert.AreEqual(1, actor.IdleState.ExitCount);
        }

        [Test]
        public void ReentrantTransitionInEnter_CompletesEnterBeforeExecutingQueuedTransition()
        {
            var trace = new List<string>();
            TestActorFsm actor = CreateTrackedObject("Actor").AddComponent<TestActorFsm>();

            actor.Configure(TestActorState.Idle, fsm =>
            {
                fsm.RegisterCustom(TestActorState.Idle, new TrackingActorState("Idle", trace));
                fsm.RegisterCustom(TestActorState.Patrol, new TrackingActorState("Patrol", trace, autoTransitionOnEnter: TestActorState.Chase));
                fsm.RegisterCustom(TestActorState.Chase, new TrackingActorState("Chase", trace));
            });

            actor.InitializeIfNeeded();
            trace.Clear();

            actor.DebugForceTransition(TestActorState.Patrol, forceRestart: false);

            Assert.AreEqual(TestActorState.Chase, actor.CurrentState);
            CollectionAssert.AreEqual(new[]
            {
                "Idle.Exit",
                "Patrol.Enter.Begin",
                "Patrol.Enter.End",
                "Patrol.Exit",
                "Chase.Enter.Begin",
                "Chase.Enter.End"
            }, trace);
        }

        [Test]
        public void InfiniteTransitionLoop_IsAbortedByCircuitBreakerWithoutStackOverflow()
        {
            TestActorFsm actor = CreateTrackedObject("LoopActor").AddComponent<TestActorFsm>();
            actor.Configure(TestActorState.Idle, fsm =>
            {
                fsm.RegisterCustom(TestActorState.Idle, new TrackingActorState("Idle"));
                fsm.RegisterCustom(TestActorState.Patrol, new TrackingActorState("Patrol", autoTransitionOnEnter: TestActorState.Chase));
                fsm.RegisterCustom(TestActorState.Chase, new TrackingActorState("Chase", autoTransitionOnEnter: TestActorState.Patrol));
            });

            actor.InitializeIfNeeded();

            LogAssert.Expect(LogType.Error, new Regex("Infinite transition loop aborted"));
            actor.DebugForceTransition(TestActorState.Patrol, forceRestart: false);
        }

        [Test]
        public void SharingSingleStateInstanceAcrossTwoMachines_ThrowsInvalidOperationException()
        {
            var sharedState = new TrackingActorState("Shared");

            TestActorFsm actorA = CreateTrackedObject("ActorA").AddComponent<TestActorFsm>();
            TestActorFsm actorB = CreateTrackedObject("ActorB").AddComponent<TestActorFsm>();

            actorA.Configure(TestActorState.Idle, fsm => fsm.RegisterCustom(TestActorState.Idle, sharedState));
            actorB.Configure(TestActorState.Idle, fsm => fsm.RegisterCustom(TestActorState.Idle, sharedState));

            actorA.InitializeIfNeeded();
            Assert.Throws<InvalidOperationException>(() => actorB.InitializeIfNeeded());
        }

        [Test]
        public void EventToStateMultiTable_RoutesMultipleVoidChannelsToLocalFsm_AndUnsubscribesOnDisable()
        {
            VoidEventChannel onSpotted = CreateTrackedAsset<VoidEventChannel>();
            VoidEventChannel onInRange = CreateTrackedAsset<VoidEventChannel>();
            VoidEventChannel onLostTarget = CreateTrackedAsset<VoidEventChannel>();

            GameObject go = CreateTrackedObject("RoutedActor");
            TestActorFsm fsm = go.AddComponent<TestActorFsm>();
            fsm.Configure(TestActorState.Idle, m =>
            {
                m.RegisterCustom(TestActorState.Idle, new TrackingActorState("Idle"));
                m.RegisterCustom(TestActorState.Chase, new TrackingActorState("Chase"));
                m.RegisterCustom(TestActorState.Attack, new TrackingActorState("Attack"));
            });
            fsm.InitializeIfNeeded();

            TestEventToStateRouter router = go.AddComponent<TestEventToStateRouter>();
            router.SetTargetStateMachine(fsm);
            router.AddBinding(onSpotted, TestActorState.Chase);
            router.AddBinding(onInRange, TestActorState.Attack);
            router.AddBinding(onLostTarget, TestActorState.Idle);
            router.SimulateOnEnable();

            onSpotted.Raise();
            Assert.AreEqual(TestActorState.Chase, fsm.CurrentState);

            onInRange.Raise();
            Assert.AreEqual(TestActorState.Attack, fsm.CurrentState);

            onLostTarget.Raise();
            Assert.AreEqual(TestActorState.Idle, fsm.CurrentState);

            router.SimulateOnDisable();
            onSpotted.Raise();
            Assert.AreEqual(TestActorState.Idle, fsm.CurrentState);
        }

        [Test]
        public void ChannelStateMachine_ReactsToChangeChannel_AndEmitsEnteredAndExitedChannels()
        {
            TestActorStateEventChannel changeChannel = CreateTrackedAsset<TestActorStateEventChannel>();
            TestActorStateEventChannel enteredChannel = CreateTrackedAsset<TestActorStateEventChannel>();
            TestActorStateEventChannel exitedChannel = CreateTrackedAsset<TestActorStateEventChannel>();

            var enteredHistory = new List<TestActorState>();
            var exitedHistory = new List<TestActorState>();
            enteredChannel.Register(s => enteredHistory.Add(s));
            exitedChannel.Register(s => exitedHistory.Add(s));

            GameObject go = CreateTrackedObject("GlobalFlow");
            TestChannelFsm channelFsm = go.AddComponent<TestChannelFsm>();
            channelFsm.ConfigureChannels(TestActorState.Idle, changeChannel, enteredChannel, exitedChannel);
            channelFsm.SimulateOnEnable();
            channelFsm.InitializeIfNeeded();

            changeChannel.Raise(TestActorState.Patrol);
            changeChannel.Raise(TestActorState.Chase);

            Assert.AreEqual(TestActorState.Chase, channelFsm.CurrentState);
            CollectionAssert.AreEqual(new[] { TestActorState.Idle, TestActorState.Patrol, TestActorState.Chase }, enteredHistory);
            CollectionAssert.AreEqual(new[] { TestActorState.Idle, TestActorState.Patrol }, exitedHistory);

            channelFsm.SimulateOnDisable();
            changeChannel.Raise(TestActorState.Idle);
            Assert.AreEqual(TestActorState.Chase, channelFsm.CurrentState);
        }
    }
}
