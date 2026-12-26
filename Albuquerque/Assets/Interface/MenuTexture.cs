using UnityEngine;

namespace ABQ
{
    // Prefetch optional screens while playing. An immediate first open can
    // finish the same load synchronously instead of flashing a blank icon.
    internal sealed class MenuTexture
    {
        readonly string path;
        ResourceRequest pending;
        Texture2D texture;

        internal MenuTexture(string name)
        {
            path="NM/"+name;
            pending=Resources.LoadAsync<Texture2D>(path);
        }

        internal Texture2D Image
        {
            get
            {
                if(pending!=null)
                {
                    texture=pending.isDone ? pending.asset as Texture2D : Resources.Load<Texture2D>(path);
                    pending=null;
                }
                return texture;
            }
        }
    }
}
