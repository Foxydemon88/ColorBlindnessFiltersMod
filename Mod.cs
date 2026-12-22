using System;
using System.IO;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using TabletUILib;
using TavernLib.ModdingApi;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.PostProcessing;

[assembly: MelonInfo(typeof(ColorBlindMod.Mod), "ColorBlindMod", "0.1.6", "Keyon")]
[assembly: MelonGame(null, "A Township Tale")]
[assembly: MelonAdditionalDependencies("TabletUILib", "TavernLib")]

namespace ColorBlindMod
{
    [TavernMod(ModSide.Client)]
    public sealed class Mod : MelonMod
    {
        internal static FilterSettings Settings = new FilterSettings();
        internal static float[] Matrix = FilterMath.Matrix(Settings);
        internal static string SaveStatus = "";
        internal static float LastApplied = -100;
        internal static string RenderError;
        private static string settingsPath;
        private static float saveAt = -1;
        private static bool ready;
        private static float notificationUntil = -1;
        private GUIStyle notificationStyle;
        private bool menuOpen;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;
        private Rect window = new Rect(30, 30, 440, 580);

        public override void OnInitializeMelon()
        {
            settingsPath = Path.Combine(MelonEnvironment.UserDataDirectory, "ColorBlindMod.cfg");
            try { Settings = SettingsStore.Load(settingsPath); }
            catch (Exception e) { SaveStatus = "Couldn't load your settings. Using defaults."; LoggerInstance.Warning(e.Message); }
            Matrix = FilterMath.Matrix(Settings);
            // UpdateSettings resets and blends the camera's settings first. Applying after
            // that avoids accumulation and automatically restores the game when disabled.
            var method = AccessTools.Method(typeof(PostProcessManager), "UpdateSettings",
                new[] { typeof(PostProcessLayer), typeof(Camera) });
            if (method == null) { RenderError = "Filter doesn't work with this game version"; return; }
            HarmonyInstance.Patch(method, postfix: new HarmonyMethod(typeof(GradingPatch), "AfterSettings"));
            ready = true;
            var bubble = TabletUI.AddBubble("Colorblind", "COLOR")
                .App("Settings", "SET", Home)
                .Toggle("Filter", "ON", () => Settings.Enabled, SetEnabled)
                .Action("Next type", "NEXT", NextPreset)
                .Action("Weaker", "-", () => SetStrength(Settings.Strength - 0.1f))
                .Action("Stronger", "+", () => SetStrength(Settings.Strength + 0.1f));
            RadialIcon.Install(HarmonyInstance, bubble);
            LoggerInstance.Msg("F8 opens settings. On the wheel, pick Colorblind. Settings file: " + settingsPath);
        }

        public override void OnUpdate()
        {
            // ATT uses the Input System package exclusively; UnityEngine.Input no worky.
            var keyboard = Keyboard.current;
            if (Application.isFocused && keyboard != null)
            {
                if (keyboard.f8Key.wasPressedThisFrame) SetMenuOpen(!menuOpen);
                if (menuOpen && keyboard.escapeKey.wasPressedThisFrame) SetMenuOpen(false);
            }
            if (saveAt >= 0 && Time.unscaledTime >= saveAt) Save();
        }

        public override void OnLateUpdate()
        {
            // Keep the desktop controls usable if the game relocks its mouse in Update.
            if (menuOpen && Application.isFocused)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        public override void OnDeinitializeMelon()
        {
            if (saveAt >= 0) Save();
            SetMenuOpen(false);
            ready = false;
        }

        private void SetMenuOpen(bool value)
        {
            if (value == menuOpen) return;
            menuOpen = value;
            if (value)
            {
                previousCursorLock = Cursor.lockState;
                previousCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = previousCursorLock;
                Cursor.visible = previousCursorVisible;
                if (saveAt >= 0) Save();
            }
        }

        internal static bool Ready { get { return ready; } }
        private static void Change(bool immediate)
        {
            Settings.Normalize();
            Matrix = FilterMath.Matrix(Settings);
            // notif
            notificationUntil = Time.realtimeSinceStartup + 5f;
            if (immediate) Save();
            else { saveAt = Time.unscaledTime + 0.4f; SaveStatus = "Saving..."; }
        }
        private static void Save()
        {
            saveAt = -1;
            try { SettingsStore.Save(settingsPath, Settings); SaveStatus = "Saved"; }
            catch (Exception e) { SaveStatus = "Couldn't save. Try Save again."; MelonLogger.Warning("ColorBlindMod: " + e.Message); }
        }
        private static void SetEnabled(bool value) { Settings.Enabled = value; Change(true); }
        private static void SetPreset(int value) { Settings.Preset = (VisionPreset)value; Change(true); }
        private static void NextPreset() { SetPreset(((int)Settings.Preset + 1) % FilterMath.Labels.Length); }
        private static void SetStrength(float value) { Settings.Strength = value; Change(true); }
        private static void Reset() { Settings = new FilterSettings(); Change(true); }
        private static string Status()
        {
            if (!Settings.Enabled) return "Filter off";
            if (RenderError != null) return RenderError;
            return Time.unscaledTime - LastApplied < 2 ? "Filter on" : "Filter isn't showing yet";
        }
        private static Page Home()
        {
            return new Page("Colorblind", Status())
                .Toggle("Filter", () => Settings.Enabled, SetEnabled)
                .Link("Type", FilterMath.Labels[(int)Settings.Preset], Presets)
                .Slider("Strength (%)", () => Settings.Strength * 100f, v => SetStrength(v / 100f), 0f, FilterSettings.MaxStrength * 100f, 5f)
                .Link("More settings", FineTuning);
        }
        private static Page Presets()
        {
            var page = new Page("Type", "Pick what looks best to you");
            for (int i = 0; i < FilterMath.Labels.Length; i++)
            {
                int index = i;
                page.Button(FilterMath.Labels[i], (int)Settings.Preset == i ? "Picked" : "Pick", () => SetPreset(index));
            }
            return page;
        }
        private static Page FineTuning()
        {
            return new Page("More settings", SaveStatus)
                .Slider("Contrast", () => Settings.Contrast, v => { Settings.Contrast = v; Change(true); }, -50f, 50f, 5f)
                .Slider("Brightness mix (achromatopsia / achromatomaly)", () => Settings.LuminanceBias, v => { Settings.LuminanceBias = v; Change(true); }, -1f, 1f, 0.1f)
                .Text("Try a type, then change the strength.")
                .Button("Save again", Save)
                .Button("Reset (turns filter off)", Reset);
        }

        public override void OnGUI()
        {
            if (!menuOpen && Time.realtimeSinceStartup >= notificationUntil) return;
            int oldDepth = GUI.depth;
            Color oldColor = GUI.color;
            Matrix4x4 oldMatrix = GUI.matrix;
            try
            {
                GUI.depth = -1000;
                GUI.color = Color.white;
                GUI.matrix = Matrix4x4.identity;
                if (menuOpen)
                {
                    window.width = Math.Min(440, Screen.width);
                    window.x = Mathf.Clamp(window.x, 0, Math.Max(0, Screen.width - window.width));
                    window.y = Mathf.Clamp(window.y, 0, Math.Max(0, Screen.height - window.height));
                    window = GUI.Window(0x43424D, window, DrawWindow, "Colorblind - F8 to close");
                }
                DrawNotification();
            }
            finally
            {
                GUI.depth = oldDepth;
                GUI.color = oldColor;
                GUI.matrix = oldMatrix;
            }
        }

        private void DrawNotification()
        {
            if (Time.realtimeSinceStartup >= notificationUntil) return;
            if (notificationStyle == null)
            {
                notificationStyle = new GUIStyle(GUI.skin.label);
                notificationStyle.fontSize = 19;
                notificationStyle.fontStyle = FontStyle.Bold;
                notificationStyle.alignment = TextAnchor.MiddleCenter;
                notificationStyle.wordWrap = true;
                notificationStyle.normal.textColor = Color.white;
            }
            float width = Math.Min(520, Math.Max(1, Screen.width - 24));
            var box = new Rect(Math.Max(0, Screen.width - width - 12), 12, width, 120);
            // Text and a neutral high-contrast panel convey status without color cues.
            GUI.color = new Color(0.06f, 0.06f, 0.06f, 0.96f);
            GUI.DrawTexture(box, Texture2D.whiteTexture);
            GUI.color = Color.white;
            string title = Settings.Enabled ? "Filter on" : "Filter off";
            string detail = Settings.Enabled
                ? (Status() == "Filter on" ? "Strength " + (Settings.Strength * 100).ToString("0") + "%" : Status())
                : "";
            GUI.Label(new Rect(box.x + 12, box.y + 8, box.width - 24, box.height - 16),
                title + "\n" + FilterMath.Labels[(int)Settings.Preset] + "\n" + detail, notificationStyle);
        }
        private void DrawWindow(int id)
        {
            GUILayout.Label(Status());
            bool enabled = GUILayout.Toggle(Settings.Enabled, "Filter on");
            if (enabled != Settings.Enabled) SetEnabled(enabled);
            GUILayout.Space(8);
            GUILayout.Label("Type");
            for (int i = 0; i < FilterMath.Labels.Length; i++)
                if (GUILayout.Button(((int)Settings.Preset == i ? "> " : "") + FilterMath.Labels[i])) SetPreset(i);
            GUILayout.Space(8);
            Slider("Strength", ref Settings.Strength, 0, FilterSettings.MaxStrength, true);
            Slider("Contrast", ref Settings.Contrast, -50, 50);
            if ((int)Settings.Preset >= (int)VisionPreset.Achromatopsia)
                Slider("Brightness mix", ref Settings.LuminanceBias, -1, 1);
            GUILayout.Label("Pick what looks best to you.");
            GUILayout.Label(SaveStatus);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Reset (filter off)")) Reset();
            if (GUILayout.Button("Save again")) Save();
            if (GUILayout.Button("Close")) SetMenuOpen(false);
            GUILayout.EndHorizontal();
            GUI.DragWindow(new Rect(0, 0, window.width, 22));
        }
        private static void Slider(string label, ref float value, float min, float max, bool percent = false)
        {
            GUILayout.Label(label + ": " + (percent ? (value * 100f).ToString("0") + "%" : value.ToString("0.00")));
            float next = GUILayout.HorizontalSlider(value, min, max);
            if (Math.Abs(next - value) > 0.0001f) { value = next; Change(false); }
        }
    }

    internal static class GradingPatch
    {
        private static readonly float[] gameMatrix = new float[9];
        private static readonly float[] result = new float[9];
        private static bool failed;

        internal static void AfterSettings(PostProcessLayer __0, Camera __1)
        {
            if (!Mod.Ready || !Mod.Settings.Enabled || failed || __1 == null || __0 == null) return;
            // Avoid reflections, thumbnails and secondary cameras that could filter twice.
            if (__1.cameraType != CameraType.Game || (__1 != Camera.main && !__1.stereoEnabled)) return;
            if (__1.targetTexture != null && !__1.stereoEnabled) return;
            try
            {
                var grading = __0.GetSettings<ColorGrading>();
                if (grading.gradingMode.value == GradingMode.External)
                { Mod.RenderError = "Filter can't run with the game's current color settings"; return; }
                var s = Mod.Settings;
                if (s.Strength == 0 && s.Contrast == 0)
                { Mod.RenderError = null; Mod.LastApplied = Time.unscaledTime; return; }
                gameMatrix[0] = grading.mixerRedOutRedIn.value / 100;
                gameMatrix[1] = grading.mixerRedOutGreenIn.value / 100;
                gameMatrix[2] = grading.mixerRedOutBlueIn.value / 100;
                gameMatrix[3] = grading.mixerGreenOutRedIn.value / 100;
                gameMatrix[4] = grading.mixerGreenOutGreenIn.value / 100;
                gameMatrix[5] = grading.mixerGreenOutBlueIn.value / 100;
                gameMatrix[6] = grading.mixerBlueOutRedIn.value / 100;
                gameMatrix[7] = grading.mixerBlueOutGreenIn.value / 100;
                gameMatrix[8] = grading.mixerBlueOutBlueIn.value / 100;
                FilterMath.Compose(Mod.Matrix, gameMatrix, result);
                grading.enabled.value = true;
                grading.mixerRedOutRedIn.value = result[0] * 100;
                grading.mixerRedOutGreenIn.value = result[1] * 100;
                grading.mixerRedOutBlueIn.value = result[2] * 100;
                grading.mixerGreenOutRedIn.value = result[3] * 100;
                grading.mixerGreenOutGreenIn.value = result[4] * 100;
                grading.mixerGreenOutBlueIn.value = result[5] * 100;
                grading.mixerBlueOutRedIn.value = result[6] * 100;
                grading.mixerBlueOutGreenIn.value = result[7] * 100;
                grading.mixerBlueOutBlueIn.value = result[8] * 100;
                grading.contrast.value = Mathf.Clamp(grading.contrast.value + s.Contrast, -100, 100);
                Mod.RenderError = null;
                Mod.LastApplied = Time.unscaledTime;
            }
            catch (Exception e)
            {
                failed = true;
                Mod.RenderError = "Filter broke. Check the MelonLoader log.";
                MelonLogger.Error("ColorBlindMod rendering disabled: " + e);
            }
        }
    }
}
