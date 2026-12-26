using UnityEditor;

// Compatibility entry point kept separate so automated editor invocations can
// use the same naming convention as other landmark bakes.
public static class SolMesaBake
{
    [MenuItem("ABQ/Landmarks/Bake Sol Mesa")]
    public static void Bake() => SolMesaImporter.Bake();

    public static void BakeAndCheck()
    {
        Bake();
        ABQ.StationCheck.Run();
    }

    public static void Check() => SolMesaImporter.Inspect();
}
