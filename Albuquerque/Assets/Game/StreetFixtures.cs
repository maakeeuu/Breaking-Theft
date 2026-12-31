using System;
using UnityEngine;

namespace ABQ
{
    // Detached parts are exact selections of the Blender landmark meshes.
    // The corresponding remainder and the part always share a bake.
    [PreferBinarySerialization]
    public sealed class StreetFixtures : ScriptableObject
    {
        [Serializable]
        public struct Change
        {
            public string renderer;
            public Mesh source, remainder;
        }
        [Serializable]
        public class Fixture
        {
            public string id, kind;
            public Vector3 origin;
            public Mesh model;
            public Material[] materials;
            public Bounds[] shapes;
            public float mass, threshold, transfer, spin;
        }
        [Serializable]
        public struct Address
        {
            public string name;
            public Change[] changes;
            public Fixture[] fixtures;
        }
        public Address[] places;
    }
}
