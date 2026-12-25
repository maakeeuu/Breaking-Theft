using UnityEditor;

public static class ExteriorPassBuild
{
    [MenuItem("ABQ/Landmarks/Bake all four exterior locations and build Windows")]
    public static void BuildWindows()
    {
        WalterExteriorBake.Bake();
        SaulOfficeBake.Bake();
        A1ACarWashBake.Bake();
        JesseHouseBake.Bake();
        Production.Build();
    }

    // Re-bake only the corrected A1A mesh; keep the other three previously audited bakes.
    public static void BuildA1ACorrectionWindows()
    {
        A1ACarWashBake.Bake();
        Production.Build();
    }
}
