using UnityEngine;
namespace ABQ
{
    // School doors use a centred double-action spindle and the real two-sided
    // body-contact hinge. This marker opts school leaves only into exact
    // swept-slab geometry; it never adjusts or ejects the walking character.
    [DisallowMultipleComponent]
    public sealed class SchoolDoorHinge : MonoBehaviour {}
}
