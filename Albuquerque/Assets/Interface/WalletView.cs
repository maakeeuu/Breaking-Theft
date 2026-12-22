using System.Globalization;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        internal Finances Ledger { get; private set; }
        internal CashCarry Cash { get; private set; }
        internal bool WalletOpen { get; private set; }
        internal int WalletAmount { get; private set; }
        Cast cast;
        bool sending, typing;
        int historyOffset;
        const int VisibleRows=6;
        readonly Finances.Entry[] receipt=new Finances.Entry[2];
        readonly float[] noticeTime=new float[2];
        Finances.Account Current => Ledger.For(cast.IsJesse);

        static string Dollars(int amount) => "$"+amount.ToString("N0",CultureInfo.InvariantCulture);
        static string Change(int amount) => (amount<0?"−":amount>0?"+":"")+Dollars(Mathf.Abs(amount));

        void Transaction(bool jesse,Finances.Entry entry)
        {
            int index=jesse?1:0;
            receipt[index]=entry;
            noticeTime[index]=3.4f;
        }

        internal void ShowWallet()
        {
            WalletAmount=Cash.InHand?Cash.Amount:Mathf.Min(20,Current.Cash);
            sending=typing=false;
            historyOffset=0;
            WalletOpen=true;
        }

        internal void HideWallet() => WalletOpen=false;

        internal void Amount(int dollars)
        {
            WalletAmount=Mathf.Clamp(dollars,0,Current.Cash);
            cues.Tick();
        }

        internal void ChangeAction()
        {
            sending=!sending;
            typing=false;
            cues.Tick();
        }

        internal void ConfirmWallet()
        {
            if(WalletAmount<=0 || WalletAmount>Current.Cash)return;
            if(sending)
            {
                if(!Ledger.Transfer(cast.IsJesse,WalletAmount))return;
                Cash.Pocket();
            }
            else if(!Cash.TakeOut(WalletAmount))return;
            Wheel.End(true);
        }

        internal void WalletInput()
        {
            if(Hit(KeyCode.Escape) || Hit(KeyCode.Tab)) { Wheel.End(false); return; }
            if(Hit(KeyCode.Return) || Hit(KeyCode.KeypadEnter)){ ConfirmWallet(); return; }
            if(Hit(KeyCode.UpArrow) || Hit(KeyCode.DownArrow) || Hit(KeyCode.W) || Hit(KeyCode.S))ChangeAction();
            int delta=Hit(KeyCode.RightArrow)||Hit(KeyCode.D)?1:Hit(KeyCode.LeftArrow)||Hit(KeyCode.A)?-1:0;
            if(delta!=0 || Hit(KeyCode.Home))
            {
                typing=false;
                int step=Input.GetKey(KeyCode.LeftShift)?10:1;
                Amount(Hit(KeyCode.Home)?Current.Cash:WalletAmount+delta*step);
            }
            foreach(char c in Input.inputString)
            {
                if(c=='\b') { WalletAmount/=10; typing=true; }
                if(c<'0' || c>'9')continue;
                long next=(typing?10L*WalletAmount:0)+c-'0';
                WalletAmount=(int)System.Math.Min(next,int.MaxValue);
                cues.Tick();
                typing=true;
            }
            int scroll=Hit(KeyCode.PageDown)?VisibleRows:Hit(KeyCode.PageUp)?-VisibleRows:
                -System.Math.Sign(Input.mouseScrollDelta.y);
            historyOffset=Mathf.Clamp(historyOffset+scroll,0,Mathf.Max(0,Current.History.Count-VisibleRows));
        }

        void DrawWallet()
        {
            Wheel.Focus.DrawBackground();
            var account=Current;
            bool jesse=cast.IsJesse;
            bool enough=WalletAmount>0 && WalletAmount<=account.Cash;
            float x=sw/2-579, y=sh/2-335, rightX=x+505;
            Box(x,y,1158,661,new Color(.023f,.038f,.04f,.93f));
            Box(x,y,1158,4,Mint);
            Box(new Rect(x+24,y+27,74,74),Color.white,Selector.CurrentPortrait);
            Text(x+116,y+22,431,51,Selector.CurrentTitle,35,Ivory,true);
            Text(x+116,y+71,360,29,"КОШЕЛЁК",21,Mint,true);
            Text(x+754,y+36,372,45,Clock.Now.ToString("dd.MM.yyyy     HH:mm"),25,Muted,true,Right);
            Box(x+24,y+121,1108,1,Rule);
            Box(rightX-24,y+148,1,412,Rule);

            Box(new Rect(x+23,y+155,151,101),Color.white,Cash.Icon);
            Text(x+188,y+150,255,36,"НАЛИЧНЫЕ",21,Muted,true);
            Text(x+188,y+179,272,74,Dollars(account.Cash),54,Mint,true);
            Text(x+32,y+272,253,42,"Банковский счёт",23,Ivory);
            Text(x+254,y+265,192,50,Dollars(account.Bank),32,Ivory,true,Right);
            if(account.Due>0)
            {
                Text(x+32,y+311,210,32,"Долг",21,Pink);
                Text(x+224,y+309,222,34,Dollars(account.Due),23,Pink,true,Right);
            }
            Box(x+31,y+357,415,1,Rule);
            Text(x+32,y+367,151,54,"Сумма",23,Muted);
            Text(x+147,y+362,300,63,Dollars(WalletAmount),38,enough?Gold:Pink,true,Right);
            for(int i=0;i<2;i++)
            {
                bool active=sending==(i==1);
                float y0=y+437+i*62;
                Box(x+31,y0,415,57,active?Ivory:Panel);
                string title=i==0?"Достать наличные":jesse?"Передать Уолтеру":"Передать Джесси";
                Text(x+49,y0,373,57,title,25,active?Ink:Ivory,true);
                if(active)Text(x+322,y0,106,57,"ENTER",18,enough?Ink:Color.gray,true,Right);
            }

            var log=account.History;
            Text(rightX,y+141,350,48,"ОПЕРАЦИИ",27,Ivory,true);
            if(log.Count>VisibleRows)
                Text(rightX+317,y+145,306,39,$"Колесо   {historyOffset+1}–{Mathf.Min(historyOffset+VisibleRows,log.Count)} / {log.Count}",19,Muted,false,Right);
            for(int n=0;n<VisibleRows && n+historyOffset<log.Count;n++)
            {
                var item=log[n+historyOffset];
                float row=y+198+60*n;
                Box(rightX,row,622,1,Rule);
                Text(rightX,row,118,60,item.Time.ToString("dd.MM  HH:mm"),18,Muted);
                Text(rightX+133,row+2,316,31,item.Title,21,Ivory);
                Text(rightX+133,row+30,316,24,item.IsBank?"Счёт":"Наличные",16,Muted);
                Text(rightX+443,row,178,60,Change(item.Amount),26,item.Amount<0?Pink:Mint,true,Right);
            }
            Box(x+28,y+581,1100,1,Rule);
            string hint=account.Cash==0?"Нет наличных     Esc   Закрыть":
                !enough?"Введите сумму от $1 до "+Dollars(account.Cash)+"     Backspace   Стереть цифру     Esc   Закрыть":
                "0–9   Сумма      A / D   ±$1      Shift   ×10      Home   Всё      W / S   Действие      Esc   Закрыть";
            Text(x+32,y+584,1093,74,hint,21,Muted);
        }

        void DrawBalance()
        {
            int id=cast.IsJesse?1:0;
            float t=noticeTime[id];
            if(t<=0)return;
            var change=receipt[id];
            float a=Mathf.Clamp01(t*3);
            float x=sw-470,y=(gun.Drawn?180:48)-Mathf.Max(0,t-3.15f)*36;
            // The right side often falls over the sunlit blinds in the living room.
            Box(new Rect(x-22,y-6,492,147),Opacity(Color.black,.60f*a),shade);
            int balance=change.IsBank?Current.Bank:Current.Cash;
            Strong(x,y,406,58,Dollars(balance),46,Opacity(Ivory,a),Right);
            Strong(x,y+57,406,40,Change(change.Amount),31,Opacity(change.Amount>0?Lime:Pink,a),Right);
            Strong(x,y+101,406,31,(change.IsBank?"Счёт":"Наличные")+"   /   "+change.Title,20,Opacity(Ivory,a),Right);
        }
    }
}
