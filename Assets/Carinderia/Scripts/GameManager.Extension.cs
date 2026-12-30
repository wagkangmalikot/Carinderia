namespace Carinderia
{
    /// <summary>
    /// The road from carinderia to restaurant.
    /// Step 1, store extension: an annex on the stall's right side.
    ///  - Kitchen extension: a prep table and a refrigerator (needs the 3rd burner).
    ///  - Dining extension: 2 more tables (+6 seats), a few more customers and a new decor spot (needs the extra table).
    /// Step 2, renovation: new floor tiles, wood panelling, windows and a wooden signboard. Menu prices +20%
    /// and Cozy +2 (bigger tips). Needs 4 stars and at least one half of the extension.
    /// </summary>
    public partial class GameManager
    {
        public const int KitchenExtCost = 3000;
        public const int DiningExtCost = 3500;
        public const int RenovationCost = 6000;
        public const float RenovationRepNeeded = 4f;
        public const float RenovationPriceMultiplier = 1.2f;

        public bool CanRenovate => !Data.renovated && Data.AnyExtension && Data.reputation >= RenovationRepNeeded && ProgressBlocker("renovation") == null;

        /// <summary>Paid for the renovation: with realistic progress the builders take a few days first.</summary>
        void BuyRenovation()
        {
            if (!CanRenovate) return;
            if (RealisticProgress) StartConstruction("renovation");
            else BuyRenovationNow();
        }

        void BuyRenovationNow()
        {
            if (Data.renovated) return;
            Data.renovated = true;
            GameDatabase.PriceMultiplier = RenovationPriceMultiplier;
            Toast(Lang.T("Bagong-bago ang tindahan! +20% sa presyo, Cozy +2. Pangalanan ito: \"Palitan ang pangalan\" sa Upgrades.",
                         "The store looks brand new! Prices +20%, Cozy +2. Name it with \"Rename store\" in Upgrades."));
        }

        string RenovationLockText => ProgressBlocker("renovation") ?? (!Data.AnyExtension ? Lang.T("Extension muna", "Build an extension first")
                                   : Lang.T("Kailangan ng 4 na bituin", "Needs 4 stars"));

        void BuyKitchenExt()
        {
            if (Data.burners < 3) return;
            Data.kitchenExt = true;
            Toast(Lang.T("Lumaki ang kusina! May ref na: hindi agad napapanis ang ulam.", "The kitchen is bigger! Its fridge keeps your food from spoiling."));
        }

        void BuyDiningExt()
        {
            if (!Data.extraTable) return;
            Data.diningExt = true;
            Toast(Lang.T("Lumaki ang kainan! 6 pang upuan at mas maraming customer.", "The dining area is bigger! 6 more seats and more customers."));
        }

        public bool Test_BuyKitchenExt() => Data.burners >= 3 && !Data.kitchenExt && TryBuyUpgrade(KitchenExtCost, BuyKitchenExt);
        public bool Test_BuyRenovation() => CanRenovate && TryBuyUpgrade(RenovationCost, BuyRenovation);
        public bool Test_BuyDiningExt() => Data.extraTable && !Data.diningExt && TryBuyUpgrade(DiningExtCost, BuyDiningExt);
    }
}
