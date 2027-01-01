using System.Collections.Generic;

namespace Carinderia
{
    /// <summary>
    /// How each dish is really cooked in a carinderia, step by step, in the right order. Each step says what your
    /// hand does (CookingMiniGame.cs) and, where it matters, which ingredient goes in, the flame it needs and what
    /// you must NOT do (stir adobo while the vinegar boils off, stir pinakbet and mash the vegetables).
    /// A dish without a flow here falls back to its short step list in GameData.
    /// </summary>
    public partial class CookingMiniGame
    {
        public class CookStep
        {
            public string fil, en;
            public Action act;
            public string ing;          // the ingredient this step uses (Pick / Pour / pictures); "a|b" = either is right
            public float lo = 0.42f, hi = 0.7f;   // the flame band (Heat / Simmer) or the doneness band (Brown)
            public bool noStir;         // stirring now is a mistake
            public string Text => Lang.T(fil, en);
        }

        static CookStep S(Action a, string fil, string en, string ing = null, float lo = -1f, float hi = -1f, bool noStir = false)
        {
            var s = new CookStep { act = a, fil = fil, en = en, ing = ing, noStir = noStir };
            if (a == Action.Heat) { s.lo = 0.72f; s.hi = 1f; }
            if (a == Action.Brown) { s.lo = 0.6f; s.hi = 0.82f; }
            if (lo >= 0f) s.lo = lo;
            if (hi >= 0f) s.hi = hi;
            return s;
        }

        const float Low = 0.18f, LowHi = 0.42f;   // a low flame band for slow simmering

        static readonly Dictionary<string, CookStep[]> Flows = new Dictionary<string, CookStep[]>
        {
            ["adobo"] = new[]
            {
                S(Action.Heat,   "Painitin ang mantika", "Heat the oil", "mantika"),
                S(Action.Add,    "Ilagay ang bawang", "Add the garlic", "bawang"),
                S(Action.Brown,  "Igisa hanggang mag-golden ang bawang", "Saute until the garlic is golden", "bawang"),
                S(Action.Add,    "Ilagay ang baboy", "Add the pork", "baboy"),
                S(Action.Brown,  "Pasingawin hanggang mamula-mula ang baboy", "Brown the pork", "baboy", 0.55f, 0.85f),
                S(Action.Pour,   "Ibuhos ang toyo at suka", "Pour in the soy sauce and vinegar", "toyo"),
                S(Action.Boil,   "Pakuluan - HUWAG haluin habang kumukulo ang suka", "Bring to a boil - DON'T stir while the vinegar cooks off", "suka", noStir: true),
                S(Action.Boil,   "Hinaan ang apoy at palaputin ang sarsa", "Lower the flame and let the sauce thicken", "toyo", Low, LowHi),
            },
            ["sinigang"] = new[]
            {
                S(Action.Pour,   "Lagyan ng tubig ang kaldero", "Fill the pot with water", "tubig"),
                S(Action.Add,    "Ilagay ang baboy", "Add the pork", "baboy"),
                S(Action.Add,    "Isama ang kamatis at sibuyas", "Add the tomato and onion", "kamatis|sibuyas"),
                S(Action.Boil,   "Pakuluan hanggang lumambot ang baboy", "Boil until the pork is tender", "baboy"),
                S(Action.Add,    "Ilagay ang sinigang mix", "Add the sinigang mix", "sampalok"),
                S(Action.Stir,   "Haluin para matunaw ang asim", "Stir so the sour mix dissolves", "sampalok"),
                S(Action.Add,    "Isunod ang gulay (kangkong huli)", "Add the vegetables (kangkong last)", "gulay_sinigang"),
                S(Action.Boil,   "Isang kulo lang - huwag i-overcook ang gulay", "Just one boil - don't overcook the greens", "gulay_sinigang", Low, LowHi),
            },
            ["menudo"] = new[]
            {
                S(Action.Heat,   "Painitin ang mantika", "Heat the oil", "mantika"),
                S(Action.Add,    "Ilagay ang bawang at sibuyas", "Add the garlic and onion", "bawang|sibuyas"),
                S(Action.Brown,  "Igisa hanggang lumambot ang sibuyas", "Saute until the onion softens", "sibuyas", 0.5f, 0.78f),
                S(Action.Add,    "Ilagay ang baboy", "Add the pork", "baboy"),
                S(Action.Brown,  "Pasingawin ang baboy", "Brown the pork", "baboy", 0.55f, 0.85f),
                S(Action.Pour,   "Ibuhos ang tomato sauce", "Pour in the tomato sauce", "tomato_sauce"),
                S(Action.Boil,   "Pakuluan hanggang lumambot ang baboy", "Simmer until the pork is tender", "baboy"),
                S(Action.Add,    "Idagdag ang patatas at karot", "Add the potato and carrot", "patatas_karot"),
                S(Action.Boil,   "Hinaan ang apoy hanggang maluto ang patatas", "Lower the flame until the potato is cooked", "patatas_karot", Low, LowHi),
            },
            ["pinakbet"] = new[]
            {
                S(Action.Heat,   "Painitin ang mantika", "Heat the oil", "mantika"),
                S(Action.Add,    "Ilagay ang bawang", "Add the garlic", "bawang"),
                S(Action.Brown,  "Igisa hanggang mag-golden", "Saute until golden", "bawang"),
                S(Action.Add,    "Ilagay ang bagoong", "Add the shrimp paste", "bagoong"),
                S(Action.Fry,    "Igisa ang bagoong", "Saute the shrimp paste", "bagoong"),
                S(Action.Add,    "Ilagay ang kamatis", "Add the tomato", "kamatis"),
                S(Action.Add,    "Ilagay ang gulay (kalabasa una)", "Add the vegetables (squash first)", "gulay_pinakbet"),
                S(Action.Fry,    "I-toss ang kawali - HUWAG haluin, madudurog ang gulay", "Toss the pan - DON'T stir or the vegetables get mushy", "gulay_pinakbet", noStir: true),
            },
            ["tinola"] = new[]
            {
                S(Action.Add,    "Ilagay ang luya, bawang at sibuyas", "Add the ginger, garlic and onion", "luya|bawang|sibuyas"),
                S(Action.Brown,  "Igisa hanggang bumango", "Saute until fragrant", "luya", 0.5f, 0.78f),
                S(Action.Add,    "Ilagay ang manok", "Add the chicken", "manok"),
                S(Action.Brown,  "Sangkutsahin ang manok", "Brown the chicken a little", "manok", 0.55f, 0.85f),
                S(Action.Pour,   "Lagyan ng tubig", "Add water", "tubig"),
                S(Action.Boil,   "Pakuluan hanggang lumambot ang manok", "Boil until the chicken is tender", "manok"),
                S(Action.Add,    "Isunod ang sayote at malunggay", "Add the chayote and moringa", "gulay_tinola"),
                S(Action.Boil,   "Mahinang apoy - huwag i-overcook ang gulay", "Low flame - don't overcook the greens", "gulay_tinola", Low, LowHi),
            },
            ["bicolexpress"] = new[]
            {
                S(Action.Add,    "Ilagay ang bawang at baboy", "Add the garlic and pork", "bawang|baboy"),
                S(Action.Brown,  "Pasingawin ang baboy", "Brown the pork", "baboy", 0.55f, 0.85f),
                S(Action.Add,    "Ilagay ang bagoong", "Add the shrimp paste", "bagoong"),
                S(Action.Pour,   "Ibuhos ang gata", "Pour in the coconut milk", "gata"),
                S(Action.Stir,   "Haluin para hindi mamuo ang gata", "Stir so the coconut milk doesn't curdle", "gata"),
                S(Action.Add,    "Ilagay ang sili", "Add the chilies", "sili"),
                S(Action.Boil,   "Mahinang apoy hanggang lumapot", "Low flame until it thickens", "gata", Low, LowHi),
            },
            ["tortangtalong"] = new[]
            {
                S(Action.Add,    "Ilagay ang talong at ihawin", "Put the eggplant on to grill", "talong"),
                S(Action.Brown,  "Ihawin hanggang lumambot", "Grill until soft", "talong", 0.55f, 0.85f),
                S(Action.Add,    "Ilagay ang binating itlog at sibuyas", "Add the beaten egg and onion", "itlog|sibuyas"),
                S(Action.Heat,   "Painitin ang mantika", "Heat the oil", "mantika"),
                S(Action.Brown,  "Iprito hanggang golden", "Fry until golden", "itlog"),
            },
            ["caldereta"] = new[]
            {
                S(Action.Add,    "Ilagay ang bawang at sibuyas", "Add the garlic and onion", "bawang|sibuyas"),
                S(Action.Add,    "Ilagay ang baka", "Add the beef", "baka"),
                S(Action.Brown,  "Pasingawin ang baka", "Brown the beef", "baka", 0.55f, 0.85f),
                S(Action.Pour,   "Ibuhos ang tomato sauce", "Pour in the tomato sauce", "tomato_sauce"),
                S(Action.Boil,   "Palambutin ang baka sa mahinang apoy", "Simmer the beef on a low flame", "baka", Low, LowHi),
                S(Action.Add,    "Idagdag ang patatas at karot", "Add the potato and carrot", "patatas_karot"),
                S(Action.Boil,   "Palaputin ang sarsa", "Let the sauce thicken", "patatas_karot", Low, LowHi),
            },
            ["pancit"] = new[]
            {
                S(Action.Heat,   "Painitin ang mantika", "Heat the oil", "mantika"),
                S(Action.Add,    "Ilagay ang bawang at sibuyas", "Add the garlic and onion", "bawang|sibuyas"),
                S(Action.Brown,  "Igisa hanggang bumango", "Saute until fragrant", "bawang", 0.5f, 0.78f),
                S(Action.Pour,   "Ibuhos ang toyo", "Pour in the soy sauce", "toyo"),
                S(Action.Add,    "Ilagay ang pancit", "Add the noodles", "pancit"),
                S(Action.Fry,    "I-toss ang pancit", "Toss the noodles", "pancit"),
            },
            ["lechonkawali"] = new[]
            {
                S(Action.Pour,   "Lagyan ng tubig ang kaldero", "Fill the pot with water", "tubig"),
                S(Action.Add,    "Ilagay ang liempo at bawang", "Add the pork belly and garlic", "liempo|bawang"),
                S(Action.Boil,   "Pakuluan hanggang lumambot ang liempo", "Boil until the pork belly is tender", "liempo"),
                S(Action.Heat,   "Painitin ang maraming mantika", "Heat plenty of oil", "mantika", 0.78f, 1f),
                S(Action.Add,    "Ilubog ang liempo sa mantika (ingat sa talsik!)", "Lower the pork into the oil (watch the splatter!)", "liempo"),
                S(Action.Brown,  "Iprito hanggang lumutong at mag-golden", "Deep-fry until crispy and golden", "liempo", 0.62f, 0.82f),
                S(Action.Chop,   "Hiwain nang pa-cube", "Chop into cubes", "liempo"),
                S(Action.Add,    "Ihanda ang sarsa", "Set out the sauce", "lechon_sauce"),
            },
            ["karekare"] = new[]
            {
                S(Action.Pour,   "Lagyan ng tubig ang kaldero", "Fill the pot with water", "tubig"),
                S(Action.Add,    "Ilagay ang buntot ng baka", "Add the oxtail", "buntot"),
                S(Action.Boil,   "Palambutin ang buntot sa mahinang apoy", "Simmer the oxtail on a low flame until tender", "buntot", Low, LowHi),
                S(Action.Add,    "Ilagay ang sibuyas", "Add the onion", "sibuyas"),
                S(Action.Pour,   "Ibuhos ang peanut butter", "Pour in the peanut butter", "mani"),
                S(Action.Stir,   "Haluin hanggang lumapot", "Stir until it thickens", "mani"),
                S(Action.Add,    "Ilagay ang gulay", "Add the vegetables", "gulay_karekare"),
                S(Action.Add,    "Ihanda ang bagoong sa gilid", "Put the shrimp paste on the side", "bagoong"),
            },
            ["bananacue"] = new[]
            {
                S(Action.Heat,   "Painitin ang mantika", "Heat the oil", "mantika"),
                S(Action.Add,    "Ilagay ang saba", "Add the saba", "saba"),
                S(Action.Brown,  "Iprito hanggang mag-golden ang saba", "Fry the saba until golden", "saba"),
                S(Action.Sprinkle, "Ibudbod ang asukal sa mantika", "Sprinkle the sugar into the oil", "asukal"),
                S(Action.Brown,  "Paikutin hanggang ma-caramelize", "Roll them until caramelized", "saba", 0.62f, 0.84f),
                S(Action.Skewer, "Ituhog sa stick", "Skewer on sticks", "saba"),
            },
            ["turon"] = new[]
            {
                S(Action.Add,    "Ilagay ang saba sa wrapper", "Put the saba on the wrapper", "saba"),
                S(Action.Sprinkle, "Budburan ng asukal", "Sprinkle with sugar", "asukal"),
                S(Action.Wrap,   "Ibalot nang mahigpit", "Roll it up tight", "lumpia_wrapper"),
                S(Action.Heat,   "Painitin ang mantika", "Heat the oil", "mantika"),
                S(Action.Add,    "Ilagay ang turon sa mantika", "Put the turon in the oil", "saba"),
                S(Action.Sprinkle, "Ibudbod ang asukal sa mantika", "Sprinkle sugar into the oil", "asukal"),
                S(Action.Brown,  "Iprito hanggang mag-caramelize", "Fry until caramelized", "lumpia_wrapper", 0.62f, 0.84f),
            },
        };

        /// <summary>This dish's steps: the real flow if there is one, else its short list (new dishes).</summary>
        static List<CookStep> FlowFor(RecipeDef r)
        {
            if (Flows.TryGetValue(r.id, out var flow)) return new List<CookStep>(flow);
            return ShortFlow(r);
        }

        /// <summary>How many steps this dish takes (tests).</summary>
        public static int FlowLength(RecipeDef r) => FlowFor(r).Count;

        /// <summary>The 3-step version from GameData (used by the Day 1 guide).</summary>
        static List<CookStep> ShortFlow(RecipeDef r)
        {
            var list = new List<CookStep>();
            var fil = r.steps ?? new string[0];
            for (int i = 0; i < fil.Length; i++)
            {
                string en = r.stepsEn != null && i < r.stepsEn.Length ? r.stepsEn[i] : fil[i];
                list.Add(new CookStep { fil = fil[i], en = en, act = ActionFor(fil[i]) });
            }
            return list;
        }
    }
}
