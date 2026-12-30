using UnityEngine;

namespace ABQ
{
    // Temporary, isolated testing utility. Remove this partial file and its
    // three PauseMenu hooks when the project's ordinary fast travel is authored.
    public sealed partial class PauseMenu
    {
        readonly struct DevelopmentDestination
        {
            internal readonly string Name, Detail, Site;
            internal readonly Vector3 Local;
            internal readonly float Yaw;

            internal DevelopmentDestination(string name,string detail,string site,Vector3 local,float yaw=0)
            { Name=name; Detail=detail; Site=site; Local=local; Yaw=yaw; }

            internal bool TryResolve(out Vector3 position,out float yaw)
            {
                position=Local; yaw=Yaw;
                if(Site==null)return true;
                var root=GameObject.Find(Site);
                if(!root)return false;
                position=root.transform.TransformPoint(Local);
                yaw=root.transform.eulerAngles.y+Yaw;
                return true;
            }
        }

        // Use the real site roots and the already exercised exterior approach
        // coordinates, rather than a second copy of the large map coordinates.
        static readonly DevelopmentDestination[] DevelopmentDestinations =
        {
            new("Дом Уолтера Уайта","Тротуар перед домом",null,new Vector3(0,0,-16.3f)),
            new("Офис Сола Гудмана","Главный вход","Saul Goodman office site",new Vector3(-4.88f,.10f,-7.55f)),
            new("Автомойка A1A","Вход в клиентскую зону","A1A Car Wash site",new Vector3(-21.65f,-.04f,-8.25f)),
            new("Дом Джесси Пинкмана","Дорожка перед домом","Jesse Pinkman house site",new Vector3(-9,-.04f,-9)),
            new("Los Pollos Hermanos","Главный вход ресторана","Los Pollos Hermanos site",new Vector3(0,0,-11))
        };

        bool developmentTeleportOpen;
        int developmentTeleportFocus, developmentTeleportClosedFrame=-1;
        string developmentTeleportError;
        internal bool DevelopmentTeleportOpen=>developmentTeleportOpen;
        internal bool DevelopmentTeleportClosedThisFrame=>developmentTeleportClosedFrame==Time.frameCount;

        void EndDevelopmentTeleport()
        {
            if(!developmentTeleportOpen)return;
            developmentTeleportOpen=false;
            developmentTeleportClosedFrame=Time.frameCount;
            developmentTeleportError=null;
        }

        bool AdvanceDevelopmentTeleport(KeyCode probeKey)
        {
            bool HitDev(KeyCode key)=>Probe.Active?probeKey==key:Hit(key);

            if(!developmentTeleportOpen)
            {
                if(!HitDev(KeyCode.F6))return false;
                if(Paused || Choosing || SleepBusy || Health.Dead || WalletOpen || Phone.Open || Phone.Visible || FilmPlaying || HasCase)return true;
                SetPaused(true);
                developmentTeleportOpen=true;
                developmentTeleportFocus=0;
                developmentTeleportError=null;
                return true;
            }
            if(HitDev(KeyCode.F6) || HitDev(KeyCode.Escape))
            { SetPaused(false); return true; }

            int count=DevelopmentDestinations.Length;
            if(HitDev(KeyCode.UpArrow))
            { developmentTeleportFocus=(developmentTeleportFocus+count-1)%count; developmentTeleportError=null; cues.Tick(); }
            if(HitDev(KeyCode.DownArrow))
            { developmentTeleportFocus=(developmentTeleportFocus+1)%count; developmentTeleportError=null; cues.Tick(); }
            bool submit=HitDev(KeyCode.Return)||HitDev(KeyCode.KeypadEnter);

            if(!Probe.Active)
            {
                Measure();
                Vector2 raw=Input.mousePosition;
                Vector2 pointerPosition=new Vector2(raw.x,Screen.height-raw.y)/scale;
                bool click=Input.GetMouseButtonDown(0);
                if((raw-previousMouse).sqrMagnitude>.5f || click)
                    for(int i=0;i<count;i++)
                        if(DevelopmentTeleportRow(i).Contains(pointerPosition))
                        {
                            if(i!=developmentTeleportFocus) { developmentTeleportFocus=i; developmentTeleportError=null; cues.Tick(); }
                            submit|=click;
                            break;
                        }
                previousMouse=raw;
            }
            if(submit)
            {
                var destination=DevelopmentDestinations[developmentTeleportFocus];
                if(!destination.TryResolve(out var position,out var yaw))
                    developmentTeleportError="Эта локация не загружена.";
                else if(player.GetComponent<Walk>().TryDevelopmentTeleport(position,yaw,out developmentTeleportError))
                {
                    cues.Accept();
                    SetPaused(false);
                }
            }
            return true;
        }

        const float DevelopmentWidth=720, DevelopmentHeight=565;
        float DevelopmentLeft=>(sw-DevelopmentWidth)*.5f;
        float DevelopmentTop=>(sh-DevelopmentHeight)*.5f;
        Rect DevelopmentTeleportRow(int i)=>new Rect(DevelopmentLeft+26,DevelopmentTop+112+72*i,DevelopmentWidth-52,65);

        void DrawDevelopmentTeleport()
        {
            float x=DevelopmentLeft,y=DevelopmentTop;
            Box(0,0,sw,sh,new Color(0,0,0,.62f));
            Box(x,y,DevelopmentWidth,DevelopmentHeight,new Color(.035f,.055f,.05f,.97f));
            Box(x,y,DevelopmentWidth,5,Lime);
            Text(x+26,y+16,DevelopmentWidth-52,49,"Телепортация",39,Ivory,true);
            Text(x+26,y+66,DevelopmentWidth-52,35,"F6  /  Режим разработки",24,Lime);
            string restriction=player.GetComponent<Walk>().DevelopmentTeleportRestriction;
            for(int i=0;i<DevelopmentDestinations.Length;i++)
            {
                var r=DevelopmentTeleportRow(i);
                bool selected=i==developmentTeleportFocus;
                Box(r,selected?Lime:new Color(.10f,.15f,.12f,1));
                var fg=selected?Ink:Ivory;
                Text(r.x+15,r.y+4,r.width-30,31,DevelopmentDestinations[i].Name,27,fg,true);
                Text(r.x+15,r.y+35,r.width-30,24,DevelopmentDestinations[i].Detail,19,selected?Ink:Muted);
            }
            Box(x+26,y+480,DevelopmentWidth-52,1,Rule);
            Text(x+26,y+485,DevelopmentWidth-52,36,
                developmentTeleportError??restriction??"Выбор мышью или стрелками  •  Enter — перейти",
                22,developmentTeleportError!=null||restriction!=null?Gold:Ivory);
            Text(x+26,y+523,DevelopmentWidth-52,30,"F6 / Esc — закрыть",20,Muted);
        }
    }
}
