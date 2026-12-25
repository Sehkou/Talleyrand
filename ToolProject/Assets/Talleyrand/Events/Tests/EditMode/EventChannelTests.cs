// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Talleyrand.Events.Tests.EditMode
{
    public sealed class EventChannelTests
    {
        private IntEventChannel _intChannel;
        private VoidEventChannel _voidChannel;

        [SetUp]
        public void SetUp()
        {
            _intChannel = ScriptableObject.CreateInstance<IntEventChannel>();
            _voidChannel = ScriptableObject.CreateInstance<VoidEventChannel>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_intChannel != null)
            {
                UnityEngine.Object.DestroyImmediate(_intChannel);
            }

            if (_voidChannel != null)
            {
                UnityEngine.Object.DestroyImmediate(_voidChannel);
            }
        }

        [Test]
        public void Raise_DeliversPayloadInFifoOrder_AndIgnoresDuplicateCallbackRegistration()
        {
            var received = new List<int>();
            Action<int> first = v => received.Add(v * 10);
            Action<int> second = v => received.Add(v + 1);

            _intChannel.Register(first);
            _intChannel.Register(first); // Doublon du même callback sur le même SO ignoré
            _intChannel.Register(second);

            Assert.AreEqual(2, _intChannel.ListenerCount);

            _intChannel.Raise(3);

            CollectionAssert.AreEqual(new[] { 30, 4 }, received);
        }

        [Test]
        public void UnregisterDuringRaise_PreventsRemovedListenerFromBeingInvoked()
        {
            bool secondCalled = false;
            Action second = () => secondCalled = true;
            Action first = () => _voidChannel.Unregister(second);

            _voidChannel.Register(first);
            _voidChannel.Register(second);

            _voidChannel.Raise();

            Assert.IsFalse(secondCalled);
            Assert.AreEqual(1, _voidChannel.ListenerCount);
        }

        [Test]
        public void RegisterDuringRaise_DoesNotInvokeNewListenerUntilNextRaise()
        {
            int lateCalls = 0;
            Action late = () => lateCalls++;
            Action first = () => _voidChannel.Register(late);

            _voidChannel.Register(first);
            _voidChannel.Raise();

            Assert.AreEqual(0, lateCalls);
            Assert.AreEqual(2, _voidChannel.ListenerCount);

            _voidChannel.Raise();
            Assert.AreEqual(1, lateCalls);
        }

        [Test]
        public void NestedRaiseAndUnregister_CompactsSafelyAfterOutermostDispatch()
        {
            var trace = new List<int>();
            bool reentered = false;
            Action<int> first = null;
            first = value =>
            {
                trace.Add(value);
                if (!reentered)
                {
                    reentered = true;
                    _intChannel.Unregister(first);
                    _intChannel.Raise(99);
                }
            };

            Action<int> second = value => trace.Add(value * 10);

            _intChannel.Register(first);
            _intChannel.Register(second);

            _intChannel.Raise(1);

            // Outer Raise(1): first logs 1, unregisters itself, calls nested Raise(99) -> only second runs (990), then outer continues -> second runs (10)
            CollectionAssert.AreEqual(new[] { 1, 990, 10 }, trace);
            Assert.AreEqual(1, _intChannel.ListenerCount);
        }

        [Test]
        public void ListenerException_IsLoggedAndDoesNotBlockSubsequentListeners()
        {
            bool secondCalled = false;

            _voidChannel.Register(() => throw new InvalidOperationException("Simulated listener failure"));
            _voidChannel.Register(() => secondCalled = true);

            LogAssert.Expect(LogType.Exception, new Regex("Simulated listener failure"));
            _voidChannel.Raise();

            Assert.IsTrue(secondCalled);
        }

        [Test]
        public void EventSubscriptionDispose_IsIdempotentAndUnregistersCleanly()
        {
            int voidCalls = 0;
            int intCalls = 0;

            EventSubscription voidSub = _voidChannel.Register(() => voidCalls++);
            EventSubscription<int> intSub = _intChannel.Register(_ => intCalls++);

            voidSub.Dispose();
            voidSub.Dispose();
            intSub.Dispose();
            intSub.Dispose();

            _voidChannel.Raise();
            _intChannel.Raise(42);

            Assert.AreEqual(0, voidCalls);
            Assert.AreEqual(0, intCalls);
            Assert.AreEqual(0, _voidChannel.ListenerCount);
            Assert.AreEqual(0, _intChannel.ListenerCount);
        }

        [Test]
        public void ClearListenersDuringRaise_CancelsRemainingCallbacks()
        {
            bool secondCalled = false;
            _voidChannel.Register(() => _voidChannel.ClearListeners());
            _voidChannel.Register(() => secondCalled = true);

            _voidChannel.Raise();

            Assert.IsFalse(secondCalled);
            Assert.AreEqual(0, _voidChannel.ListenerCount);
        }
    }
}
