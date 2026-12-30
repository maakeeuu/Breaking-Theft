using UnityEngine;
using Shot = ABQ.OldFriendFilm.Shot;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        // Draw the same shaped line for the outline and coloured face. Colour tags
        // never enter the shadow pass and never affect the shared menu GUIStyle.
        readonly GUIContent storyPlain=new(), storyInk=new(), storyMeasure=new();
        GUIStyle storyType;
        string lastEmphasis, lastTint;
        const string Amber="#FFD575", Sage="#BCE797", Coral="#FF8674";

        GUIStyle StoryType(int size)
        {
            storyType??=new GUIStyle {font=sans,clipping=TextClipping.Clip};
            storyType.fontSize=Mathf.RoundToInt(size*scale);
            storyType.alignment=Centre;
            storyType.richText=false;
            storyType.wordWrap=false;
            return storyType;
        }

        void OutlinedLine(string sentence,string emphasis,string tint,float y,float maxWidth,float alpha=1)
        {
            if(alpha<=0)return;
            if(storyPlain.text!=sentence || lastEmphasis!=emphasis || lastTint!=tint)
            {
                storyPlain.text=sentence;
                lastEmphasis=emphasis;
                lastTint=tint;
                storyInk.text=string.IsNullOrEmpty(emphasis)?sentence:
                    sentence.Replace(emphasis,"<color="+tint+">"+emphasis+"</color>");
            }

            var font=StoryType(34);
            float natural=font.CalcSize(storyPlain).x;
            if(natural>maxWidth*scale)font.fontSize=Mathf.Max(12,Mathf.FloorToInt(font.fontSize*maxWidth*scale/natural));
            var area=Pixels(new Rect((sw-maxWidth)*.5f-5,y-30,maxWidth+10,60));
            int radius=Mathf.Max(1,Mathf.RoundToInt(2.45f*scale));
            GUI.color=Opacity(Color.white,alpha);
            font.normal.textColor=Color.black;
            for(int i=-1;i<=1;i++)
                for(int j=-1;j<=1;j++)
                {
                    if(i==0 && j==0)continue;
                    var edge=area;
                    edge.position+=new Vector2(i*radius,j*radius);
                    GUI.Label(edge,storyPlain,font);
                }
            font.normal.textColor=Color.white;
            font.richText=true;
            GUI.Label(area,storyInk,font);
            GUI.color=Color.white;
        }

        void Caption(OldFriendDialogue.Line speech,float age,float y)
        {
            float alpha=Mathf.Clamp01(Mathf.Min(age/.11f,(speech.Duration-age)/.13f));
            float width=FilmPlaying?sw-(scene==Shot.Call?730:150):sw-738;
            if(alpha<=0)return;
            Strong(sw*.5f-210,y-54,420,32,speech.Jesse?"ДЖЕССИ":"УОЛТЕР",19,
                Opacity(speech.Jesse?Gold:Lime,alpha),Centre);
            OutlinedLine(speech.Text,null,null,y,width,alpha);
        }

        string visibleObjective;
        float objectiveSince;
        void Objective(string text,string highlight,string color=Amber)
        {
            bool raised=Time.unscaledTime<noticeUntil || MovementHint!=null || HatchHint!=null;
            if(visibleObjective!=text){visibleObjective=text;objectiveSince=Time.time;}
            float alpha=color==Coral || leaveTime>0?1:Mathf.Clamp01(13f-(Time.time-objectiveSince));
            if(alpha>0)OutlinedLine(text,highlight,color,sh-(raised?173:91),sw-738,alpha);
        }

        // Separate help from the destination. Keep the keyboard glyph inside
        // its sentence and leave the phone alert and frame counter unobstructed.
        void FieldHint(string intro,string key=null)
        {
            var font=StoryType(28);
            font.alignment=TextAnchor.MiddleLeft;
            font.wordWrap=true;
            const float max=548,pad=19;
            storyMeasure.text=intro;
            float w=Mathf.Min(max,font.CalcSize(storyMeasure).x/scale+3);
            float h=Mathf.Ceil(font.CalcHeight(storyMeasure,max*scale)/scale);
            storyMeasure.text="нажмите";
            float indent=font.CalcSize(storyMeasure).x/scale+10;
            if(key!=null)w=Mathf.Max(w,indent+57);
            float x=63,y=Phone.Comms.Alert?215:fpsVisible?64:44;
            Box(x,y,w+2*pad,h+29+(key==null?0:41),Opacity(Color.black,.91f));
            x+=pad;
            y+=13;
            font.normal.textColor=Color.white;
            GUI.color=Color.white;
            GUI.Label(Pixels(new Rect(x,y,w,h+1)),intro,font);
            if(key==null)return;
            y+=h+4;
            GUI.Label(Pixels(new Rect(x,y,indent,38)),storyMeasure,font);
            KeyCap(x+indent,y+3,35,key);
            GUI.Label(Pixels(new Rect(x+indent+37,y,17,38)),".",font);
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
                    job==Job.Done?(paidBeforeStart?"ЗАДАНИЕ ВЫПОЛНЕНО":"ЗАДАНИЕ ВЫПОЛНЕНО    +$600"):"ГЛАВА  01";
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
                    string detail=suspended?(interruption??"Продолжить можно на кухне"):"Открыто задание   S   /   Школа   ·   "+SchoolHours;
                    Strong(0,rect.yMax+3,sw,42,detail,23,Opacity(Ivory,alpha),Centre);
                }
            }
            if(DrawBloodObjective())return;
            if(DrawSchoolObjective())return;
            if(!HudVisible || job==Job.Done)return;
            if(leaveTime>0)
            {
                Objective("Отложить задание","задание");
                Box(sw*.5f-128,sh-55,256,5,Black);
                Box(sw*.5f-128,sh-55,256*Mathf.Clamp01(leaveTime/1.5f),5,Gold);
                return;
            }
            if(awayTime>0)
            {
                Objective("Вернитесь к месту встречи. Осталось "+Mathf.CeilToInt(20-awayTime)+" с","месту встречи",Coral);
                return;
            }
            if(job==Job.Deliver && Mesa.Seated && roadLine<OldFriendDialogue.Road.Length && (roadTime>0 || roadLine>0))
            {
                Caption(OldFriendDialogue.Road[roadLine],roadTime-.1f,sh-108);
                return;
            }

            bool cabin=Rv?.Inside==true;
            bool house=!cabin && !car.Occupied && walker.Interior.At(player.position)==InteriorKind.Walter;
            if(job==Job.Deliver && !car.Occupied && !Mesa.TrunkClosed && !Parked(DeliverySpace))
            {
                CargoHint(Mesa,true);
                return;
            }
            if(job is Job.Parking or Job.Deliver && !car.Occupied && !Parked(job==Job.Parking?ParkingSpace:DeliverySpace))
            {
                if(NeedKeys)
                {
                    Objective("Возьмите ключи от Mesa.","ключи");
                    if(house && !Keys.ShowMarker)IndoorArrow(Keys.Model.position);
                }
                else Objective("Садитесь в Mesa.","Mesa");
                return;
            }

            switch(job)
            {
                case Job.Bill:
                    if(!house || !Near(props.BillStand,12))break;
                    IndoorArrow(props.Bill);
                    if(Near(props.BillStand,1.42f) && Ready)
                        FieldHint(suspended?"Чтобы продолжить задание,":"Чтобы осмотреть счёт,","F");
                    else if(Near(props.BillStand,2.7f))Objective("Подойдите к счёту на столе.","счёту");
                    break;
                case Job.Dial:
                    Objective(Standing?"Позвоните Джесси.":"Встаньте и позвоните Джесси.","Джесси",Sage);
                    if(Standing && CanUsePhone)FieldHint("Для быстрого набора","F");
                    break;
                case Job.Parking:
                    if(car.Occupied)DrivePrompt("Встретьтесь с Джесси у мойки A1A.","мойки A1A",ParkingSpace);
                    else Objective("Подойдите к Джесси у El Camino.","Джесси",Sage);
                    break;
                case Job.Inspect:
                    CargoHint(Camino,false,"Чтобы осмотреть кейс,");
                    break;
                case Job.CloseTruck:
                    CargoHint(Camino,true);
                    break;
                case Job.Trailer:
                    if(Rv==null)break;
                    if(cabin)
                    {
                        if(Rv.Driving)
                        {
                            if(Rv.Drive.CanExit)Objective("Встаньте с водительского кресла.","кресла");
                            else Objective("Остановите автодом.","автодом");
                        }
                        else if(!Rv.MovingThroughDoor)
                        {
                            Objective(sealedOrder?"Заберите кейс со стола.":"Подойдите к рабочему столу.",
                                sealedOrder?"кейс":"рабочему столу");
                            IndoorArrow(sealedOrder?props.Box:Rv.Table);
                        }
                    }
                    else if(car.Occupied)
                        DrivePrompt(Within(Rv.Root.position,rvCamp,85)?"Езжайте к автодому Джесси в пустыне.":"Езжайте к автодому Джесси.",
                            "автодому",Rv.OutsideParking);
                    else if(Near(Rv.Entrance,35))Objective("Войдите в автодом через боковую дверь.","боковую дверь");
                    else Objective("Найдите автодом Джесси по метке.","автодом");
                    break;
                case Job.Load:
                    if(cabin)Objective("Вынесите кейс через боковую дверь.","боковую дверь");
                    else CargoHint(Mesa,false,"Чтобы положить кейс в багажник,");
                    break;
                case Job.Secure:
                    CargoHint(Mesa,true);
                    break;
                case Job.Deliver:
                    if(car.Occupied)DrivePrompt("Доставьте заказ к торговому ряду.","торговому ряду",DeliverySpace);
                    else CargoHint(Mesa,false,"Чтобы забрать кейс,");
                    break;
                case Job.Carry:
                    if(!Mesa.TrunkClosed)CargoHint(Mesa,true);
                    else Objective("Отнесите заказ Джесси.","Джесси",Sage);
                    break;
                case Job.Home:
                    if(!house)Objective("Вернитесь домой.","домой");
                    else
                    {
                        Objective("Положите деньги рядом со счётом.","счётом");
                        IndoorArrow(props.Bill);
                        if(Ready && Near(props.BillStand,1.42f))FieldHint("Чтобы положить деньги,","F");
                    }
                    break;
            }
        }

        void CargoHint(Car vehicle,bool close,string action=null)
        {
            bool truck=vehicle==Camino;
            if(vehicle.OnSide)
            {
                Objective("Поставьте машину на колёса через F1.","F1");
                return;
            }
            if(!vehicle.AtTrunk || !Ready)
            {
                if(truck)Objective("Подойдите к заднему борту El Camino.","El Camino");
                else Objective("Подойдите к багажнику Mesa.","Mesa");
                return;
            }
            if(!vehicle.TrunkClosed && !vehicle.TrunkOpen)return;
            if(close)FieldHint(truck?"Чтобы поднять задний борт,":"Чтобы закрыть багажник,","E");
            else if(vehicle.TrunkClosed)FieldHint(truck?"Чтобы откинуть задний борт,":"Чтобы открыть багажник,","E");
            else FieldHint(action,"F");
        }

        void DrivePrompt(string text,string highlight,Vector3 point)
        {
            if(!Within(Mesa.Position,point,28))Objective(text,highlight);
            else if(Mathf.Abs(Mesa.Speed)>.1f)Objective("Припаркуйтесь рядом.","Припаркуйтесь");
            else
            {
                Objective("Выйдите из Mesa.","Mesa");
                if(Mesa.Seated)FieldHint("Чтобы выйти из машины,","E");
            }
        }

        void IndoorArrow(Vector3 point)
        {
            // Only a visible, local object gets an arrow. Routes stay on the map.
            if(car.Occupied || Rv?.Driving==true || !Near(point,8))return;
            Vector3 eye=walker.view.transform.position;
            Vector3 target=point+Vector3.up*.14f;
            Vector3 p=walker.view.WorldToViewportPoint(target);
            if(p.z<=0 || p.x<.025f || p.x>.975f || p.y<.16f || p.y>.92f)return;
            const int solid=(1<<0)|(1<<9);
            if(Physics.Linecast(eye,target,solid,QueryTriggerInteraction.Ignore) ||
               Physics.Linecast(player.position+Vector3.up*1.52f,target,solid,QueryTriggerInteraction.Ignore))return;
            float x=p.x*sw,y=(1-p.y)*sh-12+Mathf.Sin(Time.time*3)*3;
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
        }

        void DrawRvHud()
        {
            if(Rv==null || !HudVisible || Phone.Visible || car.Occupied)return;
            if(Rv.Driving)DrawRvDashboard();
            if(!string.IsNullOrEmpty(Rv.Notice))
            {
                FieldHint(HasCase && Rv.Inside?"Дверь заблокирована. Верните кейс на стол и переставьте автодом.":Rv.Notice);
                return;
            }
            if(Rv.Driving)
            {
                if(!Rv.Drive.CanExit || Rv.Drive.Cranking)return;
                if(Rv.Drive.FuelLitres<=49.99 && Rv.Drive.AtPump)FieldHint("Чтобы встать и выйти к колонке,","E");
                else if(Rv.Drive.FuelLitres<=.001)FieldHint("Бак пуст. Для доставки топлива","F");
                else if(!Rv.Drive.Running)FieldHint("Чтобы запустить двигатель,","F");
                else FieldHint("Чтобы встать с кресла,","E");
                return;
            }
            if(!Rv.Inside)
            {
                if(Rv.ByDoor && !HasCase && Standing)FieldHint("Чтобы войти в автодом,","E");
                return;
            }
            if(Rv.ByDoor)FieldHint("Чтобы выйти из автодома,","E");
            else if(!HasCase && Rv.BySeat)FieldHint("Чтобы сесть за руль,","E");
            else if(Ready && job==Job.Load && ByCaseSlot)FieldHint("Чтобы вернуть кейс на стол,","F");
            else if(Ready && job==Job.Trailer && ByCaseSlot)FieldHint("Чтобы взять кейс,","F");
            else if(Ready && CanStartBatch)FieldHint("Чтобы начать работу,","F");
        }

        void DrawRvDashboard()
        {
            var motor=Rv.Drive;
            float x=sw-354,y=sh-221;
            int speed=Mathf.RoundToInt(Mathf.Abs(motor.Speed)*3.6f);
            bool empty=motor.FuelLitres<=.001;
            string gear=speed==0?"P":motor.Speed<0?"R":"D";
            Box(x,y,291,166,Black);
            Box(x+16,y+17,53,53,motor.Running?Lime:Muted);
            Text(x+16,y+16,53,53,gear,32,Ink,true,Centre);
            Text(x+73,y-5,135,86,HudNumber(speed),71,Ivory,true,Right);
            Text(x+215,y+38,70,34,"км/ч",22,Muted);
            Text(x+16,y+78,123,36,"АВТОДОМ",21,Gold,true);
            Text(x+128,y+78,147,36,empty?"Бак пуст":motor.Cranking?"Запуск":!motor.Running?"Мотор выкл.":motor.CanExit?"F  Заглушить":"В пути",
                18,empty?Pink:Muted,false,Right);
            FuelGauge(x+16,y+121,motor.FuelLitres,empty);
        }
    }
}
