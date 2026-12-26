// Author: Clement PERSYN

#if DEBUG
using System;
using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>
    /// Bus interne de télémétrie Editor/Debug (entièrement absent des builds Release).
    /// Zéro allocation tant qu'aucun écouteur Editor (<c>EventChannelWindow</c>) n'est abonné.
    /// </summary>
    internal static class EventBusTelemetry
    {
        public readonly struct EventTraceRecord
        {
            public readonly EventChannelBase Channel;
            public readonly string ChannelName;
            public readonly string PayloadPreview;
            public readonly int ListenerCount;
            public readonly int FrameCount;
            public readonly float RealtimeSinceStartup;

            public EventTraceRecord(
                EventChannelBase channel,
                string channelName,
                string payloadPreview,
                int listenerCount,
                int frameCount,
                float realtimeSinceStartup)
            {
                Channel = channel;
                ChannelName = channelName;
                PayloadPreview = payloadPreview;
                ListenerCount = listenerCount;
                FrameCount = frameCount;
                RealtimeSinceStartup = realtimeSinceStartup;
            }
        }

        public static event Action<EventTraceRecord> EventRaised;

        public static bool IsListening => EventRaised != null;

        public static void NotifyVoidRaised(EventChannelBase channel, int listenerCount)
        {
            Action<EventTraceRecord> handler = EventRaised;
            if (handler == null || channel == null)
            {
                return;
            }

            handler.Invoke(new EventTraceRecord(
                channel,
                channel.name,
                "void",
                listenerCount,
                Time.frameCount,
                Time.realtimeSinceStartup));
        }

        public static void NotifyTypedRaised<T>(EventChannelBase channel, T payload, int listenerCount)
        {
            Action<EventTraceRecord> handler = EventRaised;
            if (handler == null || channel == null)
            {
                return;
            }

            string preview = payload != null ? payload.ToString() : "null";
            handler.Invoke(new EventTraceRecord(
                channel,
                channel.name,
                preview,
                listenerCount,
                Time.frameCount,
                Time.realtimeSinceStartup));
        }
    }
}
#endif
