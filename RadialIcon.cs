using System;
using System.Collections.Generic;
using System.Reflection;
using Alta.QuickAccessActions;
using HarmonyLib;
using MelonLoader;
using TabletUILib;
using UnityEngine;
using UnityEngine.Rendering;

namespace ColorBlindMod
{
    // Assign an owned icon prefab just like ModBubbles. MakeBubble has the same
    // signature in the text-only and PC image-capable versions of TabletUILib.
    internal static class RadialIcon
    {
        private static FieldInfo prefabField;
        private static Mesh eyeMesh;
        private static Material eyeMaterial;
        private static GameObject eyePrefab;
        private static TabletBubble ownBubble;
        private static bool warned;

        internal static void Install(HarmonyLib.Harmony harmony, TabletBubble bubble)
        {
            try
            {
                Type wheel = typeof(TabletUI).Assembly.GetType("TabletUILib.TabletWheel");
                MethodInfo makeBubble = wheel == null ? null : AccessTools.Method(wheel, "MakeBubble",
                    new[] { typeof(NestingMenuAction), typeof(QuickAccessMenuAction), typeof(TabletBubble) });
                prefabField = AccessTools.Field(typeof(QuickAccessMenuAction), "prefab");
                if (makeBubble == null || prefabField == null || makeBubble.ReturnType != typeof(NestingMenuAction)
                    || !prefabField.FieldType.IsAssignableFrom(typeof(GameObject)))
                    throw new MissingMemberException("TabletUILib icon layout changed");
                ownBubble = bubble;
                harmony.Patch(makeBubble, postfix: new HarmonyMethod(typeof(RadialIcon), "AfterMakeBubble"));
                MelonLogger.Msg("Eye icon hooked into " + typeof(TabletUI).Assembly.ManifestModule.Name);
            }
            catch (Exception e) { Warn(e); }
        }

        private static void AfterMakeBubble(TabletBubble __2, NestingMenuAction __result)
        {
            if (!ReferenceEquals(__2, ownBubble) || __result == null) return;
            try
            {
                // Replace the whole icon prefab, not a text renderer that the library
                // might recreate. No other bubble or shared game template is changed.
                prefabField.SetValue(__result, GetPrefab());
                MelonLogger.Msg("Eye icon set on Colorblind bubble.");
            }
            catch (Exception e) { Warn(e); }
        }

        private static GameObject GetPrefab()
        {
            if (eyePrefab != null) return eyePrefab;
            EnsureResources();
            var root = new GameObject("ColorBlindMod eye prefab");
            try
            {
                // ModBubbles also keeps its active source prefab far below the world.
                // The wheel instantiates and positions its own copy inside the bubble.
                root.transform.position = new Vector3(0, -9999, 0);
                var face = new GameObject("Eye");
                face.transform.SetParent(root.transform, false);
                face.AddComponent<MeshFilter>().sharedMesh = eyeMesh;
                var renderer = face.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = eyeMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                UnityEngine.Object.DontDestroyOnLoad(root);
                eyePrefab = root;
                return eyePrefab;
            }
            catch { UnityEngine.Object.Destroy(root); throw; }
        }

        private static void EnsureResources()
        {
            if (eyeMaterial == null)
            {
                Shader shader = Shader.Find("Unlit/Color");
                if (shader == null || !shader.isSupported) shader = Shader.Find("Sprites/Default");
                if (shader == null || !shader.isSupported) throw new InvalidOperationException("No icon shader found");
                eyeMaterial = new Material(shader);
                eyeMaterial.name = "ColorBlindMod eye";
                eyeMaterial.hideFlags = HideFlags.HideAndDontSave;
                // Same light blue/teal tint used by ModBubbles' enabled icons.
                eyeMaterial.color = new Color(0.55f, 0.85f, 1f, 1f);
                if (eyeMaterial.HasProperty("_MainTex")) eyeMaterial.mainTexture = Texture2D.whiteTexture;
            }
            if (eyeMesh != null) return;

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            const int segments = 64;
            // Almond outline, with a clear gap around the round iris.
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                float x = Mathf.Cos(angle);
                float y = Mathf.Sin(angle);
                y *= Mathf.Abs(y); // Pointed corners, rather than an oval.
                vertices.Add(new Vector3(x * 0.070f, y * 0.038f, 0));
                vertices.Add(new Vector3(x * 0.059f, y * 0.029f, 0));
                if (i < segments) AddStrip(triangles, i * 2);
            }
            int irisStart = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                var direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                vertices.Add(direction * 0.021f);
                vertices.Add(direction * 0.011f);
                if (i < segments) AddStrip(triangles, irisStart + i * 2);
            }
            var colors = new Color[vertices.Count];
            for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
            eyeMesh = new Mesh();
            eyeMesh.name = "ColorBlindMod eye";
            eyeMesh.hideFlags = HideFlags.HideAndDontSave;
            eyeMesh.vertices = vertices.ToArray();
            eyeMesh.colors = colors;
            eyeMesh.triangles = triangles.ToArray();
            eyeMesh.RecalculateBounds();
        }

        private static void AddStrip(List<int> triangles, int index)
        {
            // Both windings make the flat icon visible from either side in VR.
            triangles.AddRange(new[] {
                index, index + 2, index + 1, index + 1, index + 2, index + 3,
                index + 1, index + 2, index, index + 3, index + 2, index + 1
            });
        }

        private static void Warn(Exception error)
        {
            if (warned) return;
            warned = true;
            MelonLogger.Warning("Eye icon didn't load; keeping COLOR text. " + error.Message);
        }
    }
}
