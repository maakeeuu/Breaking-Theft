using System;
using System.Collections.Generic;

namespace ABQ
{
    // Whole dollars. Cash carried by a hero is separate from the bank balance.
    internal sealed partial class Finances
    {
        internal readonly struct Entry
        {
            internal readonly DateTime Time;
            internal readonly string Title;
            internal readonly int Amount;
            internal readonly bool IsBank;

            internal Entry(DateTime time, string title, int amount, bool isBank)
            {
                Time = time;
                Title = title;
                Amount = amount;
                IsBank = isBank;
            }
        }

        internal sealed partial class Account
        {
            const int Limit = 64;
            readonly List<Entry> history = new(Limit);
            internal IReadOnlyList<Entry> History { get; }
            internal int Cash { get; private set; }
            internal int Bank { get; private set; }
            internal int Due { get; private set; }
            internal double FuelCredit { get; set; }

            internal Account(DateTime time, int cash, int bank)
            {
                History = history.AsReadOnly();
                Record(new Entry(time, "Наличные на старте", cash, false));
                Record(new Entry(time, "Остаток на счёте", bank, true));
            }

            internal void Record(Entry entry, int debtChange = 0)
            {
                if (entry.IsBank) Bank += entry.Amount;
                else Cash += entry.Amount;
                Due += debtChange;
                if (history.Count == Limit) history.RemoveAt(Limit - 1);
                history.Insert(0, entry);
            }
        }

        readonly GameClock clock;
        readonly Account walter, jesse;
        DateTime processed;
        internal event Action<bool, Entry> Changed;

        internal Finances(GameClock clock)
        {
            this.clock = clock;
            processed = clock.Now;
            walter = new Account(processed, 47, 1842);
            jesse = new Account(processed, 386, 93);
        }

        internal Account For(bool jesse) => jesse ? this.jesse : walter;

        void Post(bool jesse, Entry entry, int debtChange = 0)
        {
            For(jesse).Record(entry, debtChange);
            Changed?.Invoke(jesse, entry);
        }

        internal void PayForFuel(bool jesse,FuelTank.Offer offer)
        {
            Account buyer=For(jesse);
            buyer.FuelCredit=offer.Change;
            string title=offer.Delivery?"Подвоз бензина":"Sol Mesa";
            if(offer.Debt>0)title+=" (долг $"+offer.Debt+")";
            var cash=new Entry(clock.Now,title,-offer.Cash,false);
            var bank=new Entry(clock.Now,title,-offer.Bank,true);
            if(offer.Cash>0)buyer.Record(cash);
            if(offer.Bank>0 || offer.Debt>0)buyer.Record(bank,offer.Debt);
            if(offer.Cash>0)Changed?.Invoke(jesse,cash);
            if(offer.Bank>0 || offer.Debt>0)Changed?.Invoke(jesse,bank);
        }

        internal bool SpendCash(bool jesse, int amount, string title)
        {
            if (amount <= 0 || amount > For(jesse).Cash) return false;
            Post(jesse, new Entry(clock.Now, title, -amount, false));
            return true;
        }

        internal bool AddCash(bool jesse, int amount, string title)
        {
            if (amount <= 0 || amount > int.MaxValue - For(jesse).Cash) return false;
            Post(jesse, new Entry(clock.Now, title, amount, false));
            return true;
        }

        internal bool Transfer(bool fromJesse, int amount)
        {
            Account from = For(fromJesse), to = For(!fromJesse);
            if (amount <= 0 || amount > from.Cash || amount > int.MaxValue - to.Cash) return false;
            var debit = new Entry(clock.Now, fromJesse ? "Передано Уолтеру" : "Передано Джесси", -amount, false);
            var credit = new Entry(clock.Now, fromJesse ? "От Джесси" : "От Уолтера", amount, false);
            // Both balances must be final before either HUD notification fires.
            from.Record(debit);
            to.Record(credit);
            Changed?.Invoke(fromJesse, debit);
            Changed?.Invoke(!fromJesse, credit);
            return true;
        }

        internal bool Earn(bool jesse, int amount, string title) =>
            Deposit(jesse, clock.Now, amount, title);

        bool Deposit(bool jesse, DateTime time, int amount, string title)
        {
            var account = For(jesse);
            if (amount <= 0 || amount > int.MaxValue - account.Bank) return false;
            Post(jesse, new Entry(time, title, amount, true));
            int payment = Math.Min(account.Due, account.Bank);
            if (payment > 0) Post(jesse, new Entry(time, "Погашение долга", -payment, true), -payment);
            return true;
        }

        void Charge(DateTime time, int amount, string title)
        {
            int paid = Math.Min(walter.Bank, amount);
            int shortfall = amount - paid;
            if (shortfall > 0) title += " (долг)";
            Post(false, new Entry(time, title, -paid, true), shortfall);
        }

        internal void Advance()
        {
            DateTime now = clock.Now, previous = processed;
            if (now <= previous || (now.Hour == previous.Hour && now.Date == previous.Date)) return;
            processed = now;

            // Process each crossed date in order. A skipped work shift must still
            // produce transactions at their scheduled times, including midnight crossings.
            for (var day = previous.Date; day <= now.Date; day = day.AddDays(1))
            {
                int after = day == previous.Date ? previous.Hour : -1;
                int through = day == now.Date ? now.Hour : 23;
                if (day.Day == 1 && after < 9 && through >= 9)
                    Charge(day.AddHours(9), 940, "Ипотека");
                if (day.DayOfWeek == DayOfWeek.Wednesday && after < 10 && through >= 10)
                    Charge(day.AddHours(10), 180, "Лечение");
                if (day.DayOfWeek == DayOfWeek.Friday && after < 16 && through >= 16)
                    Deposit(false, day.AddHours(16), 720, "Зарплата в школе");
                if (after < 19 && through >= 19)
                    Charge(day.AddHours(19), 24, "Семейные расходы");
            }
        }
    }
}
