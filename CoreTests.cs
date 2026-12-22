using System;
using System.Globalization;
using System.IO;
using ColorBlindMod;

internal static class CoreTests
{
    private static int checks;
    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }
    private static void Near(float actual, float expected, string message)
    { Check(Math.Abs(actual - expected) < 0.00001f, message); }

    private static int Main()
    {
        string directory = Path.Combine(Path.GetTempPath(), "ColorBlindModTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            foreach (VisionPreset preset in Enum.GetValues(typeof(VisionPreset)))
            {
                foreach (float strength in new[] { 0f, 0.5f, 1f, 2f, 3f })
                {
                    var settings = new FilterSettings { Preset = preset, Strength = strength };
                    var matrix = FilterMath.Matrix(settings);
                    for (int row = 0; row < 3; row++)
                        Near(matrix[row * 3] + matrix[row * 3 + 1] + matrix[row * 3 + 2], 1, "Neutral preservation: " + preset);
                    for (int i = 0; i < 9; i++)
                    {
                        Check(!float.IsNaN(matrix[i]) && !float.IsInfinity(matrix[i]), "Finite matrix");
                        if (strength == 0) Near(matrix[i], i % 4 == 0 ? 1 : 0, "Zero strength must be identity");
                    }
                }
            }
            for (int type = 0; type < 6; type += 2)
            {
                var full = FilterMath.Matrix(new FilterSettings { Preset = (VisionPreset)type, Strength = 0.5f });
                var weak = FilterMath.Matrix(new FilterSettings { Preset = (VisionPreset)(type + 1), Strength = 1 });
                for (int i = 0; i < 9; i++) Near(full[i], weak[i], "Anomaly preset must be gentler");
            }
            var bad = new FilterSettings { Preset = (VisionPreset)999, Strength = float.NaN, Contrast = float.PositiveInfinity, LuminanceBias = -99 };
            bad.Normalize();
            Check(bad.Preset == VisionPreset.Deuteranopia, "Invalid preset fallback");
            Near(bad.Strength, 0.65f, "NaN fallback");
            Near(bad.Contrast, 0, "Infinity fallback");
            Near(bad.LuminanceBias, -1, "Bias bounds");
            var limits = new FilterSettings { Strength = 99f };
            limits.Normalize();
            Near(limits.Strength, 3f, "Strength capped at 300 percent");
            limits.Strength = -1f;
            limits.Normalize();
            Near(limits.Strength, 0f, "Strength cannot go below zero");
            var normal = FilterMath.Matrix(new FilterSettings { Preset = VisionPreset.Tritanopia, Strength = 1f });
            var strong = FilterMath.Matrix(new FilterSettings { Preset = VisionPreset.Tritanopia, Strength = 3f });
            Check(strong[2] > normal[2], "Higher strength reaches the filter math");

            float[] first = { 1, 2, 3, 4, 5, 6, 7, 8, 9 };
            float[] second = { 9, 8, 7, 6, 5, 4, 3, 2, 1 };
            float[] product = new float[9];
            FilterMath.Compose(first, second, product);
            float[] expected = { 30, 24, 18, 84, 69, 54, 138, 114, 90 };
            for (int i = 0; i < 9; i++) Near(product[i], expected[i], "Composition order");

            var positive = FilterMath.Matrix(new FilterSettings { Preset = VisionPreset.Achromatopsia, Strength = 1, LuminanceBias = 1 });
            var negative = FilterMath.Matrix(new FilterSettings { Preset = VisionPreset.Achromatopsia, Strength = 1, LuminanceBias = -1 });
            Check(positive[0] > negative[0] && positive[1] < negative[1], "Bias changes brightness encoding");

            string path = Path.Combine(directory, "settings.cfg");
            Check(!SettingsStore.Load(path).Enabled, "First run starts disabled");
            CultureInfo original = CultureInfo.CurrentCulture;
            try
            {
                System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("fr-FR");
                var saved = new FilterSettings { Enabled = true, Preset = VisionPreset.Tritanomaly, Strength = 0.37f, Contrast = 12.5f, LuminanceBias = -0.7f };
                SettingsStore.Save(path, saved);
                var loaded = SettingsStore.Load(path);
                Check(loaded.Enabled && loaded.Preset == saved.Preset, "Restart restores enabled and preset");
                Near(loaded.Strength, saved.Strength, "Culture-independent strength");
                Near(loaded.Contrast, saved.Contrast, "Contrast round trip");
                Near(loaded.LuminanceBias, saved.LuminanceBias, "Bias round trip");
                saved.Enabled = false;
                SettingsStore.Save(path, saved);
                loaded = SettingsStore.Load(path);
                Check(!loaded.Enabled && loaded.Preset == saved.Preset, "Atomic overwrite preserves selected preset when disabled");
                Check(!File.Exists(path + ".tmp"), "No partial file after commit");
                saved.Strength = 2.75f;
                SettingsStore.Save(path, saved);
                Near(SettingsStore.Load(path).Strength, 2.75f, "Strength above 100 percent survives restart");
            }
            finally { System.Threading.Thread.CurrentThread.CurrentCulture = original; }
            File.WriteAllText(path, "# comment\nunknown=12\nnot a setting\nEnabled=wrong\nPreset=999\nStrength=NaN\nContrast=999\nLuminanceBias=-Infinity\n");
            var recovered = SettingsStore.Load(path);
            Check(!recovered.Enabled && recovered.Preset == VisionPreset.Deuteranopia, "Malformed settings recover");
            Near(recovered.Strength, 0.65f, "Malformed strength recovers");
            Near(recovered.Contrast, 50, "Loaded contrast clamped");
            Near(recovered.LuminanceBias, 0.5f, "Loaded infinity recovers");
            Console.WriteLine("PASS: " + checks + " checks (presets, math, corruption, persistence, culture).");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally
        {
            // Delete only the two known test files, never recursively delete a computed directory.
            File.Delete(Path.Combine(directory, "settings.cfg"));
            File.Delete(Path.Combine(directory, "settings.cfg.tmp"));
            Directory.Delete(directory);
        }
    }
}
