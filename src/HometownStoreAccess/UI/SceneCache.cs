using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HometownStoreAccess.UI
{
    /// <summary>
    /// Caches lookups of scene objects (including inactive ones) until the scene changes. Searching the
    /// whole scene is slow, and screens check whether they are open every frame, so a lookup that finds
    /// nothing backs off exponentially (3s -> 10s -> 30s) instead of stuttering every few seconds.
    /// </summary>
    internal static class SceneCache
    {
        private static readonly float[] NameBackoff = { 3f, 10f, 30f };
        private static readonly float[] TypeBackoff = { 1f, 5f, 20f };
        private const float EmptyListRetry = 3f;

        private static readonly Dictionary<string, GameObject> ByName = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        private static readonly Dictionary<string, float> NameMissUntil = new Dictionary<string, float>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> NameMissCount = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly Dictionary<Type, Object> ByType = new Dictionary<Type, Object>();
        private static readonly Dictionary<Type, float> TypeMissUntil = new Dictionary<Type, float>();
        private static readonly Dictionary<Type, int> TypeMissCount = new Dictionary<Type, int>();
        private static readonly Dictionary<Type, Array> Lists = new Dictionary<Type, Array>();
        private static readonly Dictionary<Type, float> ListUntil = new Dictionary<Type, float>();
        private static readonly Dictionary<Type, int> ListMissCount = new Dictionary<Type, int>();
        private static readonly List<GameObject> RootBuffer = new List<GameObject>(32);

        /// <summary>Number of full scene searches since the scene loaded (for the perf command).</summary>
        public static int Searches { get; private set; }

        /// <summary>Objects looked for by name that the loaded scene does not have (a game update may have renamed them).</summary>
        public static IEnumerable<string> NotFound
        {
            get
            {
                foreach (var kv in ByName) if (kv.Value == null) yield return kv.Key;
                foreach (var kv in ByType) if (kv.Value == null) yield return kv.Key.Name;
            }
        }

        public static void Clear()
        {
            ByName.Clear();
            NameMissUntil.Clear();
            NameMissCount.Clear();
            ByType.Clear();
            TypeMissUntil.Clear();
            TypeMissCount.Clear();
            Lists.Clear();
            ListUntil.Clear();
            ListMissCount.Clear();
            Searches = 0;
        }

        /// <summary>Finds a GameObject by name anywhere in the loaded scenes, active or not.</summary>
        public static GameObject Find(string name)
        {
            if (ByName.TryGetValue(name, out GameObject cached) && cached != null) return cached;
            float now = Time.unscaledTime;
            if (NameMissUntil.TryGetValue(name, out float until) && now < until) return null;
            Searches++;
            GameObject found = FindInLoadedScenes(name);
            ByName[name] = found;
            if (found == null)
            {
                NameMissCount.TryGetValue(name, out int misses);
                float wait = NameBackoff[Math.Min(misses, NameBackoff.Length - 1)];
                NameMissCount[name] = misses + 1;
                NameMissUntil[name] = now + wait;
            }
            else
            {
                NameMissUntil.Remove(name);
                NameMissCount.Remove(name);
            }
            return found;
        }

        private static GameObject FindInLoadedScenes(string name)
        {
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                RootBuffer.Clear();
                scene.GetRootGameObjects(RootBuffer);
                for (int r = 0; r < RootBuffer.Count; r++)
                {
                    GameObject hit = FindInTree(RootBuffer[r].transform, name);
                    if (hit != null) return hit;
                }
            }
            return null;
        }

        private static GameObject FindInTree(Transform t, string name)
        {
            if (t.name == name) return t.gameObject;
            int n = t.childCount;
            for (int i = 0; i < n; i++)
            {
                GameObject hit = FindInTree(t.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
        }

        /// <summary>The scene's component (or object) of type <typeparamref name="T"/>, active or not.</summary>
        public static T Get<T>() where T : Object
        {
            Type type = typeof(T);
            if (ByType.TryGetValue(type, out Object cached) && cached != null) return (T)cached;
            float now = Time.unscaledTime;
            if (TypeMissUntil.TryGetValue(type, out float until) && now < until) return null;
            Searches++;
            T found = Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
            ByType[type] = found;
            if (found == null)
            {
                TypeMissCount.TryGetValue(type, out int misses);
                float wait = TypeBackoff[Math.Min(misses, TypeBackoff.Length - 1)];
                TypeMissCount[type] = misses + 1;
                TypeMissUntil[type] = now + wait;
            }
            else
            {
                TypeMissUntil.Remove(type);
                TypeMissCount.Remove(type);
            }
            return found;
        }

        /// <summary>
        /// Every component of type <typeparamref name="T"/> in the loaded scenes, active or not. Meant for
        /// objects that are part of the scene (not created while playing).
        /// </summary>
        public static T[] All<T>() where T : Component
        {
            Type type = typeof(T);
            float now = Time.unscaledTime;
            if (Lists.TryGetValue(type, out Array cached))
            {
                var list = (T[])cached;
                bool intact = list.Length > 0 || (ListUntil.TryGetValue(type, out float until) && now < until);
                foreach (T c in list)
                {
                    if (c == null) { intact = false; break; }
                }
                if (intact) return list;
            }
            Searches++;
            T[] found = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Lists[type] = found;
            if (found.Length == 0)
            {
                ListMissCount.TryGetValue(type, out int misses);
                float wait = TypeBackoff[Math.Min(misses, TypeBackoff.Length - 1)];
                ListMissCount[type] = misses + 1;
                ListUntil[type] = now + wait;
            }
            else
            {
                ListMissCount.Remove(type);
                ListUntil[type] = now + EmptyListRetry;
            }
            return found;
        }

        /// <summary>A scene was added to the loaded ones: lists of components are gathered again.</summary>
        public static void SceneAdded()
        {
            Lists.Clear();
            ListUntil.Clear();
            ListMissCount.Clear();
            TypeMissUntil.Clear();
            TypeMissCount.Clear();
            NameMissUntil.Clear();
            NameMissCount.Clear();
        }

        /// <summary>Finds a direct or nested child by name under a parent (including inactive), without allocating arrays.</summary>
        public static GameObject FindChild(GameObject parent, string name)
        {
            if (parent == null) return null;
            return FindInTree(parent.transform, name);
        }
    }
}
