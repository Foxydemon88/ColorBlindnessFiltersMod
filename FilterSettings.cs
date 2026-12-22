using System;
using System.Globalization;
using System.IO;

namespace ColorBlindMod
{
    public enum VisionPreset
    {
        Protanopia, Protanomaly, Deuteranopia, Deuteranomaly,
        Tritanopia, Tritanomaly, Achromatopsia, Achromatomaly
    }

    public sealed class FilterSettings
    {
        public const float MaxStrength = 3f;
        public bool Enabled;
        public VisionPreset Preset = VisionPreset.Deuteranopia;
        public float Strength = 0.65f;
        public float Contrast;
        public float LuminanceBias = 0.5f;

        public void Normalize()
        {
            if (!Enum.IsDefined(typeof(VisionPreset), Preset)) Preset = VisionPreset.Deuteranopia;
            Strength = Clamp(Strength, 0, MaxStrength, 0.65f);
            Contrast = Clamp(Contrast, -50, 50, 0);
            LuminanceBias = Clamp(LuminanceBias, -1, 1, 0.5f);
        }

        public static float Clamp(float value, float min, float max, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value) ? fallback : Math.Max(min, Math.Min(max, value));
        }
    }

    public static class SettingsStore
    {
        public static FilterSettings Load(string path)
        {
            var settings = new FilterSettings();
            if (!File.Exists(path)) return settings;
            foreach (string line in File.ReadAllLines(path))
            {
                int separator = line.IndexOf('=');
                if (separator < 0 || line.TrimStart().StartsWith("#")) continue;
                string key = line.Substring(0, separator).Trim();
                string value = line.Substring(separator + 1).Trim();
                bool flag;
                float number;
                VisionPreset preset;
                if (key == "Enabled" && bool.TryParse(value, out flag)) settings.Enabled = flag;
                if (key == "Preset" && Enum.TryParse(value, true, out preset)) settings.Preset = preset;
                if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number)) continue;
                if (key == "Strength") settings.Strength = number;
                if (key == "Contrast") settings.Contrast = number;
                if (key == "LuminanceBias") settings.LuminanceBias = number;
            }
            settings.Normalize();
            return settings;
        }

        public static void Save(string path, FilterSettings settings)
        {
            settings.Normalize();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string text = "# ColorBlindMod: local settings, shared across accounts on this installation.\n"
                + "Enabled=" + settings.Enabled + "\nPreset=" + settings.Preset
                + "\nStrength=" + settings.Strength.ToString("R", CultureInfo.InvariantCulture)
                + "\nContrast=" + settings.Contrast.ToString("R", CultureInfo.InvariantCulture)
                + "\nLuminanceBias=" + settings.LuminanceBias.ToString("R", CultureInfo.InvariantCulture) + "\n";
            string temporary = path + ".tmp";
            File.WriteAllText(temporary, text);
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
    }
}
