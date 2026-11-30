using UnityEngine;

namespace Carinderia
{
    /// <summary>Special days on the calendar.</summary>
    public enum DayEvent { None, Payday, Fiesta }

    /// <summary>
    /// Calendar events:
    ///  - Payday (every 15th day: 15, 30, 45...): more customers, bigger orders, bigger tips.
    ///  - Fiesta (every 7th day): the most customers, most of them dine in; banderitas over the stall.
    /// The prep screen announces today's event and the closing screen says what's coming tomorrow.
    /// </summary>
    public partial class GameManager
    {
        public DayEvent TodayEvent { get; private set; }

        public static DayEvent EventFor(int day) => day <= 0 ? DayEvent.None
                                                    : day % 7 == 0 ? DayEvent.Fiesta
                                                    : day % 15 == 0 ? DayEvent.Payday
                                                    : DayEvent.None;

        /// <summary>Customer arrival multiplier for today.</summary>
        public float EventCrowd => TodayEvent == DayEvent.Fiesta ? 1.6f : TodayEvent == DayEvent.Payday ? 1.35f : 1f;
        public float EventTipBonus => TodayEvent == DayEvent.Payday ? 1.5f : TodayEvent == DayEvent.Fiesta ? 1.25f : 1f;

        public static string EventName(DayEvent e) => e == DayEvent.Payday ? Lang.T("Sweldo!", "Payday!")
                                                     : e == DayEvent.Fiesta ? Lang.T("Pista!", "Fiesta!") : "";

        void SetupDayEvent()
        {
            TodayEvent = EventFor(Data.day);
            Builder.SetFiesta(TodayEvent == DayEvent.Fiesta);
        }

        void AnnounceDayEvent()
        {
            if (TodayEvent == DayEvent.Payday)
                Toast(Lang.T("Araw ng sweldo! Maraming customer at mas malaki ang order at tip. Magluto ng marami!",
                             "Payday! More customers, bigger orders and tips. Cook plenty!"));
            if (TodayEvent != DayEvent.None) Sfx.Play(TodayEvent == DayEvent.Fiesta ? "fiesta" : "register");
            if (TodayEvent == DayEvent.Fiesta)
                Toast(Lang.T("Pista sa barangay! Pinakamaraming customer, karamihan kakain dito. Linisin ang mga mesa!",
                             "Barangay fiesta! The busiest day, and most people dine in. Keep the tables clean!"));
        }

        /// <summary>For the closing screen: "Tomorrow: Payday!" (empty when tomorrow is a normal day).</summary>
        public string TomorrowEventText()
        {
            var e = EventFor(Data.day + 1);
            return e == DayEvent.None ? "" : Lang.T("Bukas: ", "Tomorrow: ") + EventName(e) +
                   (e == DayEvent.Payday ? Lang.T(" Mag-stock ng sangkap.", " Stock up on ingredients.")
                                         : Lang.T(" Mag-stock at maghanda ng mesa.", " Stock up and get the tables ready."));
        }
    }
}
