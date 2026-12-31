using System;

namespace ABQ
{
    // Five independent selections. Zero in each column is always the owner's
    // original outfit. Keep catalogue order stable for already written saves.
    internal static class Wardrobe
    {
        internal readonly struct Article
        {
            internal readonly string Name;
            internal readonly int Price;
            internal Article(string name,int price=0){Name=name;Price=price;}
        }

        internal const int Tops=0,Trousers=1,Shoes=2,Hats=3,Extra=4,Count=5,Slots=3;
        static readonly Article[] shirts={
            new("Зелёная рубашка"),new("Голубой оксфорд",12),new("Красная фланель",24),
            new("Ночная клетка",24),new("Полосатая рубашка",12),new("Зелёная шотландка",24),new("Песочная клетка",16)
        };
        static readonly Article[] hoodies={
            new("Жёлтая толстовка"),new("Графит",12),new("Альбукерке ’76",24),
            new("Тихоокеанская",24),new("Бирюза",12),new("Хвойная",18),new("Бордовая",16)
        };
        static readonly Article[] pants={
            new("Повседневные"),new("Тёмный деним",18),new("Угольные",15),new("Хаки",15),new("Светлый деним",18)
        };
        static readonly Article[] boots={
            new("Повседневные"),new("Каштановые",19),new("Чёрная кожа",19),new("Песочная замша",19),new("Вишнёвая кожа",22)
        };
        static readonly Article[] hats={
            new("Без головного убора"),new("Кепка Canyon",7),new("Тёмная кепка",7),new("Кепка с юккой",7),
            new("Вязаная шапка",6),new("Полевая шляпа",14)
        };
        static readonly Article[] vests={new("Без жилета"),new("Стёганый табачный",28),new("Стёганый синий",28)};
        static readonly Article[] eyewear={new("Без очков"),new("Авиаторы",12),new("Спортивные",9)};
        internal static Article[] List(bool jesse,int category)=>category switch {
            Tops=>jesse?hoodies:shirts,Trousers=>pants,Shoes=>boots,Hats=>hats,Extra=>jesse?eyewear:vests,
            _=>throw new ArgumentOutOfRangeException(nameof(category))
        };
        internal static int Item(int outfit,int category)=>(outfit>>(category*4))&15;
        internal static int Change(int outfit,int category,int choice)=>
            (outfit&~(15<<(category*4)))|(choice<<(category*4));
    }

    [Serializable]
    internal sealed class SavedCloset
    {
        public int wearing;
        public int[] owned={1,1,1,1,1};
        public int[] sets={-1,-1,-1};

        internal SavedCloset Copy()=>new(){wearing=wearing,owned=(int[])owned.Clone(),sets=(int[])sets.Clone()};
        internal bool Has(int category,int index)=>(owned[category]&(1<<index))!=0;

        bool CanWear(int suit)
        {
            if((uint)suit>=1<<(Wardrobe.Count*4))return false;
            for(int i=0;i<Wardrobe.Count;i++)
                if(!Has(i,Wardrobe.Item(suit,i)))return false;
            return true;
        }

        internal bool Valid(bool jesse)
        {
            if(owned?.Length!=Wardrobe.Count || sets?.Length!=Wardrobe.Slots)return false;
            for(int i=0;i<Wardrobe.Count;i++)
                if(!Has(i,0) || (uint)owned[i]>=1<<Wardrobe.List(jesse,i).Length)return false;
            if(!CanWear(wearing))return false;
            foreach(int suit in sets)if(suit!=-1 && !CanWear(suit))return false;
            return true;
        }

        internal int Quote(bool jesse,int outfit)
        {
            int amount=0;
            for(int i=0;i<Wardrobe.Count;i++)
            {
                int id=Wardrobe.Item(outfit,i);
                if(!Has(i,id))amount+=Wardrobe.List(jesse,i)[id].Price;
            }
            return amount;
        }

        internal bool Confirm(bool jesse,int outfit,Finances ledger,bool inStore)
        {
            if((uint)outfit>=1<<(Wardrobe.Count*4))return false;
            for(int i=0;i<Wardrobe.Count;i++)
                if(Wardrobe.Item(outfit,i)>=Wardrobe.List(jesse,i).Length)return false;
            int amount=Quote(jesse,outfit);
            if(amount>0 && (!inStore || !ledger.SpendCash(jesse,amount,"Canyon Outfitters")))return false;
            for(int i=0;i<Wardrobe.Count;i++)owned[i]|=1<<Wardrobe.Item(outfit,i);
            wearing=outfit;
            return true;
        }
    }
}
