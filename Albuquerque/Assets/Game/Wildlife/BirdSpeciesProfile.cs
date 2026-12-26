using UnityEngine;
namespace ABQ.Wildlife
{
    [CreateAssetMenu(menuName="ABQ/Wildlife/Bird species")]
    public sealed class BirdSpeciesProfile:ScriptableObject
    {
        public string speciesName;
        public GameObject model;
        public float fleeDistance=7, cruiseSpeed=10, flapHz=3.5f, glideChance=.35f;
        public float sizeMin=.91f,sizeMax=1.09f;
        public float wingspan=.92f;
        public AudioClip[] calls, flightFlaps, launchFlaps, landingFlaps;
        public float callVolume=.34f, flapVolume=.22f;
    }
}
