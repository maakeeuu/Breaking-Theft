using System;
namespace ABQ
{
    // Pure state for the opt-in debug clock. The menu remains the time owner
    // whenever it pauses/selects; no writes when closed or when another owner wins.
    internal sealed class AnimationDebugClock
    {
        internal bool Visible {get;private set;}
        bool owns, step;
        int stepFrame;
        float saved=1f,issued=1f;
        internal string Mode { get { return !owns?"normal":step?"single step":issued==0f?"frozen":"slow"; } }
        static bool Same(float a,float b){return Math.Abs(a-b)<.00001f;}
        float Set(float value){owns=true;issued=value;return value;}
        internal float Close(float current,bool preserveExternal)
        {
            float result=owns&&!preserveExternal&&Same(current,issued)?saved:current;
            Visible=owns=step=false;
            issued=result;
            return result;
        }
        internal float Tick(int frame,float current,bool blocked,bool paused,bool toggle,bool slow,bool freeze,bool advance)
        {
            if(blocked)return Close(current,paused);
            if(owns&&!Same(current,issued))return Close(current,true);
            if(toggle)
            {
                if(Visible)return Close(current,false);
                Visible=true;saved=current>0f?current:1f;
                return current;
            }
            if(!Visible)return current;
            if(step && frame>=stepFrame){step=false;return Set(0f);}
            if(slow)
            {
                step=false;
                if(owns&&Same(issued,saved*.25f)){owns=false;return saved;}
                return Set(saved*.25f);
            }
            if(freeze)
            {
                step=false;
                if(owns&&issued==0f){owns=false;return saved;}
                return Set(0f);
            }
            if(advance && owns&&issued==0f)
            { step=true;stepFrame=frame+1;return Set(saved); }
            return current;
        }
    }
}
