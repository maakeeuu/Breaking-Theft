public static class FullAuditPreflight
{
    public static void Run()
    {
        SchoolStageTwo.Run();
        HorizonBake.BakeSchool();
        ABQ.SchoolHorizonFixture.Run();
        SchoolHorizonRasterQA.Run();
        ABQ.SchoolInteriorFixture.Run();
        ABQ.PauseMenu.CheckSchoolMapLocations();
        UnityEngine.Debug.Log("ABQ FULL AUDIT PREFLIGHT READY");
    }
    public static void BuildQA()
    {
        Run();
        Production.BuildQA();
    }
}
