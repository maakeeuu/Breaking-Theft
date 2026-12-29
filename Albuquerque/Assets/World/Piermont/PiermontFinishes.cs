using UnityEngine;

namespace ABQ
{
    // Explicit references also work before the separate landmark prefabs stream in.
    public sealed class PiermontFinishes : ScriptableObject
    {
        public Material stucco, plaster, brick, boards, shingle, tile, stone, branch;
        public Texture2D boughs, gravel, gravelNormal, sand, sandNormal, grass, grassNormal;
        public Texture2D blockColor, blockNormal, blockMask;
        public Texture2D slabColor, slabNormal, slabMask;
        public Texture2D renderColor, renderNormal, renderMask;
        public Texture2D roadColor, roadNormal, roadMask;
        public Texture2D terracottaColor, terracottaNormal, terracottaMask;
    }
}
