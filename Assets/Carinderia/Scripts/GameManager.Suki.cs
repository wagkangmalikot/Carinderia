using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Suki requests: each regular always wants one little thing ("Extra sabaw!", "Walang sibuyas"...).
    /// On their first visits they say it out loud; after that they expect you to remember. At the counter a
    /// "Hiling?" button shows over them: tap it and pick their request. Right = a bigger tip (more if you
    /// remembered it without being told) and a happier suki; wrong = they correct you, no bonus.
    /// </summary>
    public partial class GameManager
    {
        public class SukiRequest
        {
            public string id, fil, en;       // what they ask for
            public string sayFil, sayEn;     // how they say it
        }

        public static readonly SukiRequest[] SukiRequestTypes =
        {
            new SukiRequest { id = "sabaw",   fil = "Extra sabaw",        en = "Extra soup",     sayFil = "Extra sabaw ha, {ka}!",             sayEn = "Extra soup please, {ka}!" },
            new SukiRequest { id = "kanin",   fil = "Dagdag kanin",       en = "Extra rice",     sayFil = "Dagdagan mo ng kanin ha!",          sayEn = "A little extra rice, please!" },
            new SukiRequest { id = "sibuyas", fil = "Walang sibuyas",     en = "No onions",      sayFil = "Walang sibuyas po ha, {ka}.",      sayEn = "No onions please, {ka}." },
            new SukiRequest { id = "konti",   fil = "Konting kanin lang", en = "Less rice",      sayFil = "Konting kanin lang po, nagda-diet.", sayEn = "Just a little rice, I'm on a diet." },
            new SukiRequest { id = "sili",    fil = "May sili",           en = "Add chili",      sayFil = "Lagyan mo ng sili, gusto ko maanghang!", sayEn = "Add chili, I like it spicy!" },
        };

        /// <summary>Each regular's one request.</summary>
        static readonly Dictionary<string, string> SukiWants = new Dictionary<string, string>
        {
            { "nena", "sabaw" }, { "tonyo", "kanin" }, { "jun", "sibuyas" }, { "bea", "konti" }, { "joy", "sili" },
        };

        public const int SukiRequestTip = 10, SukiRememberedTip = 25;

        static SukiRequest RequestOf(string regularId)
        {
            if (regularId == null || !SukiWants.TryGetValue(regularId, out string id)) return null;
            foreach (var r in SukiRequestTypes) if (r.id == id) return r;
            return null;
        }

        Customer requestFor;            // the suki whose request you're picking
        readonly List<SukiRequest> requestChoices = new List<SukiRequest>();

        /// <summary>From Customer.DrawLabel at the counter: they say it (early visits) and the "Hiling?" button.</summary>
        public void DrawSukiRequest(Customer c, Vector3 overHead)
        {
            var req = RequestOf(c.RegularId);
            if (req == null || c.RequestAnswered || TutorialActive) return;
            if (!c.RequestTold && RegularVisits(c.RegularId) < 2 && c.State == CustomerState.Waiting)
            {   // first visits: they tell you (later they expect you to remember)
                c.RequestTold = true;
                c.Say(Lang.T(req.sayFil, req.sayEn), 4f);
                return;
            }
            if (requestFor == null && WorldButton(overHead, "heart", Lang.T("Hiling?", "Request?"), UiKit.Pink, 64f))
            {
                requestFor = c;
                requestChoices.Clear();
                requestChoices.AddRange(SukiRequestTypes);
                for (int i = requestChoices.Count - 1; i > 0; i--)   // shuffle
                {
                    int k = Random.Range(0, i + 1);
                    (requestChoices[i], requestChoices[k]) = (requestChoices[k], requestChoices[i]);
                }
                Sfx.Play("tap");
            }
        }

        Rect SukiPanelRect => new Rect(VWNow / 2f - 330f, VirtualHeight - BottomReserved - 210f, 660f, 196f);

        /// <summary>The little "What does she want?" panel (in the HUD, over the counter).</summary>
        void DrawSukiRequestPanel()
        {
            if (requestFor == null) return;
            if (requestFor.State != CustomerState.Waiting && requestFor.State != CustomerState.Paying) { requestFor = null; return; }
            var r = SukiPanelRect;
            GUI.Box(r, GUIContent.none, UiKit.Slice(UiKit.Card, 18f, 20, UiKit.Pink, 3f));
            GUI.Label(new Rect(r.x + 16f, r.y + 8f, r.width - 80f, 32f),
                      Lang.T("Ano ang hiling ni " + requestFor.RegularName + "?", "What does " + requestFor.RegularName + " always ask for?"),
                      UiKit.Label(20, UiKit.Brown, TextAnchor.MiddleLeft, true));
            if (GUI.Button(new Rect(r.xMax - 56f, r.y + 8f, 44f, 40f), "X", UiKit.ButtonH(40f, UiKit.Gray, 18))) { requestFor = null; return; }
            float gap = 8f, bw = (r.width - 32f - gap * 2f) / 3f;
            for (int i = 0; i < requestChoices.Count; i++)
            {
                var br = new Rect(r.x + 16f + (i % 3) * (bw + gap), r.y + 52f + (i / 3) * 66f, bw, 58f);
                if (GUI.Button(br, Lang.T(requestChoices[i].fil, requestChoices[i].en), UiKit.ButtonFor(br, UiKit.Pink, 18)))
                {
                    AnswerSukiRequest(requestFor, requestChoices[i]);
                    requestFor = null;
                    return;
                }
            }
        }

        void AnswerSukiRequest(Customer c, SukiRequest pick)
        {
            var want = RequestOf(c.RegularId);
            c.RequestAnswered = true;
            if (want != null && pick.id == want.id)
            {
                c.RequestRight = true;
                Sfx.Play("unlock");
                c.Say(c.RequestTold ? Lang.T("Ayan! Salamat, {ka}!", "That's it! Thanks, {ka}!")
                                    : Lang.T("Natandaan mo pa! Ikaw talaga, {ka}!", "You remembered! You're the best, {ka}!"), 3f);
            }
            else
            {
                Sfx.Play("wrong");
                c.Say(want != null ? Lang.T("Hindi po... " + want.fil + " ang lagi ko.", "No... I always get " + want.en.ToLowerInvariant() + ".")
                                   : Lang.T("Ha? Wala naman.", "Huh? Nothing, thanks."), 3.5f);
            }
        }

        /// <summary>At payment: the bonus for getting the request right.</summary>
        int SukiRequestBonus(Customer c, ref string message)
        {
            if (!c.RequestRight) return 0;
            int bonus = c.RequestTold ? SukiRequestTip : SukiRememberedTip;
            ChangeReputation(c.RequestTold ? 0.02f : 0.05f);
            message += c.RequestTold ? Lang.T("  (Hiling: +" + GameDatabase.Peso(bonus) + ")", "  (Request: +" + GameDatabase.Peso(bonus) + ")")
                                     : Lang.T("  \"Natandaan mo ang hiling ko!\" +" + GameDatabase.Peso(bonus), "  \"You remembered my request!\" +" + GameDatabase.Peso(bonus));
            return bonus;
        }

        bool TapOnSukiPanel(Vector2 gui) => requestFor != null && SukiPanelRect.Contains(gui);
    }
}
