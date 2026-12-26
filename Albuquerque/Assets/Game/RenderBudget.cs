namespace ABQ
{
    // Do not write the effective options back into the user's preset.
    internal readonly struct RenderBudget
    {
        internal readonly bool CheapShadows, CheapLighting;
        internal readonly int Level;
        internal RenderBudget(int level,bool fast,bool shadows,bool lighting)
        {
            Level=level;
            CheapShadows=fast && shadows;
            CheapLighting=fast && lighting;
        }

        internal int Key=>Level | (CheapShadows?8:0) | (CheapLighting?16:0);
        internal int ShadowResolution=>CheapShadows?(Level>0?1024:768):Level==2?2048:Level==1?1536:1024;
        internal bool Contacts=>Level>0 && !CheapShadows;
        internal bool Reflections=>Level>0 && !CheapLighting;
        internal bool Indirect=>Level==2 && !CheapLighting;
        internal float SkyPeriod=>CheapLighting?6f:2f;
    }
}
