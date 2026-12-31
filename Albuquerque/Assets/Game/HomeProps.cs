using UnityEngine;

namespace ABQ
{
    // Geometry from the Blender wall insert, cut once before packing the player.
    [PreferBinarySerialization]
    public sealed class HomeProps : ScriptableObject
    {
        public Mesh workbench;
        [System.Serializable]
        public struct Carton
        {
            public Mesh mesh;
            public Material[] surfaces;
        }
        public Carton[] cartons;
#if UNITY_EDITOR
        public static System.Action<Transform> PrepareInEditor;
#endif
    }
}
