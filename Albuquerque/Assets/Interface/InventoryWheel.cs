using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    internal enum Gear { None, Hands, Lcr, Vela, Star, Keys, Wallet, Kit, Pills, Samples, Bat, SpikedBat }

    internal sealed partial class InventoryWheel
    {
        // Slots run clockwise from the top. Each character keeps a separate loadout.
        sealed class Loadout
        {
            public readonly Gear[] Weapons = new Gear[8];
            public readonly Gear[] Items = new Gear[8];
            public int Weapon = 2, Item;

            public Loadout(bool jesse)
            {
                Weapons[2] = Gear.Hands;
                Items[0] = jesse ? Gear.Star : Gear.Vela;
                Items[2] = Gear.Wallet;
                Items[3] = Gear.Kit;
                Items[5] = Gear.Pills;
                // Unique world equipment is projected into the slots by SyncWeapon.
            }
        }

        readonly Loadout walter = new(false), jesse = new(true);
        readonly PauseMenu menu;
        readonly HouseKeys keys;
        readonly Revolver weapon;
        readonly MenuAudio cues;
        readonly Cast cast;
        internal readonly FocusBackdrop Focus;
        readonly Texture2D[] icons = new Texture2D[(int)Gear.SpikedBat+1];
        readonly List<MixingSample> samples = new();
        int sampleIndex;
        internal int SampleCount => samples.Count;
        internal MixingSample Sample => samples[sampleIndex];
        float previousSpeed, started;
        Vector2 cursor;
        int consumedFrame = -1;
        bool moved;
        Loadout Owner => cast.IsJesse ? jesse : walter;
        internal bool Equipped => Owner.Weapons[Owner.Weapon] == Gear.Lcr;
        internal bool Active => Focus.Active;
        internal bool Choosing => Active || consumedFrame == Time.frameCount;
        internal bool Items { get; private set; }
        internal int Index { get; private set; }
        internal Gear[] Slots => Items ? Owner.Items : Owner.Weapons;
        internal Gear Selected => Slots[Index];
        internal Texture2D Icon(Gear id) => icons[(int)id];

        internal InventoryWheel(PauseMenu menu, Cast cast, MenuAudio cues, Revolver weapon)
        {
            this.menu = menu;
            keys = menu.Keys;
            this.cast = cast;
            this.cues = cues;
            this.weapon = weapon;
            SyncWeapon(false);
            Focus = new FocusBackdrop(menu);
            void Load(Gear id, string name) => icons[(int)id] = Resources.Load<Texture2D>("NM/" + name);
            icons[(int)Gear.Bat]=Resources.Load<Texture2D>("BloodCargo/Club");
            icons[(int)Gear.SpikedBat]=Resources.Load<Texture2D>("BloodCargo/ClubIron");
            Load(Gear.Lcr,"LCR");
            Load(Gear.Hands,"WheelFist");
            Load(Gear.Vela,"Vela");
            Load(Gear.Star,"Star");
            Load(Gear.Keys,"WheelKeys");
            icons[(int)Gear.Wallet]=menu.Cash.Icon;
            icons[(int)Gear.Kit]=HealthIcons.Create(false);
            icons[(int)Gear.Pills]=HealthIcons.Create(true);
        }

        internal void SyncWeapon(bool equip)
        {
            walter.Weapons[1] = weapon.OwnedBy(false) ? Gear.Lcr : Gear.None;
            jesse.Weapons[1] = weapon.OwnedBy(true) ? Gear.Lcr : Gear.None;
            if (walter.Weapons[1]==Gear.None && walter.Weapon==1) walter.Weapon=2;
            if (jesse.Weapons[1]==Gear.None && jesse.Weapon==1) jesse.Weapon=2;
            if (equip && Owner.Weapons[1]==Gear.Lcr) Owner.Weapon=1;
        }

        internal bool BatEquipped => Owner.Weapons[Owner.Weapon] is Gear.Bat or Gear.SpikedBat;
        internal void SyncBat(bool owned,bool modified)
        {
            jesse.Weapons[0]=!owned?Gear.None:modified?Gear.SpikedBat:Gear.Bat;
            if(!owned && jesse.Weapon==0)jesse.Weapon=2;
        }

        internal void FreeHand() => Owner.Weapon = 2;

        internal void RecordSample(int number,int quality)
        {
            if(samples.Count==0) icons[(int)Gear.Samples]=MixingSample.CreateIcon();
            samples.Add(new MixingSample(number,quality));
            sampleIndex=samples.Count-1;
            walter.Items[4]=Gear.Samples;
        }

        internal void Begin()
        {
            if (Active || menu.AppearanceControlLocked || menu.Health.Dead || keys.Busy || menu.Cash.Busy || menu.Paused || menu.UsingHatch || menu.HandsBusy || menu.Phone.Open || menu.Phone.Visible || menu.Selector.Choosing) return;
            menu.Selector.Cancel();
            sampleIndex=samples.Count-1;
            Owner.Items[6] = keys.Owned ? Gear.Keys : Gear.None;
            if (Owner.Items[Owner.Item] == Gear.None) Owner.Item = 0;
            previousSpeed = Time.timeScale;
            Time.timeScale *= .12f;
            started = Time.unscaledTime;
            moved = Items = false;
            Index = Owner.Weapon;
            cursor = Vector2.zero;
            Focus.Begin();
            cues.Open();
        }

        internal void SwitchTab()
        {
            if (!Active) return;
            moved = true;
            Items = !Items;
            Index = Items ? Owner.Item : Owner.Weapon;
            cursor = Vector2.zero;
            cues.Tick();
        }

        void Highlight(int slot)
        {
            moved = true;
            if (Index != slot) cues.Tick();
            Index = slot;
        }

        internal void Point(Vector2 delta)
        {
            if (!Active) return;
            cursor = Vector2.ClampMagnitude(cursor + delta, 4f);
            if (cursor.sqrMagnitude < .72f) return;
            int slot = Mathf.RoundToInt(Mathf.Atan2(cursor.x,cursor.y) * 4f / Mathf.PI);
            Highlight((slot + 8) % 8);
        }

        internal void Cycle(int step)
        {
            if (!Active) return;
            cursor = Vector2.zero;
            for (int j = 1; j <= 8; j++)
            {
                int next = (Index + step*j + 8) % 8;
                if (Slots[next] == Gear.None) continue;
                Highlight(next);
                return;
            }
        }

        internal void End(bool apply)
        {
            if (!Active) return;
            consumedFrame = Time.frameCount;
            // Keep the wheel's captured background and input ownership until
            // the player confirms or leaves the wallet.
            if (apply && Items && Selected==Gear.Wallet && !menu.WalletOpen)
            {
                Owner.Item=Index;
                menu.ShowWallet();
                cues.Accept();
                return;
            }
            Time.timeScale = previousSpeed;
            Focus.End();
            if(menu.WalletOpen)
            {
                menu.HideWallet();
                Focus.ClearImage();
                if(apply)cues.Accept(); else cues.Back();
                return;
            }
            if (!apply || Selected is Gear.None or Gear.Samples) { cues.Back(); return; }
            if(Selected is Gear.Kit or Gear.Pills)
            {
                if(menu.Health.Treat(Selected==Gear.Pills))Owner.Item=Index;
                else cues.Back();
                return;
            }
            menu.Cash.Pocket();
            if (Items)
            {
                Owner.Item = Index;
                if (Selected == Gear.Keys) keys.Toggle();
                else if (Selected == Gear.Star || Selected == Gear.Vela)
                {
                    keys.Pocket();
                    menu.Phone.Toggle();
                }
            }
            else
            {
                keys.Pocket();
                Owner.Weapon = Index;
            }
            cues.Accept();
        }

        internal bool HandleKeys()
        {
            if (menu.WalletOpen) { menu.WalletInput(); return true; }
            if (Input.GetKeyDown(KeyCode.Tab)) Begin();
            if (!Active) return false;
            if (Input.GetKeyDown(KeyCode.Escape)) { End(false); return true; }
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E))
                SwitchTab();
            else if (Selected==Gear.Samples && samples.Count>1 &&
                     (Input.GetKeyDown(KeyCode.PageUp) || Input.GetKeyDown(KeyCode.PageDown)))
            {
                int step=Input.GetKeyDown(KeyCode.PageUp)?-1:1;
                sampleIndex=(sampleIndex+samples.Count+step)%samples.Count;
                cues.Tick();
            }
            else if (Input.mouseScrollDelta.y > 0 || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.UpArrow))
                Cycle(-1);
            else if (Input.mouseScrollDelta.y < 0 || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.DownArrow))
                Cycle(1);
            else Point(new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")));

            if (!Input.GetKey(KeyCode.Tab))
            {
                if (!moved && Time.unscaledTime - started < .2f && weapon.OwnedBy(cast.IsJesse) && !keys.InHand && !menu.Cash.InHand)
                    Index = Equipped ? 2 : 1;
                End(true);
            }
            return true;
        }

        internal void Cancel()
        {
            End(false);
            Focus.ClearImage();
        }

        internal void Dispose()
        {
            Cancel();
            Object.Destroy(icons[(int)Gear.Kit]);
            Object.Destroy(icons[(int)Gear.Pills]);
            Object.Destroy(icons[(int)Gear.Samples]);
            Focus.Dispose();
        }
    }
}
