using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Extra "Itsura mo" pieces you earn as the stall grows, the "Bahala na!" random look and "Gaya ko"
    /// (a staff member copies your face). Unlocks:
    ///  - Barong / Filipiniana: from your first barangay fiesta (day 7)
    ///  - Hard hat: once the renovation starts
    ///  - Chef jacket: once you're a restaurant
    /// A hairnet (or face mask) also helps at the barangay inspection (GameManager.Life.cs).
    /// </summary>
    public partial class GameManager
    {
        static readonly string[] LockedLooks = { "barong", "filipiniana", "hardhat", "chef" };

        public bool LookUnlocked(string item)
        {
            if (lookForNewGame) return System.Array.IndexOf(LockedLooks, item) < 0;   // a new game starts with the basics
            switch (item)
            {
                case "barong":
                case "filipiniana": return Data.day >= 7 || TodayEvent == DayEvent.Fiesta;
                case "hardhat": return Data.renovated || Data.building == "renovation" || Data.building == "restaurant";
                case "chef": return Data.restaurant;
                default: return true;
            }
        }

        static string UnlockHint(string item)
        {
            switch (item)
            {
                case "barong":
                case "filipiniana": return Lang.T("Makukuha sa unang pista (Day 7)", "Unlocks at your first fiesta (day 7)");
                case "hardhat": return Lang.T("Makukuha kapag nagpa-renovate", "Unlocks when you renovate");
                case "chef": return Lang.T("Makukuha kapag restaurant ka na", "Unlocks when you become a restaurant");
                default: return "";
            }
        }

        /// <summary>Morning: tells you once about each newly unlocked piece.</summary>
        void AnnounceLookUnlocks()
        {
            if (Data == null) return;
            var seen = new List<string>(string.IsNullOrEmpty(Data.looksSeen) ? new string[0] : Data.looksSeen.Split(','));
            foreach (var item in LockedLooks)
            {
                if (seen.Contains(item) || !LookUnlocked(item)) continue;
                seen.Add(item);
                string name = item == "hardhat" ? StaffLook.HatName(item) : StaffLook.OutfitName(item);
                Toast(Lang.T("Bago sa Itsura mo: " + name + "! (Settings → Itsura mo)", "New in Your look: " + name + "! (Settings → Your look)"));
                Sfx.Play("unlock");
            }
            Data.looksSeen = string.Join(",", seen);
        }

        /// <summary>"Bahala na!": a random look (keeps boy / girl). Only unlocked pieces.</summary>
        void RandomLook(StaffLookData d, bool owner)
        {
            T Pick<T>(T[] a) => a[Random.Range(0, a.Length)];
            d.skin = Random.Range(0, StaffLook.Skin.Length);
            d.hair = Random.Range(0, StaffLook.Hair.Length);
            d.iris = Random.Range(0, StaffLook.Iris.Length);
            d.shirt = Random.Range(0, StaffLook.Uniform.Length);
            d.cap = Random.Range(0, StaffLook.Uniform.Length);
            d.apron = Random.Range(0, StaffLook.Uniform.Length);
            d.eyes = Pick(StaffLook.Eyes);
            if (!owner) return;
            d.hairStyle = Pick(StaffLook.HairStyles);
            d.mouth = Pick(StaffLook.Mouths);
            var hats = new List<string>();
            foreach (var h in StaffLook.Hats) if (LookUnlocked(h)) hats.Add(h);
            d.hat = Random.value < 0.4f ? "none" : hats[Random.Range(0, hats.Count)];
            var outfits = new List<string>();
            foreach (var o in StaffLook.Outfits) if (LookUnlocked(o)) outfits.Add(o);
            d.outfit = Random.value < 0.6f ? "none" : outfits[Random.Range(0, outfits.Count)];
            d.noApron = d.outfit == "barong" || d.outfit == "filipiniana";
            d.glasses = Random.value < 0.2f;
            d.accs = "";
            if (Random.value < 0.25f) d.SetAcc(Pick(StaffLook.HeadAccs), true);
            if (Random.value < 0.3f) d.SetAcc(Random.value < 0.5f ? "freckles" : "mole", true);
            if (d.gender == 0 && Random.value < 0.2f) d.SetAcc("beard", true);
            if (Random.value < 0.15f) d.SetAcc("towel", true);
        }

        /// <summary>"Gaya ko": the staff member gets your skin, hair colour, eye colour and eyes.</summary>
        static void CopyFace(StaffLookData from, StaffLookData to)
        {
            to.skin = from.skin; to.hair = from.hair; to.iris = from.iris; to.eyes = from.eyes;
        }

        /// <summary>Inspection: a hairnet or a face mask on you counts as one problem fewer.</summary>
        bool WearingFoodSafety()
        {
            var d = OwnerActor.GetLook(Data);
            return d.HasAcc("hairnet") || d.HasAcc("mask") || d.hat == "toque";
        }
    

        // ---------------------------------------------------------------- emotes (your avatar reacts)
        float nextSweatCheck;

        void OwnerEmote(OwnerActor.EmoteKind k)
        {
            if (Builder != null && Builder.Owner != null) Builder.Owner.Emote(k);
        }

        /// <summary>During the busiest part of service your avatar wipes its sweat now and then.</summary>
        void UpdateOwnerSweat()
        {
            if (CurrentPhase != Phase.Service || Time.time < nextSweatCheck || Builder == null || Builder.Owner == null) return;
            nextSweatCheck = Time.time + 9f;
            bool busy = TodayEvent != DayEvent.None || (ServiceTimeLeft > 0f && ServiceTimeLeft < 30f);
            if (busy && Random.value < 0.5f && !Builder.Owner.OnJob) OwnerEmote(OwnerActor.EmoteKind.Sweat);
        }

        /// <summary>The bubble over your avatar while it reacts (drawn with the other world labels).</summary>
        void DrawOwnerEmote()
        {
            var o = Builder != null ? Builder.Owner : null;
            if (o == null || !o.Showing) return;
            switch (o.CurrentEmote)
            {
                case OwnerActor.EmoteKind.Cheer: WorldChip(o.transform.position + Vector3.up * 2.25f, "star", Lang.T("Yehey!", "Yay!"), UiKit.Yellow, true); break;
                case OwnerActor.EmoteKind.Sweat: WorldChip(o.transform.position + Vector3.up * 2.25f, null, Lang.T("Hay, pagod!", "Phew!"), UiKit.Blue); break;
                case OwnerActor.EmoteKind.Droop: WorldChip(o.transform.position + Vector3.up * 2.25f, "sad", Lang.T("Ay, sunog...", "Oh no...") , UiKit.Gray); break;
            }
        }
    

        // ---------------------------------------------------------------- how people call you
        /// <summary>Your name as people say it: "ALFIE" -> "Alfie" ("" if you didn't give one).</summary>
        public string PlayerFirstName
        {
            get
            {
                string n = Data != null ? Data.playerName : "";
                if (string.IsNullOrEmpty(n)) return "";
                var parts = n.ToLowerInvariant().Split(' ');
                for (int i = 0; i < parts.Length; i++)
                    if (parts[i].Length > 0) parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
                return string.Join(" ", parts);
            }
        }

        bool PlayerIsGirl => Data != null && OwnerActor.GetLook(Data).gender == 1;

        /// <summary>Used by Lang.T for {ka} / {boss} / {iho} / {name}.</summary>
        string FillNames(string s)
        {
            string n = PlayerFirstName;   // "" before a save is loaded: just "Kuya" / "Boss"
            string ka = (PlayerIsGirl ? "Ate" : "Kuya") + (n.Length > 0 ? " " + n : "");
            return s.Replace("{ka}", ka)
                    .Replace("{boss}", n.Length > 0 ? "Boss " + n : "Boss")
                    .Replace("{iho}", PlayerIsGirl ? "iha" : "iho")
                    .Replace("{name}", n.Length > 0 ? n : (PlayerIsGirl ? "Ate" : "Kuya"));
        }
    }
}
