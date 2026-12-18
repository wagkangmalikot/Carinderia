using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Restaurant growth (Upgrades > Store, after the restaurant):
    ///  - Bigger building: a dining hall wing on the left (4 tables, 12 seats). Diners come in by its side door.
    ///  - 2nd floor: a function room over the hall (4 tables, 12 seats). Reservations and parties are seated up there
    ///    and tip a bigger bonus (GameManager.Restaurant2.cs); with it, more parties book.
    /// The Dining button cycles through the dining rooms: Dining -> Hall -> 2F.
    /// </summary>
    public partial class GameManager
    {
        public const int BigBuildingCost = 30000;
        public const int SecondFloorCost = 45000;
        public const float SecondFloorRepNeeded = 4.6f;

        public bool CanBuyBigBuilding => Data.restaurant && !Data.bigBuilding && Builder != null && Builder.HasWingSite;
        public bool CanBuySecondFloor => Data.bigBuilding && !Data.secondFloor && Data.reputation >= SecondFloorRepNeeded;

        string BigBuildingLockText => !Data.restaurant ? Lang.T("Restaurant muna", "Restaurant first") : Lang.T("Hindi pa pwede", "Not available");
        string SecondFloorLockText => !Data.bigBuilding ? Lang.T("Dining hall muna", "Dining hall first") : Lang.T("Kailangan ng 4.6 na bituin", "Needs 4.6 stars");

        void BuyBigBuilding()
        {
            if (!CanBuyBigBuilding) return;
            Data.bigBuilding = true;
            Toast(Lang.T("Lumaki ang restaurant! Bagong dining hall sa kaliwa: 4 na mesa. (Pindutin ulit ang Kainan para makita.)",
                         "The restaurant grew! A new dining hall on the left: 4 tables. (Tap Dining again to see it.)"));
        }

        void BuySecondFloor()
        {
            if (!CanBuySecondFloor) return;
            Data.secondFloor = true;
            Toast(Lang.T("May 2nd floor na! Function room para sa reserbasyon at mga party.",
                         "A 2nd floor! A function room for reservations and parties."));
        }

        public bool Test_BuyBigBuilding() => CanBuyBigBuilding && TryBuyUpgrade(BigBuildingCost, BuyBigBuilding);
        public bool Test_BuySecondFloor() => CanBuySecondFloor && TryBuyUpgrade(SecondFloorCost, BuySecondFloor);

        /// <summary>Tapping Dining while in a dining room moves on to the next one.</summary>
        CameraView NextDiningView(CameraView v)
        {
            if (v == CameraView.Dining) return Rig.HasHall ? CameraView.Hall : Rig.HasUpstairs ? CameraView.Upstairs : CameraView.Dining;
            if (v == CameraView.Hall) return Rig.HasUpstairs ? CameraView.Upstairs : CameraView.Dining;
            return CameraView.Dining;
        }

        static bool IsDiningView(CameraView v) => v == CameraView.Dining || v == CameraView.Hall || v == CameraView.Upstairs;

        void ApplyHallCamera(float aspect)
        {
            float size = Mathf.Max(Builder.HallHalfWidth / aspect, 1.8f);
            Rig.SetHallViews(Builder.WingShown, Builder.HallFocus, size, Builder.UpstairsShown, Builder.UpFocus, size);
            if (Builder.WingShown)
            {
                Rig.HallMinX = StallBuilder.WingMinX; Rig.HallMaxX = StallBuilder.WingMaxX;
                Rig.HallMinZ = StallBuilder.WingFrontZ; Rig.HallMaxZ = StallBuilder.WingBackZ;
            }
            else { Rig.HallMinX = -99f; Rig.HallMaxX = -98f; }
            Rig.UpstairsY = Builder.UpstairsShown ? Builder.FloorY + StallBuilder.UpLift * 0.6f : 99f;
        }
    }
}
