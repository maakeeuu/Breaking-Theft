using UnityEngine;
using Shot = ABQ.OldFriendFilm.Shot;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        void Caption(OldFriendDialogue.Line speech,float age,float y)
        {
            float alpha=Mathf.Clamp01(Mathf.Min(age/.11f,(speech.Duration-age)/.13f));
            if(alpha<=0)return;
            Strong(sw*.5f-210,y-28,420,32,speech.Jesse?"ДЖЕССИ":"УОЛТЕР",19,
                Opacity(speech.Jesse?Gold:Lime,alpha),Centre);
            Strong(32,y,sw-64,55,speech.Text,32,Opacity(Ivory,alpha),Centre);
        }

        void DrawScene()
        {
            if(scene==Shot.Call && Phone.Visible)Phone.Draw();
            float frame=sh*.079f;
            Box(0,0,sw,frame,Color.black);
            Box(0,sh-frame,sw,frame,Color.black);
            var speech=OldFriendDialogue.For(scene.Value)[line];
            Caption(speech,lineTime,sh-frame-83);
            if(filmTime<3.8f)
                Text(sw-367,sh-frame,314,frame,"Пробел    Пропустить",18,Opacity(Ivory,.72f),true,Right);
            float fade=Mathf.Max(1-filmTime/.3f,sceneOut/.32f);
            if(fade>0)Box(0,0,sw,sh,Opacity(Color.black,Mathf.Clamp01(fade)));
        }

        void DrawStory()
        {
            if(bannerTime>0)
            {
                float duration=suspended?4.5f:job==Job.Done?6.2f:3.8f;
                float alpha=Mathf.Clamp01(Mathf.Min(bannerTime/.5f,(duration-bannerTime)/.4f));
                string header=suspended?(interruption==null?"ЗАДАНИЕ ОТЛОЖЕНО":"ЗАДАНИЕ СОРВАНО"):
                    job==Job.Done?"ЗАДАНИЕ ВЫПОЛНЕНО    +$600":"ГЛАВА  01";
                Strong(0,sh*.16f,sw,39,header,24,Opacity(Ivory,alpha),Centre);
                var rect=new Rect(0,sh*.16f+32,sw,92);
                style.font=script;
                style.fontSize=Mathf.RoundToInt(70*scale);
                style.alignment=Centre;
                GUI.color=Color.white;
                style.normal.textColor=Opacity(Color.black,.82f*alpha);
                GUI.Label(Pixels(new Rect(3,rect.y+3,sw,92)),JobTitle,style);
                style.normal.textColor=Opacity(Gold,alpha);
                GUI.Label(Pixels(rect),JobTitle,style);
                if(suspended || job==Job.Done)
                {
                    string detail=suspended?(interruption??"Продолжить можно на кухне"):"Следующая глава   /   Заказ покрупнее";
                    Strong(0,rect.yMax+3,sw,42,detail,23,Opacity(Ivory,alpha),Centre);
                }
            }
            if(!HudVisible || job==Job.Done || job==Job.Bill && !Near(props.BillStand,12))return;
            if(leaveTime>0)
            {
                StoryPrompt("Отложить задание",null,null);
                Box(sw*.5f-128,136,256*leaveTime/1.5f,4,Gold);
                return;
            }
            if(awayTime>0)
            {
                StoryPrompt("Вернитесь к месту встречи   "+Mathf.CeilToInt(20-awayTime)+" с",null,
                    job==Job.Inspect?Greeting:job==Job.Load?Trunk:Delivery);
                return;
            }
            if(job==Job.Deliver && Mesa.Seated && roadLine<OldFriendDialogue.Road.Length && roadTime>0)
                Caption(OldFriendDialogue.Road[roadLine],roadTime-.1f,sh-175);

            // Give the current vehicle controls priority over instructions for the next stop.
            if(job is Job.Parking or Job.Trailer or Job.Deliver && !car.Occupied)
            {
                var place=job==Job.Parking?ParkingSpace:job==Job.Trailer?TrailerSpace:DeliverySpace;
                if(!Parked(place))
                {
                    if(NeedKeys)StoryPrompt("Возьмите ключи от Mesa",Keys.CanTake?"F":null,Keys.Model.position);
                    else StoryPrompt("Садитесь в Mesa",Near(Mesa.DriverThresholdWorld,1.3f)?"E":null,
                        Mesa.DriverThresholdWorld+Vector3.up*.92f);
                    return;
                }
            }
            string J(bool range) => range && Ready?"J":null;
            switch(job)
            {
                case Job.Bill:
                    if(Near(props.BillStand,2.7f))
                        StoryPrompt(suspended?"Продолжить задание":"Осмотреть счёт",J(Near(props.BillStand,1.42f)),props.Bill);
                    else StoryMarker(props.Bill);
                    break;
                case Job.Dial:
                    StoryPrompt(Standing?"Позвоните Джесси":"Встаньте и позвоните Джесси",Standing?"J":null,null);
                    break;
                case Job.Parking:
                    if(car.Occupied)DrivePrompt("Встретьтесь с Джесси у мойки A1A",ParkingSpace);
                    else StoryPrompt("Поговорить с Джесси",J(Near(Greeting,2.5f)),Greeting+Vector3.up*.35f);
                    break;
                case Job.Inspect:
                    StoryPrompt("Осмотреть контейнер в кузове",J(Near(Tailgate,1.55f)),props.Box+Vector3.up*.18f);
                    break;
                case Job.Trailer:
                    if(car.Occupied)DrivePrompt("Езжайте к прицепу на Менол",TrailerSpace);
                    else StoryPrompt(sealedOrder?"Забрать заказ":"Начать работу в прицепе",J(AtWork),
                        Doorstep+new Vector3(0,1.52f,1.08f));
                    break;
                case Job.Load:
                    StoryPrompt("Положить контейнер в багажник",J(Near(Trunk,1.85f)),Trunk+Vector3.up*.95f);
                    break;
                case Job.Deliver:
                    if(car.Occupied)DrivePrompt("Доставьте заказ к торговому ряду",DeliverySpace);
                    else StoryPrompt("Забрать контейнер из багажника",J(Near(Trunk,1.85f)),Trunk+Vector3.up*.95f);
                    break;
                case Job.Carry:
                    StoryPrompt("Передать заказ",J(Near(Delivery,1.7f)),Pallet+Vector3.up*.81f);
                    break;
                case Job.Home:
                    bool home=Near(props.BillStand,24);
                    StoryPrompt(home?"Положить деньги рядом со счётом":"Вернитесь домой",
                        J(Near(props.BillStand,1.42f)),home?props.Bill:OutsideHome);
                    break;
            }
        }

        void DrivePrompt(string text,Vector3 point)
        {
            if(!Within(Mesa.Position,point,28))StoryPrompt(text,null,point);
            else if(Mathf.Abs(Mesa.Speed)>.1f)StoryPrompt("Припаркуйтесь рядом",null,point);
            else StoryPrompt("Выйдите из Mesa","E",null);
        }

        void StoryPrompt(string text,string key,Vector3? target)
        {
            if(target.HasValue)StoryMarker(target.Value);
            style.font=display;
            style.fontSize=Mathf.RoundToInt(24*scale);
            float width=style.CalcSize(new GUIContent(text)).x/scale+(key==null?40:89);
            float x=(sw-width)*.5f;
            Box(x,82,width,54,Opacity(Color.black,.72f));
            Box(x,82,4,54,Gold);
            if(key!=null)KeyCap(x+15,93,35,key);
            Text(x+(key==null?20:64),82,width-18,54,text,24,Ivory,true);
        }

        void StoryMarker(Vector3 point)
        {
            var cam=walker.view;
            Vector3 p=cam.WorldToViewportPoint(point);
            float x=(p.x-.5f)*sw,y=(.5f-p.y)*sh;
            if(p.z<=0)
            {
                x=Vector3.Dot(cam.transform.right,point-cam.transform.position)<0?-sw:sw;
                y=0;
            }
            float clipped=Mathf.Max(1,Mathf.Max(Mathf.Abs(x)/(sw*.5f-96),Mathf.Abs(y)/(sh*.5f-198)));
            x=sw*.5f+x/clipped;
            y=sh*.5f+y/clipped-28+Mathf.Sin(Time.time*3)*3;
            var saved=GUI.matrix;
            GUIUtility.RotateAroundPivot(clipped>1?Mathf.Atan2(y-sh*.5f,x-sw*.5f)*Mathf.Rad2Deg-90:0,
                new Vector2(x,y)*scale);
            void Bar(float offset,float angle)
            {
                var before=GUI.matrix;
                GUIUtility.RotateAroundPivot(angle,new Vector2(x+offset,y)*scale);
                Box(x+offset-12,y-5,24,11,Black);
                Box(x+offset-10,y-3,20,6,Gold);
                GUI.matrix=before;
            }
            Bar(-7,33);
            Bar(7,-33);
            GUI.matrix=saved;
            float metres=Vector3.Distance(point,player.position);
            if(metres>4)Strong(x-72,y-43,144,36,metres>=1000?(metres/1000).ToString("0.0")+" км":
                Mathf.CeilToInt(metres)+" м",20,Gold,Centre);
        }
    }
}
