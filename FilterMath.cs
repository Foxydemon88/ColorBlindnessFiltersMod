using System;

namespace ColorBlindMod
{
    // Each row sums to one so neutral grays stay neutral before contrast.
    public static class FilterMath
    {
        public static readonly string[] Labels = {
            "Protanopia (red)", "Protanomaly (red weakness)",
            "Deuteranopia (green)", "Deuteranomaly (green weakness)",
            "Tritanopia (blue)", "Tritanomaly (blue weakness)",
            "Achromatopsia", "Achromatomaly"
        };

        public static float[] Matrix(FilterSettings settings)
        {
            settings.Normalize();
            float[] target;
            float scale = settings.Strength;
            switch (settings.Preset)
            {
                case VisionPreset.Protanomaly: scale *= 0.5f; goto case VisionPreset.Protanopia;
                case VisionPreset.Protanopia:
                    target = new[] { 1f, 0f, 0f, 0.3f, 0.7f, 0f, 0.65f, -0.65f, 1f }; break;
                case VisionPreset.Deuteranomaly: scale *= 0.5f; goto case VisionPreset.Deuteranopia;
                case VisionPreset.Deuteranopia:
                    target = new[] { 0.7f, 0.3f, 0f, 0f, 1f, 0f, -0.65f, 0.65f, 1f }; break;
                case VisionPreset.Tritanomaly: scale *= 0.5f; goto case VisionPreset.Tritanopia;
                case VisionPreset.Tritanopia:
                    target = new[] { 1f, -0.55f, 0.55f, 0f, 1.3f, -0.3f, 0f, 0f, 1f }; break;
                default:
                    // Encode hue into brightness. 
                    // This cannot make every equal-luminance pair distinguishable.
                    float r = 0.2126f + 0.18f * settings.LuminanceBias;
                    float g = 0.7152f - 0.18f * settings.LuminanceBias;
                    target = new[] { r, g, 0.0722f, r, g, 0.0722f, r, g, 0.0722f };
                    if (settings.Preset == VisionPreset.Achromatomaly) scale *= 0.5f;
                    break;
            }
            for (int i = 0; i < 9; i++)
            {
                float identity = i % 4 == 0 ? 1 : 0;
                target[i] = identity + scale * (target[i] - identity);
            }
            return target;
        }

        public static void Compose(float[] left, float[] right, float[] output)
        {
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                    output[row * 3 + col] = left[row * 3] * right[col]
                        + left[row * 3 + 1] * right[3 + col]
                        + left[row * 3 + 2] * right[6 + col];
        }
    }
}
