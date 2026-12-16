using System;

namespace Crazee.ViewmodelSnow
{
    internal static class SnowMath
    {
        internal static bool Snowing(bool active, float intensity)
        {
            return active && intensity > 0.001f;
        }

        internal static float Step(float coverage, bool exposed, float dt, float build, float fade)
        {
            if (exposed && build <= 0f) return 1f;
            if (!exposed && fade <= 0f) return 0f;
            return exposed ? Math.Min(1f, coverage + dt / build) : Math.Max(0f, coverage - dt / fade);
        }

        internal static float Smooth(float value)
        {
            float t = Math.Min(1f, Math.Max(0f, value));
            return t * t * (3f - 2f * t);
        }

        internal static float Slope(float up)
        {
            return Smooth((up - 0.42f) / 0.54f);
        }

        internal static float Daylight(float sunHeight)
        {
            return 0.055f + 0.945f * Smooth((sunHeight + 0.09f) / 0.28f);
        }

        internal static int Level(float opacity)
        {
            return Math.Max(0, Math.Min(100, (int)(opacity * 100f + 0.5f)));
        }
    }
}
