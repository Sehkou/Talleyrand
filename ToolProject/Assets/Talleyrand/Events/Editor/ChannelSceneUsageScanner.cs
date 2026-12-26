// Author: Clement PERSYN

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>Rôle d'un objet vis-à-vis d'un <see cref="EventChannelBase"/>.</summary>
    internal enum ChannelUserRole
    {
        /// <summary>Abonné actif au runtime via <c>Register()</c>.</summary>
        ActiveListener = 0,

        /// <summary>Composant de scène possédant une référence vers le channel (émetteur ou listener inactif).</summary>
        SceneReference = 1
    }

    /// <summary>Entrée représentant un objet de la scène (ou instance C#) connaissant un channel donné.</summary>
    internal readonly struct ChannelKnownUser
    {
        public readonly UnityEngine.Object UnityTarget;
        public readonly GameObject SceneGameObject;
        public readonly string Title;
        public readonly string Detail;
        public readonly ChannelUserRole Role;
        public readonly bool IsActiveInHierarchy;

        public ChannelKnownUser(
            UnityEngine.Object unityTarget,
            GameObject sceneGameObject,
            string title,
            string detail,
            ChannelUserRole role,
            bool isActiveInHierarchy)
        {
            UnityTarget = unityTarget;
            SceneGameObject = sceneGameObject;
            Title = title;
            Detail = detail;
            Role = role;
            IsActiveInHierarchy = isActiveInHierarchy;
        }
    }

    /// <summary>
    /// Recense tous les objets qui connaissent un <see cref="EventChannelBase"/> :
    /// 1) Les abonnés actifs au runtime (<c>Register</c>, y compris purement C# ou dynamiques),
    /// 2) Tous les composants présents dans les scènes chargées (actifs ou inactifs) référençant cet asset
    ///    dans un champ direct, un tableau, une liste ou une struct de liaison (ex. <c>VoidEventEmitter</c>, <c>EventToState</c>).
    /// </summary>
    internal static class ChannelSceneUsageScanner
    {
        private static readonly Dictionary<Type, FieldInfo[]> TypeFieldsCache = new Dictionary<Type, FieldInfo[]>();
        private static readonly Dictionary<Type, FieldInfo[]> StructFieldsCache = new Dictionary<Type, FieldInfo[]>();

        public static List<ChannelKnownUser> FindKnownUsers(EventChannelBase channel)
        {
            var results = new List<ChannelKnownUser>();
            if (channel == null)
            {
                return results;
            }

            var activeSubscriberObjects = new HashSet<UnityEngine.Object>();

#if DEBUG
            var delegates = new List<Delegate>();
            channel.CollectDebugSubscribers(delegates);

            for (int i = 0; i < delegates.Count; i++)
            {
                Delegate del = delegates[i];
                if (del == null)
                {
                    continue;
                }

                object rawTarget = del.Target;
                string methodName = del.Method != null ? del.Method.Name : "Invoke";

                if (rawTarget is IDebugChannelSubscriberOwner ownerWrapper && ownerWrapper.DebugOwner != null)
                {
                    rawTarget = ownerWrapper.DebugOwner;
                }

                if (rawTarget is Component comp && comp != null)
                {
                    activeSubscriberObjects.Add(comp);
                    GameObject go = comp.gameObject;
                    results.Add(new ChannelKnownUser(
                        unityTarget: go,
                        sceneGameObject: go,
                        title: go.name,
                        detail: $"{comp.GetType().Name}.{methodName}()",
                        role: ChannelUserRole.ActiveListener,
                        isActiveInHierarchy: go.activeInHierarchy));
                }
                else if (rawTarget is UnityEngine.Object uObj && uObj != null)
                {
                    activeSubscriberObjects.Add(uObj);
                    results.Add(new ChannelKnownUser(
                        unityTarget: uObj,
                        sceneGameObject: null,
                        title: uObj.name,
                        detail: $"{uObj.GetType().Name}.{methodName}()",
                        role: ChannelUserRole.ActiveListener,
                        isActiveInHierarchy: true));
                }
                else
                {
                    string ownerType = rawTarget != null
                        ? rawTarget.GetType().Name
                        : (del.Method?.DeclaringType?.Name ?? "Static");

                    results.Add(new ChannelKnownUser(
                        unityTarget: null,
                        sceneGameObject: null,
                        title: $"{ownerType} (C#)",
                        detail: $"{methodName}()",
                        role: ChannelUserRole.ActiveListener,
                        isActiveInHierarchy: true));
                }
            }
#endif

            // Scan rapide de tous les MonoBehaviours des scènes ouvertes (inclut les émetteurs et les objets désactivés)
            MonoBehaviour[] behaviours = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            for (int i = 0; i < behaviours.Length; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null || activeSubscriberObjects.Contains(mb))
                {
                    continue;
                }

                if (TryFindReferenceField(mb, channel, out string matchedFieldName))
                {
                    GameObject go = mb.gameObject;
                    results.Add(new ChannelKnownUser(
                        unityTarget: go,
                        sceneGameObject: go,
                        title: go.name,
                        detail: $"{mb.GetType().Name} • {matchedFieldName}",
                        role: ChannelUserRole.SceneReference,
                        isActiveInHierarchy: go.activeInHierarchy && mb.enabled));
                }
            }

            return results;
        }

        private static bool TryFindReferenceField(MonoBehaviour instance, EventChannelBase targetChannel, out string fieldLabel)
        {
            FieldInfo[] fields = GetCachedBehaviourFields(instance.GetType());
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                object val = field.GetValue(instance);
                if (val == null)
                {
                    continue;
                }

                if (ReferenceEquals(val, targetChannel))
                {
                    fieldLabel = field.Name;
                    return true;
                }

                if (val is IList list)
                {
                    for (int idx = 0; idx < list.Count; idx++)
                    {
                        object elem = list[idx];
                        if (elem == null)
                        {
                            continue;
                        }

                        if (ReferenceEquals(elem, targetChannel))
                        {
                            fieldLabel = $"{field.Name}[{idx}]";
                            return true;
                        }

                        if (elem.GetType().IsValueType && !elem.GetType().IsPrimitive && !elem.GetType().IsEnum)
                        {
                            if (StructContainsReference(elem, targetChannel))
                            {
                                fieldLabel = $"{field.Name}[{idx}]";
                                return true;
                            }
                        }
                    }
                }
            }

            fieldLabel = null;
            return false;
        }

        private static bool StructContainsReference(object boxedStruct, EventChannelBase targetChannel)
        {
            Type structType = boxedStruct.GetType();
            if (!StructFieldsCache.TryGetValue(structType, out FieldInfo[] fields))
            {
                FieldInfo[] all = structType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var relevant = new List<FieldInfo>();
                for (int i = 0; i < all.Length; i++)
                {
                    if (typeof(EventChannelBase).IsAssignableFrom(all[i].FieldType))
                    {
                        relevant.Add(all[i]);
                    }
                }
                fields = relevant.Count == 0 ? Array.Empty<FieldInfo>() : relevant.ToArray();
                StructFieldsCache[structType] = fields;
            }

            for (int i = 0; i < fields.Length; i++)
            {
                if (ReferenceEquals(fields[i].GetValue(boxedStruct), targetChannel))
                {
                    return true;
                }
            }

            return false;
        }

        private static FieldInfo[] GetCachedBehaviourFields(Type behaviourType)
        {
            if (TypeFieldsCache.TryGetValue(behaviourType, out FieldInfo[] cached))
            {
                return cached;
            }

            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var collected = new List<FieldInfo>();

            Type cursor = behaviourType;
            while (cursor != null && cursor != typeof(MonoBehaviour) && cursor != typeof(Behaviour) && cursor != typeof(Component))
            {
                FieldInfo[] declared = cursor.GetFields(Flags);
                for (int i = 0; i < declared.Length; i++)
                {
                    FieldInfo f = declared[i];
                    Type ft = f.FieldType;

                    if (typeof(EventChannelBase).IsAssignableFrom(ft) || typeof(IList).IsAssignableFrom(ft))
                    {
                        collected.Add(f);
                    }
                }

                cursor = cursor.BaseType;
            }

            FieldInfo[] array = collected.Count == 0 ? Array.Empty<FieldInfo>() : collected.ToArray();
            TypeFieldsCache[behaviourType] = array;
            return array;
        }
    }
}
