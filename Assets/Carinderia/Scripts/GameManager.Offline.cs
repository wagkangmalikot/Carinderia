using System;
using System.Globalization;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Offline coins ("kita habang wala ka"): the store earns a little while the game is closed, and the player
    /// claims it on the title screen at the next login.
    /// Kept in PlayerPrefs, not the save file: the time is written mid-day too, and a day is only saved between days.
    /// </summary>
    public partial class GameManager
    {
        public const int OfflinePesosPerHour = 20;
        public const int OfflineMaxHours = 8;          // the pile stops growing here (also across several logins)
        public const int OfflineMinMinutes = 30;       // shorter breaks don't count
        public const int OfflineMaxCoins = OfflinePesosPerHour * OfflineMaxHours;

        string OfflineSeenKey => "offline_seen_" + SaveFileName;
        string OfflineCoinsKey => "offline_coins_" + SaveFileName;
        float offlineNextCheck;

        public int OfflineCoins => PlayerPrefs.GetInt(OfflineCoinsKey, 0);

        /// <summary>Adds what was earned since the game was last seen running, then remembers "now".
        /// Called at start, on coming back to the app and every half minute while playing.</summary>
        void CheckOfflineCoins()
        {
            offlineNextCheck = Time.unscaledTime + 30f;
            long now = DateTime.UtcNow.Ticks;
            long.TryParse(PlayerPrefs.GetString(OfflineSeenKey, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out long seen);
            if (seen > 0)
            {
                double minutes = TimeSpan.FromTicks(now - seen).TotalMinutes;
                if (minutes >= OfflineMinMinutes)
                {
                    int earned = (int)Math.Min(minutes * OfflinePesosPerHour / 60.0, OfflineMaxCoins);
                    PlayerPrefs.SetInt(OfflineCoinsKey, Mathf.Min(OfflineCoins + earned, OfflineMaxCoins));
                }
            }
            // never move the time back: setting the phone's clock forward and back again earns nothing twice
            PlayerPrefs.SetString(OfflineSeenKey, Math.Max(seen, now).ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }

        /// <summary>Puts the waiting coins in the cash box. Only between days (from the title screen).</summary>
        public int ClaimOfflineCoins()
        {
            int coins = OfflineCoins;
            if (coins <= 0 || menuMidGame) return 0;
            Data.money += coins;
            PlayerPrefs.DeleteKey(OfflineCoinsKey);
            PlayerPrefs.Save();
            SaveGame();
            Sfx.Play("unlock");
            Toast(Lang.T("Nakuha mo ang ₱" + coins + "!", "You got ₱" + coins + "!"));
            return coins;
        }

        /// <summary>Tests: pretend the game was last seen this many hours ago, then check.</summary>
        public void Test_AwayFor(double hours)
        {
            PlayerPrefs.SetString(OfflineSeenKey, DateTime.UtcNow.AddHours(-hours).Ticks.ToString(CultureInfo.InvariantCulture));
            CheckOfflineCoins();
        }

        public void Test_ClearOfflineCoins() => ClearOfflineCoins();

        /// <summary>A new game starts with nothing waiting.</summary>
        void ClearOfflineCoins()
        {
            PlayerPrefs.DeleteKey(OfflineCoinsKey);
            PlayerPrefs.DeleteKey(OfflineSeenKey);
        }

        /// <summary>The claim box over the title screen. True while it is up (the menu waits behind it).</summary>
        bool DrawOfflineClaim(float w)
        {
            int coins = OfflineCoins;
            if (coins <= 0 || menuMidGame || menuNewStep > 0 || menuConfirmNew || !HasProgress) return false;
            var fit = BeginFit(w, 340f);
            Rect r = new Rect(w / 2f - 330f, Mathf.Max(8f, VirtualHeight / 2f - 170f), 660f, 340f);
            UiKit.PanelWithHeader(r, Lang.T("Maligayang pagbabalik!", "Welcome back!"), Lang.T("Kumita ang tindahan habang wala ka", "Your store earned while you were away"), UiKit.Orange, "store", false);
            GUI.Label(new Rect(r.x, r.y + 110f, r.width, 100f), "₱" + coins, UiKit.Label(72, UiKit.DarkGreen, TextAnchor.MiddleCenter, true));
            if (GUI.Button(new Rect(r.x + 130f, r.yMax - 100f, r.width - 260f, 72f), Lang.T("Kunin!", "Claim!"), UiKit.Button(UiKit.Green, 30)))
                ClaimOfflineCoins();
            EndFit(fit);
            return true;
        }
    }
}
