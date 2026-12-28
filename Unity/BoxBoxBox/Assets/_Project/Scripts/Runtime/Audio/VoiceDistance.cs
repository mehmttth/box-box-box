using System;

namespace BoxBoxBox
{
    internal static class VoiceDistance
    {
        internal const float Near=2.5f, MinCutoff=6f, MaxCutoff=30f, DefaultCutoff=14f;

        // Both modes use the same smooth falloff. No Unity or audio device needed.
        internal static float Level(float distance,float cutoff)
        {
            if(!(distance>=0f) || !float.IsFinite(cutoff)) return 0f;
            float far=Math.Clamp(cutoff,MinCutoff,MaxCutoff);
            float t=Math.Clamp((distance-Near)/(far-Near),0f,1f);
            return 1f-t*t*(3f-2f*t);
        }
    }
}
