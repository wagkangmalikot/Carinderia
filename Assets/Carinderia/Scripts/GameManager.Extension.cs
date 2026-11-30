namespace Carinderia
{
    /// <summary>
    /// Store extension (step 1 on the way from carinderia to restaurant): an annex on the stall's right side.
    ///  - Kitchen extension: a second gas stove with burners 4 and 5 (needs the 3rd burner).
    ///  - Dining extension: 2 more tables (+6 seats), a few more customers and a new decor spot (needs the extra table).
    /// </summary>
    public partial class GameManager
    {
        public const int KitchenExtCost = 3000;
        public const int DiningExtCost = 3500;

        void BuyKitchenExt()
        {
            if (Data.burners < 3) return;
            Data.kitchenExt = true;
            Toast(Lang.T("Lumaki ang kusina! May ika-4 at ika-5 na kalan na.", "The kitchen is bigger! Burners 4 and 5 are ready."));
        }

        void BuyDiningExt()
        {
            if (!Data.extraTable) return;
            Data.diningExt = true;
            Toast(Lang.T("Lumaki ang kainan! 6 pang upuan at mas maraming customer.", "The dining area is bigger! 6 more seats and more customers."));
        }

        public bool Test_BuyKitchenExt() => Data.burners >= 3 && !Data.kitchenExt && TryBuyUpgrade(KitchenExtCost, BuyKitchenExt);
        public bool Test_BuyDiningExt() => Data.extraTable && !Data.diningExt && TryBuyUpgrade(DiningExtCost, BuyDiningExt);
    }
}
