using System;
using UnityEngine;

namespace ABQ
{
    // Test-only entry points. Never seed the real game's profile, and use
    // normal navigation/adjustment for the live settings UI smoke test.
    public sealed partial class PauseMenu
    {
        internal bool ProbeNavigateTo(string row)
        {
            if(!Probe.Active || !Enum.TryParse<Row>(row,false,out var desired) ||
                !Here(desired) || !Visible(desired) || Disabled(desired))return false;
            int attempts=0;
            while(focus!=desired && attempts++<Labels.Length)MoveFocus(1);
            return focus==desired;
        }

        internal bool ProbeSeedRecovery(string choice)
        {
            if(!Probe.Active || Application.companyName!="ABQ QA" ||
                !Application.productName.StartsWith("Breaking Theft QA ",StringComparison.Ordinal) ||
                (choice!="FSR2"&&choice!="FSR3"))return false;
            var mode=choice=="FSR2"?UpscalerBackend.FSR2:UpscalerBackend.FSR3;
            PlayerPrefs.SetInt(Prefix+"upscaler",(int)mode);
            PlayerPrefs.SetInt(Prefix+UpscalerBootAttemptKey,(int)mode);
            PlayerPrefs.Save();
            Debug.Log("ABQ QA recovery marker seeded in "+Application.companyName+"/"+Application.productName+
                " desired="+mode);
            return true;
        }
    }
}
