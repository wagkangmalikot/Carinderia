using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// "Gabay" - the full handbook: everything about running the carinderia, chapter by chapter, with a picture
    /// for each. Open it any time: the "?" button on the top bar, Settings, or the main menu. Filipino first
    /// (the default language), English when the language is set to English.
    /// </summary>
    public partial class GameManager
    {
        class HandbookChapter
        {
            public string pic, titleFil, titleEn, bodyFil, bodyEn;
        }

        int handbookChapter;
        Vector2 handbookScroll, handbookListScroll;
        Modal handbookReturn = Modal.None;
        float handbookPrevScale = 1f;
        public bool HandbookOpen => ActiveModal == Modal.Handbook || menuHandbook;
        bool menuHandbook;   // opened from the main menu (no game modal there)

        static readonly HandbookChapter[] Handbook =
        {
            new HandbookChapter { pic = "ui:menu_logo",
                titleFil = "Ang trabaho mo", titleEn = "Your job",
                bodyFil =
"Ikaw ang may-ari ng isang maliit na carinderia. Ganito ang bawat araw:\n\n" +
"· UMAGA (paghahanda): umorder ng sangkap, magluto ng ulam, magsaing, at gawin ang checklist bago magbukas.\n" +
"· TANGHALIAN (10:30 AM - 3:00 PM): dumarating ang mga customer. Ihain ang order nila, kunin ang bayad, ibigay ang tamang sukli, at panatilihing malinis ang kainan.\n" +
"· MERIENDA (3:00 - 5:00 PM): kapag may merienda ka na (banana cue, turon), may dagdag na benta sa hapon.\n" +
"· PAGSASARA: makikita mo ang kinita, gastos, sahod ng staff at tip. Tinatapon ang tirang ulam (maliban kung may ref).\n" +
"· UPGRADES: gamitin ang kita para lumaki ang tindahan, tapos SUSUNOD NA ARAW.\n\n" +
"Layunin: kumita, gumanda ang reputasyon (bituin sa itaas), at palakihin ang carinderia hanggang maging restaurant.",
                bodyEn =
"You own a small carinderia. Every day goes like this:\n\n" +
"· MORNING (prep): order ingredients, cook ulam, cook rice, and do the checklist before opening.\n" +
"· LUNCH (10:30 AM - 3:00 PM): customers arrive. Serve their orders, take the payment, give the right change, and keep the dining area clean.\n" +
"· MERIENDA (3:00 - 5:00 PM): once you have merienda dishes (banana cue, turon), you sell more in the afternoon.\n" +
"· CLOSING: see what you earned, spent, paid in wages and got in tips. Leftover ulam is thrown out (unless you have a fridge).\n" +
"· UPGRADES: spend your earnings to grow the stall, then NEXT DAY.\n\n" +
"Goal: earn money, raise your reputation (the star at the top), and grow the carinderia into a restaurant." },

            new HandbookChapter { pic = "ui:ing_baboy",
                titleFil = "Pamimili (Umorder)", titleEn = "Buying (Order)",
                bodyFil =
"Tap ang UMORDER (kaliwa sa ibaba sa umaga, kaliwa sa gitna habang bukas).\n\n" +
"· Naka-grupo ang listahan: KANIN, INUMIN AT GAMIT (bigas, softdrinks, gulaman, LPG, supot) - huwag kalimutan ang mga ito! - tapos PANG-TANGHALIAN, PANG-MERIENDA, at PAREHO.\n" +
"· Ang numero sa larawan = ilan ang meron ka na. Pula = wala na.\n" +
"· Iba-iba ang presyo sa palengke ARAW-ARAW: \"mura\" (berde) o \"mahal\" (pula). Bumili nang marami kapag mura.\n" +
"· \"Quick add\": idinadagdag ang kulang para sa isang kaldero ng ulam.\n" +
"· Umaga at tanghali: darating ang rider sa loob ng 15 segundo (P20 delivery). Kapag umorder pagkatapos magsara: libre ang delivery at darating kinaumagahan.\n" +
"· Dumarating ang order bilang KAHON sa BODEGA. Tap ang kahon para itabi (o mag-hire ng taga-bodega).\n" +
"· Ang sariwang sangkap (karne, gulay) ay nasisira magdamag - maliban kung may REF.",
                bodyEn =
"Tap ORDER (bottom left in the morning, middle left while open).\n\n" +
"· The list is grouped: RICE, DRINKS & SUPPLIES (rice, softdrinks, gulaman, LPG, take-out packs) - don't forget these! - then FOR LUNCH, FOR MERIENDA and FOR BOTH.\n" +
"· The number on each picture = how many you have. Red = none left.\n" +
"· Market prices change EVERY DAY: \"low\" (green) or \"high\" (red). Stock up when it's cheap.\n" +
"· \"Quick add\" adds what's missing for one pot of a dish.\n" +
"· Morning and lunch: a rider arrives in 15 seconds (P20 delivery). Order after closing: free delivery, arrives the next morning.\n" +
"· Orders arrive as a BOX in STORAGE. Tap the box to unpack it (or hire a stocker).\n" +
"· Fresh ingredients (meat, vegetables) spoil overnight - unless you have a FRIDGE." },

            new HandbookChapter { pic = "cook:kaldero",
                titleFil = "Pagluluto", titleEn = "Cooking",
                bodyFil =
"Tap ang KUSINA, tapos tap ang isang KALAN na walang laman at pumili ng ulam. Nasa itaas ang mga kaya mong lutuin ngayon.\n\n" +
"· Mini-game: bawat hakbang (hiwain, igisa, haluin, pakuluan...) ay may gumagalaw na karayom. Tap ang TAP! kapag nasa BERDE. Makikita mo rin ang hakbang na ginagawa - ang kutsilyo, kawali, sandok at kaldero.\n" +
"· Unang hakbang: hugasan at hiwain ang sangkap (ang kusinero ang gagawa nito kapag may tagasaing o kusinero ka).\n" +
"· Bituin: walang mintis = 3 bituin, isang mintis = 2, higit pa = 1. Mas maraming bituin = mas masaya ang customer at mas malaki ang tip. Habang nagluluto ka ng parehong ulam, lumalapad ang berde.\n" +
"· Habang nakasalang, ALAGAAN ang kaldero: lalabas ang \"HALUIN!\", \"HINAAN ANG APOY!\" o \"LAGYAN NG SABAW!\" - tap ang kaldero sa loob ng ilang segundo, o bababa ang bituin.\n" +
"· 2 kalan ang sa iyo. Ang dagdag na kalan (upgrade) ay para sa KUSINERO (staff).\n" +
"· Kapag \"Luto na!\", tap ang KALDERO para ilipat sa tray. Pagkalipas ng 15 segundo, MASUSUNOG ito!\n" +
"· GAS: bawat luto ay gumagamit ng LPG (tingnan ang % sa tangke sa kusina). Kapag naubos, ikakabit ang ekstrang tangke. Walang ekstra = hindi makakaluto. Bumili ng \"LPG tank\" sa Order.\n" +
"· Sukat ng ulam (Upgrades): Tipid = +2 serving pero mas maliit na tip; Busog = 1 serving bawas pero mas masaya ang customer.",
                bodyEn =
"Tap KITCHEN, then tap an empty STOVE and pick a dish. What you can cook right now is at the top.\n\n" +
"· Mini-game: each step (chop, saute, stir, simmer...) has a moving needle. Tap TAP! when it's on GREEN. You see the step acted out - the knife, pan, ladle and pot.\n" +
"· The first step is washing and chopping (your cook does it once you hire a rice cook or head cook).\n" +
"· Stars: no misses = 3 stars, one miss = 2, more = 1. More stars = happier customers and bigger tips. Cooking the same dish often widens the green zone.\n" +
"· While it cooks, LOOK AFTER the pot: \"STIR!\", \"LOWER THE FLAME!\" or \"ADD BROTH!\" pops up - tap the pot within a few seconds or the dish loses a star.\n" +
"· Two stoves are yours. The extra stoves (upgrades) belong to the HEAD COOK (staff).\n" +
"· When it says \"Ready!\", tap the POT to move it to the tray. After 15 seconds it BURNS!\n" +
"· GAS: every batch uses LPG (see the % on the tank in the kitchen). When it runs out the spare tank goes on. No spare = no cooking. Buy an \"LPG tank\" in Order.\n" +
"· Portion size (Upgrades): Small = 2 more servings but smaller tips; Big = 1 serving less but happier customers." },

            new HandbookChapter { pic = "ui:ing_bigas",
                titleFil = "Kanin", titleEn = "Rice",
                bodyFil =
"Halos lahat ng customer ay may kanin! Tap ang RICE POT sa kusina para magsaing.\n\n" +
"· Bago magsaing: HUGASAN ang bigas (i-drag ang daliri sa malabong tubig) at LAGYAN NG TUBIG hanggang sa guhit.\n" +
"· 1 kilo ng bigas = 8 tasa ng kanin (P12 bawat tasa).\n" +
"· Matagal magsaing - magsaing ULIT bago maubos. Kapag may kanin pa sa display, ang bagong luto ay nagiging RESERBA sa kaldero at kusang ilalagay kapag naubos ang display.\n" +
"· Lumalamig ang kanin sa display. Ang malamig na kanin ay mas mababa ang bituin. Ang reserba sa kaldero ay mainit pa.\n" +
"· Ang tagasaing (staff) ang magsasaing para sa iyo kapag paubos na.",
                bodyEn =
"Almost every customer wants rice! Tap the RICE POT in the kitchen to cook rice.\n\n" +
"· Before cooking: WASH the rice (drag your finger over the cloudy water) and ADD WATER up to the line.\n" +
"· 1 kilo of rice = 8 cups (P12 a cup).\n" +
"· Rice takes a while - cook MORE before it runs out. If the display still has rice, the new pot becomes a RESERVE that refills the display by itself.\n" +
"· Rice on the display cools down. Cold rice gets fewer stars. The reserve in the pot stays warm.\n" +
"· A rice cook (staff) starts a new pot for you when it's running low." },

            new HandbookChapter { pic = "dish:adobo",
                titleFil = "Pagsisilbi sa counter", titleEn = "Serving at the counter",
                bodyFil =
"Tap ang KAHERA para lumapit sa counter.\n\n" +
"· Ang bilog sa itaas ng customer = ang order niya at ang pasensya (berde -> dilaw -> pula). Kapag naubos ang pasensya, aalis siya.\n" +
"· Para mag-serve: tap ang TRAY (o ang kanin, o ang inumin), tapos tap ang CUSTOMER. Isa-isa ang bawat item.\n" +
"· Maling item = sisimangot siya (\"Hindi po ito ang order ko!\"). Lumalabas sa bilog sa ulo nila ang sinasabi nila.\n" +
"· Mainit ang bagong luto; LUMALAMIG ito sa counter (asul na \"malamig\" ang tag). Malamig na ulam = isang bituin bawas. Magluto ng bago para uminit ang tray. Mas matagal mainit kapag may STEAMER.\n" +
"· Ang SUKI (Aling Nena, Mang Tonyo...) ay nagsasabing \"Yung dati!\" - tandaan ang paborito nila para sa dagdag na tip.\n" +
"· Nasa counter ang lahat ng may laman. Sa merienda, may bumibili pa rin ng ulam at kanin.",
                bodyEn =
"Tap COUNTER to get close to the counter.\n\n" +
"· The bubble above a customer = their order and their patience (green -> yellow -> red). When patience runs out, they leave.\n" +
"· To serve: tap the TRAY (or the rice, or a drink), then tap the CUSTOMER. One item at a time.\n" +
"· Wrong item = they frown (\"I didn't order that!\"). What customers say shows in a speech bubble over their head.\n" +
"· New food is hot; it COOLS on the counter (the tag turns blue \"cold\"). Cold ulam = one star less. Cook a fresh batch to warm the tray. With a STEAMER it stays hot longer.\n" +
"· REGULARS (Aling Nena, Mang Tonyo...) just say \"The usual!\" - remember their favourite for a bigger tip.\n" +
"· Every tray with food stays on the counter. At merienda some customers still buy ulam and rice." },

            new HandbookChapter { pic = "money:100",
                titleFil = "Bayad at sukli", titleEn = "Payment and change",
                bodyFil =
"Kapag kumpleto ang order, pipila ang customer sa KAHERA. Tap ang nasa harap na may \"Bayad\".\n\n" +
"· Makikita ang Total, ang Bayad nila, at ang Sukli. Tap ang mga barya at pera para buuin ang sukli, tapos IBIGAY.\n" +
"· Kulang ang sukli = kailangang ayusin. Sobra = mawawala ang sobra (maliban kung tapat ang customer).\n" +
"· Tamang sukli sa unang subok = mas masaya ang customer at may tip.\n" +
"· LAMAN NG KAHA: ang pera at barya lang na inilagay mo sa umaga, dagdag ang ibinabayad ng customer. Pwedeng maubos ang kahit anong pera o barya - makikita ang natitira (x3) sa bawat isa.\n" +
"· Alanganin ang sukli (hal. P46)? Tap ang \"May P4 po ba kayo?\" - kapag nagbigay, P50 na lang ang isusukli mo. Hindi masuklian ang malaking pera? \"Wala po bang mas maliit?\" o \"Magpabarya sa tindahan\" (maghihintay ang customer). Kulang ng ilang piso at ubos ang barya? \"Kendi na lang\" - pero hindi matutuwa ang customer.\n" +
"· UTANG (pa-lista): minsan ang suki ay hihingi ng \"Pa-lista muna po\". Kapag pumayag ka, babayaran nila sa susunod na punta - kadalasan. Kapag tumanggi ka, medyo malulungkot sila.\n" +
"· Ang KAHERA (staff) ang bahala sa bayad at sukli kapag nag-hire ka.",
                bodyEn =
"When an order is complete, the customer lines up at the CASHIER. Tap the one in front showing \"Pay\".\n\n" +
"· You see the Total, what they Paid, and the Change. Tap coins and bills to make the change, then GIVE.\n" +
"· Short change = you have to fix it. Too much = you lose the extra (unless the customer is honest).\n" +
"· Right change on the first try = a happier customer and a tip.\n" +
"· THE CASH DRAWER: only the bills and coins you put in that morning, plus what customers pay with. Any bill or coin can run out - each shows how many are left (x3).\n" +
"· Awkward change (e.g. P46)? Tap \"Got P4?\" - if they have it, you just give back P50. Can't change a big bill? \"Anything smaller?\" or \"Break a bill next door\" (the customer waits). A few pesos short with no coins? \"Give candy\" - but the customer won't like it.\n" +
"· UTANG (pay later): sometimes a regular asks \"Can you put it on my tab?\" Say yes and they usually pay on their next visit. Say no and they're a little disappointed.\n" +
"· A CASHIER (staff) takes care of payments once you hire one." },

            new HandbookChapter { pic = "cook:basin",
                titleFil = "Kainan, pinggan at kalinisan", titleEn = "Dining, plates and cleaning",
                bodyFil =
"May customer na kakain DITO, may TAKE-OUT.\n\n" +
"· Pagkatapos kumain, may naiiwang PINGGAN at mantsa sa mesa. Tap ang button sa mesa: ligpitin ang pinggan, tapos punasan ang mesa. Walisin din ang kalat sa sahig.\n" +
"· Malinis na kainan = mas malaking tip. Madumi = take-out na lang sila at bababa ang reputasyon.\n" +
"· Ikaw mismo ang naglilinis: PUNASAN ang mesa (i-drag ang basahan sa mantsa) at WALISIN ang kalat (i-drag ang walis).\n" +
"· May bilang ang malinis na PINGGAN. Ang niligpit ay napupunta sa lababo (sa sariling sulok sa likod). Tap ang HUGASAN: kuskusin ang dumi gamit ang espongha, tapos hawakan ang BANLAWAN. Walang malinis na pinggan = take-out na lang ang customer.\n" +
"· TAKE-OUT: gumagamit ng SUPOT (bilhin sa Order). Walang supot = hindi mo sila mapagsisilbihan, at hindi makakapag-pack ng takeout sa phone.\n" +
"· Minsan humihingi ang kumakain ng \"Isa pa!\" (kanin o ulam) - dagdag na benta.\n" +
"· Ang TAGALINIS (staff) ang magliligpit, magpupunas, magwawalis at maghuhugas.",
                bodyEn =
"Some customers eat HERE, some TAKE OUT.\n\n" +
"· After eating they leave a PLATE and a stain on the table. Tap the button over the table: clear the plates, then wipe the table. Sweep any mess on the floor too.\n" +
"· A clean dining area = bigger tips. Dirty = they take it to go and your reputation drops.\n" +
"· You clean by hand: WIPE the table (drag the rag over the stains) and SWEEP the mess (drag the broom).\n" +
"· You have a set number of clean PLATES. Cleared plates go to the sink (its own corner at the back). Tap WASH: scrub the dirt off with the sponge, then hold RINSE. No clean plates = the customer takes it to go.\n" +
"· TAKE-OUT uses a PACK (buy them in Order). No packs = you can't serve take-out customers or pack phone orders, so keep a stock.\n" +
"· Diners sometimes ask for \"One more!\" (rice or ulam) - an extra sale.\n" +
"· A CLEANER (staff) clears, wipes, sweeps and washes for you." },

            new HandbookChapter { pic = "ui:icon_store",
                titleFil = "Pagbubukas at pagsasara", titleEn = "Opening and closing",
                bodyFil =
"· CHECKLIST: bago magbukas (mula ika-2 araw), gawin ang listahan: walisin ang harap, punasan ang counter at mesa, ilabas ang tray at sandok, buksan ang gas, maglagay ng barya sa kaha, at isabit ang \"BUKAS\". Kapag nagluto ka na sa umaga, bukas na ang gas. Ikaw mismo ang gagawa: i-drag ang walis at basahan, ilipat ang tray at sandok, ikutin ang balbula ng gas at sindihan, bilangin ang pera at barya papunta sa kaha, at itaas ang rolling door, isabit at baligtarin ang karatula. Ang staff ang gagawa ng kanilang bahagi.\n" +
"· Tap ang BUKSAN NA! kapag handa na. Mas mabuti kung may luto nang ulam at kanin bago magbukas.\n" +
"· MAGSARA nang maaga: lalabas ang button kapag wala nang customer at wala nang pagkaing ibebenta.\n" +
"· Sa pagsasara: binabayaran ang sahod ng staff at ang hulog sa 5-6. Ang tirang ulam ay tinatapon - maliban kung may REF (malamig ito kinabukasan, kaya magluto para uminit).\n" +
"· Pagkatapos magsara, pwede pang umorder para bukas (libre ang delivery).",
                bodyEn =
"· CHECKLIST: before opening (from day 2), do the list: sweep the front, wipe the counter and tables, set out the trays and ladles, open the gas, put change in the drawer, and hang the \"OPEN\" sign. If you already cooked that morning, the gas is already on. You do each by hand: drag the broom and rag, move the trays and ladles, turn the gas valve and light it, count the change into the drawer, and roll up the door, then hang and flip the sign. Staff do their part.\n" +
"· Tap OPEN THE STALL! when you're ready. It's best to have ulam and rice cooked before you open.\n" +
"· CLOSE early: the button appears when there are no customers left and no food left to sell.\n" +
"· At closing: staff wages and the 5-6 payment are paid. Leftover ulam is thrown out - unless you have a FRIDGE (it's cold the next day, so cook to warm it).\n" +
"· After closing you can still order for tomorrow (free delivery)." },

            new HandbookChapter { pic = "ui:icon_coin",
                titleFil = "Pera at utang", titleEn = "Money and loans",
                bodyFil =
"· Kita = bayad ng customer + tip. Gastos = sangkap, delivery, gas, sahod, at upgrades.\n" +
"· Kapag naubusan ka ng pera, darating si MANG KANOR (5-6): pautang na babayaran nang 20% na mas malaki, hinuhulugan tuwing pagsasara simula KINABUKASAN. Kapag kulang ang hulog, may multa.\n" +
"· Isang utang lang sa 5-6 bawat beses. Bayaran muna bago umutang ulit.\n" +
"· Kapag talagang wala ka nang pera para magluto, tutulong ang suki mong tindera para makapagsimula ulit.\n" +
"· Araw ng SWELDO (bawat ika-15 araw): mas maraming customer at mas malaki ang tip. PISTA (bawat ika-7 araw): pinakamaraming customer, karamihan kakain dito. Magluto nang marami!",
                bodyEn =
"· Income = customer payments + tips. Costs = ingredients, delivery, gas, wages and upgrades.\n" +
"· When you run out of money, MANG KANOR (5-6) arrives: a loan you pay back 20% bigger, in daily payments at closing starting the NEXT day. A short payment adds a late fee.\n" +
"· Only one 5-6 loan at a time. Pay it off before borrowing again.\n" +
"· If you truly can't afford to cook, your suki vendor helps you start again.\n" +
"· PAYDAY (every 15th day): more customers and bigger tips. FIESTA (every 7th day): the most customers, most of them dining in. Cook plenty!" },

            new HandbookChapter { pic = "ui:icon_staff",
                titleFil = "Staff", titleEn = "Staff",
                bodyFil =
"Sa simula, ikaw ang gagawa ng lahat. Habang lumalaki ang tindahan, mag-hire ng staff para ikaw ay MAG-MANAGE na lang. May bayad sa pag-hire at sahod araw-araw.\n\n" +
"· INTERVIEW: sa Staff, tap ang \"Mag-interview\". Tatlong aplikante ang darating. Tanungin sila (bakit gusto nila ang trabaho = SIPAG; may karanasan ba = BILIS), at subukang tumawad sa sahod. Pumili ng isa at i-hire.\n" +
"· TANGGALIN: kapag madalas tamad ang staff (\"Nahuling tamad\"), pwede mo siyang tanggalin sa Staff - bibigyan siya ng huling sahod. Tapos mag-interview ulit.\n" +
"· TAGALINIS: pinggan, mesa, kalat, at paghuhugas.\n" +
"· TAGA-BODEGA: nagtatabi ng mga kahon ng delivery.\n" +
"· TAGASAING: laging may kanin; siya rin ang naghihiwa ng sangkap.\n" +
"· TAGA-HAIN: naghahain sa counter (kailangan: barangay permit at 80 na customer).\n" +
"· KAHERA: bayad at sukli, at naniningil ng utang (kailangan: business permit at 150 na customer).\n" +
"· KUSINERO: nagluluto ng ulam na paubos na, at naglilipat ng lutong kaldero sa tray (kailangan: renobasyon at sanitary permit).\n" +
"· WEYTER: sa restaurant - kumukuha ng order at naghahain sa mesa.\n" +
"· Minsan TAMAD ang staff (nagse-cellphone, natutulog). Tap sila (\"Gisingin!\") para bumalik sa trabaho.\n" +
"· Pwede mong ayusin ang itsura nila (damit, buhok, mata) sa \"Ayusin ang itsura ng staff\".",
                bodyEn =
"At first you do everything yourself. As the stall grows, hire staff so you only MANAGE. Each costs a hiring fee and a daily wage.\n\n" +
"· INTERVIEW: in Staff, tap \"Interview\". Three applicants come in. Ask them questions (why they want the job = HARDWORK; experience = SPEED), and try to haggle the pay. Pick one and hire them.\n" +
"· FIRE: if someone slacks off a lot (\"Caught slacking\"), you can fire them in Staff - they get their last day's pay. Then interview again.\n" +
"· CLEANER: plates, tables, spills and washing up.\n" +
"· STOCKER: unpacks the delivery boxes.\n" +
"· RICE COOK: keeps the rice going; also chops the ingredients.\n" +
"· SERVER: serves at the counter (needs: barangay permit and 80 customers served).\n" +
"· CASHIER: payment and change, and collects utang (needs: business permit and 150 customers).\n" +
"· HEAD COOK: cooks ulam that's running low and moves finished pots to the trays (needs: renovation and sanitary permit).\n" +
"· WAITER: in the restaurant - takes orders and serves the tables.\n" +
"· Sometimes staff SLACK OFF (on their phone, dozing). Tap them (\"Wake up!\") to get them back to work.\n" +
"· You can change how they look (clothes, hair, eyes) in \"Edit staff looks\"." },

            new HandbookChapter { pic = "ui:icon_clock",
                titleFil = "Buhay sa karinderya", titleEn = "Carinderia life",
                bodyFil =
"Parang totoong negosyo ang bawat araw:\n\n" +
"· KALENDARYO: Hunyo 1 (pasukan) ang unang araw. May Undas, Simbang Gabi, Pasko at Bagong Taon - iba-iba ang dami ng customer. Sweldo tuwing ika-15 at ika-30.\n" +
"· PANAHON: kapag umuulan, mas kaunti ang customer. May BROWNOUT minsan - walang electric fan, kaya mainipin ang customer.\n" +
"· BAYARIN: tuwing ika-7 araw, upa + kuryente + tubig (at barangay fee tuwing ika-30). Kapag hindi nabayaran, puputulin ang kuryente hanggang mabayaran.\n" +
"· PANIS: ang ulam na matagal nang nakalabas ay napapanis (lalo na ang sabaw at gulay). Tap ang \"Amuyin?\" sa tray; kapag panis, \"Itapon\". Ang customer na nakakain ng panis ay sasakit ang tiyan - bababa ang reputasyon. Huwag ihalo ang luma sa bago! Para hindi mapanis: i-tap ang \"Initin\" sa tray (kaunting gas), o magkaroon ng REF.\n" +
"· INSPEKSYON: minsan may darating na inspektor ng barangay. May ilang segundo ka para maglinis. Pasado = +reputasyon; bagsak = multa.\n" +
"· STAFF: humihingi sila ng dagdag sahod (sa Staff screen), nagkakasakit (absent - ikaw muna ang gagawa, o sasaluhin ng Manager na gigising din sa tamad), at may birthday (ibili ng pancit!). Kapag dalawang beses mong tinanggihan ang dagdag sahod, magre-resign sila.\n" +
"· SUKI: may sariling kuwento ang bawat suki - umuusad habang bumabalik sila. Nakikipagkwentuhan din ang ibang customer.\n" +
"· TAWAD: may customer na hihingi ng kaunting bawas o libreng kanin. Payag = mas masaya; hindi = medyo malulungkot.\n" +
"· GCASH: may magbabayad sa QR. Tap \"Tingnan muna sa app\" bago sila paalisin - minsan peke ang screenshot!\n" +
"· TAKEOUT: may tatawag para sa malaking order (hal. 12 adobo + kanin). I-pack isa-isa: i-drag ang ulam, tapos ang kanin, sa lalagyan. Kumpleto bago ang oras ng pick-up = buong bayad + tip.\n" +
"· PALENGKE: sa Order, tap ang \"Tumawad\" isang beses kada araw - minsan may 10% bawas. Minsan may bulok sa delivery.\n" +
"· CELLPHONE (button sa itaas, katabi ng ?): Order, Kuwaderno, Listahan, Balita, Reviews, Presyo, Recipe Lab, Catering at Backup.\n" +
"· KUWADERNO: benta, gastos, sahod, bayarin at kita ng bawat araw, ang susunod na bayarin, at ang IPON para sa pamilya (tuition, balikbayan box, Noche Buena...).\n" +
"· BALITA SA UMAGA: isang ulat tuwing umaga - panahon, okasyon, staff, catering at iba pa.\n" +
"· REVIEWS: nagre-review ang mga customer. Mataas na average = mas maraming customer (at baka ma-feature ka ng vlogger!); mababa = mas kaunti.\n" +
"· KAKUMPITENSYA: mula Araw 15, may karinderya sa tapat. Galingan (4+ na review) o mag-mura para hindi maagawan ng customer.\n" +
"· PRESYO: ikaw ang magtatakda ng presyo ng ulam. Mura = mas maraming bibili; mahal = mas kaunti.\n" +
"· RECIPE LAB: subukan ang isang sangkap sa ulam. Kapag tama, magiging SPECIALTY mo ito (+P10, mas masarap).\n" +
"· CATERING: kasal, binyag, birthday o lamay - tanggapin sa cellphone (may paunang bayad), tapos ipadala ang lahat sa araw mismo bago magsara.\n" +
"· PAMILYA: may baon sina Miko at Ella tuwing may pasok; tumutulong sila maghugas tuwing Sabado at Linggo.\n" +
"· SENIOR/PWD: 20% discount - tap ang \"Senior/PWD: -20%\" sa kahera. Kapag nakalimutan, magrereklamo sila.\n" +
"· RESTAURANT: kapag tapos kumain ang nasa mesa, hihingi sila ng \"Bill out\". Tap ang button, tingnan ang resibo (may 10% service charge) at iabot - ang weyter ang gagawa nito kapag may weyter ka. Nasa kaliwang itaas ang mga order ticket ng bawat mesa. May mga reserbasyon (asikasuhin ang buong grupo para sa dagdag na tip), at minsan may food critic na palihim na kumakain. Sa cellphone > Restaurant, piliin kung hahatiin ang service charge sa staff. Mabibili ang aircon sa Upgrades.\n" +
"· BITUIN NG TINDAHAN: mababa sa 2 = Matumal (kaunting customer, kalahating tip), 2-3.4 = Sakto, 3.5-4.4 = Patok (+25% tip), 4.5+ = Sikat (+50% tip). Mas mataas, mas maraming customer.\n" +
"· HAPUNAN: sa Upgrades, \"Bukas hanggang gabi\" - may hapunan pagkatapos ng merienda hanggang 8 PM. Puwedeng i-tap ang Tapusin habang hapunan.\n" +
"· BACKUP: sa cellphone, kopyahin ang backup code at itabi; i-load ito sa ibang device.",
                bodyEn =
"Every day is like a real business:\n\n" +
"· CALENDAR: day 1 is June 1 (school opening). Undas, Simbang Gabi, Christmas and New Year change the crowd. Payday is on the 15th and 30th.\n" +
"· WEATHER: rainy days bring fewer customers. Sometimes there's a BROWNOUT - no electric fans, so customers get impatient.\n" +
"· BILLS: every 7th day, rent + power + water (and the barangay fee every 30th). Unpaid = the power is cut until you pay.\n" +
"· SPOILAGE: ulam left out too long goes sour (soups and vegetables first). Tap \"Sniff it?\" on the tray; if it's sour, \"Throw out\". A customer who eats spoiled food gets sick - your reputation drops. Don't mix old food with new! To stop it spoiling: tap \"Reheat\" on the tray (a little gas), or get a FRIDGE.\n" +
"· INSPECTION: a barangay inspector drops by now and then. You get a few seconds to clean. Pass = +reputation; fail = a fine.\n" +
"· STAFF: they ask for raises (in the Staff screen), get sick (absent - you do their job, or your Manager covers and also wakes slackers), and have birthdays (buy them pancit!). Say no to a raise twice and they quit.\n" +
"· SUKI: each regular has their own story that moves along as they keep coming. Other customers make small talk too.\n" +
"· HAGGLING: some customers ask for a little off or free rice. Yes = happier; no = a little disappointed.\n" +
"· GCASH: some pay by QR. Tap \"Check my app first\" before letting them go - sometimes the screenshot is fake!\n" +
"· TAKEOUT: someone calls with a big order (e.g. 12 adobo + rice). Pack them one by one: drag the ulam, then the rice, into the box. Done before pick-up = full pay + a tip.\n" +
"· MARKET: in Order, tap \"Haggle\" once a day - sometimes you get 10% off. Sometimes a pack in the delivery is bad.\n" +
"· PHONE (the button at the top, next to ?): Order, Kuwaderno, Tab list, News, Reviews, Prices, Recipe Lab, Catering and Backup.\n" +
"· KUWADERNO: each day's sales, spending, wages, bills and profit, the next bills, and SAVINGS for the family (school fees, a balikbayan box, Noche Buena...).\n" +
"· MORNING NEWS: one report each morning - weather, occasions, staff, catering and more.\n" +
"· REVIEWS: customers review you. A high average = more customers (and maybe a vlogger feature!); a low one = fewer.\n" +
"· RIVAL: from day 15 there's a carinderia across the street. Be good (4+ reviews) or cheaper so they don't take your customers.\n" +
"· PRICES: you set your dish prices. Cheap = more buyers; pricey = fewer.\n" +
"· RECIPE LAB: try an ingredient in a dish. Get it right and it's your SPECIALTY (+P10, tastier).\n" +
"· CATERING: weddings, baptisms, birthdays, wakes - accept on the phone (with a deposit), then send everything on the day before closing.\n" +
"· FAMILY: Miko and Ella need school allowance on school days; they help wash dishes on weekends.\n" +
"· SENIOR/PWD: 20% off - tap \"Senior/PWD: -20%\" at the cashier. Forget it and they'll complain.\n" +
"· RESTAURANT: when table diners finish they ask for the \"Bill out\". Tap the button, check the receipt (with a 10% service charge) and hand it over - a waiter does this for you. Each table's order ticket hangs at the top-left. Parties make reservations (look after the whole group for a bonus tip), and sometimes a food critic eats in secret. In Phone > Restaurant, choose whether to share the service charge with the staff. Aircon is in Upgrades.\n" +
"· STARS: below 2 = Quiet (fewer customers, half tips), 2-3.4 = Okay, 3.5-4.4 = Popular (+25% tips), 4.5+ = Famous (+50% tips). Bigger levels bring more customers.\n" +
"· DINNER: in Upgrades, \"Open until night\" - a dinner rush after merienda until 8 PM. Tap End day any time during dinner to finish.\n" +
"· BACKUP: on the phone, copy your backup code and keep it; load it on another device." },

            new HandbookChapter { pic = "ui:icon_upgrade",
                titleFil = "Upgrades, permit at paglago", titleEn = "Upgrades, permits and growing",
                bodyFil =
"Sa UPGRADES (pagkatapos magsara o sa umaga):\n\n" +
"· KUSINA: dagdag na kalan, tapos ang dagdag na kusina (may kasamang ref).\n" +
"· GAMIT SA KUSINA: dagdag na pinggan, STEAMER (mainit ang ulam), REF (hindi agad napapanis ang ulam, buo ang tira kinabukasan), malaking LPG.\n" +
"· CUSTOMERS: electric fan (mas matagal maghintay), tarpaulin (mas maraming customer). May dagdag na mesa at 2nd serving spot.\n" +
"· RECIPES: bagong ulam (menudo, pinakbet, tinola, bicol express, tortang talong, caldereta, lechon kawali, kare-kare) at merienda (banana cue, turon).\n" +
"· DISENYO: maglagay ng dekorasyon - bawat 2 = +1 Cozy (mas malaking tip).\n\n" +
"Hindi sapat ang pera para lumaki - kailangan din ng PERMIT at karanasan:\n" +
"· Tab na PERMITS: Barangay -> Business -> DTI, Sanitary (kailangan ng 3 malinis na araw), Fire (kailangan ng fire extinguisher). Ilang araw bago maaprubahan.\n" +
"· Dagdag na kainan/kusina -> RENOBASYON (+20% presyo, Cozy +2) -> RESTAURANT. Bawat isa ay may listahan ng kailangan (permit, bituin, bilang ng customer) at ilang araw na paggawa. Pagiging restaurant = bagong itsura: sahig na kahoy, awning, umiilaw na karatula, mga ilaw sa mesa, mantel at mga larawan.",
                bodyEn =
"In UPGRADES (after closing or in the morning):\n\n" +
"· KITCHEN: more stoves, then the kitchen extension (comes with a fridge).\n" +
"· KITCHEN TOOLS: more plates, a STEAMER (keeps food hot), a FRIDGE (food spoils slower; leftovers and ingredients keep overnight), a big LPG tank.\n" +
"· CUSTOMERS: electric fan (they wait longer), tarp sign (more customers). Plus an extra table and a 2nd serving spot.\n" +
"· RECIPES: new ulam (menudo, pinakbet, tinola, bicol express, tortang talong, caldereta, lechon kawali, kare-kare) and merienda (banana cue, turon).\n" +
"· DECORATE: place decorations - every 2 = +1 Cozy (bigger tips).\n\n" +
"Money alone won't grow the stall - you also need PERMITS and experience:\n" +
"· PERMITS tab: Barangay -> Business -> DTI, Sanitary (needs 3 clean days), Fire (needs a fire extinguisher). Each takes a few days to be approved.\n" +
"· Dining/kitchen extension -> RENOVATION (+20% prices, Cozy +2) -> RESTAURANT. Each has a checklist (permits, stars, customers served) and takes a few days to build. Becoming a restaurant changes the whole look: wood floors, an awning, a lit sign, lamps over the tables, tablecloths and pictures." },

            new HandbookChapter { pic = "ui:icon_table",
                titleFil = "Restaurant", titleEn = "Restaurant",
                bodyFil =
"Kapag restaurant ka na, umuupo muna ang customer sa mesa.\n\n" +
"· Tap ang button sa mesa para KUNIN ANG ORDER, tapos ihain kapag kumpleto na ang pagkain sa tray.\n" +
"· Sa mesa na rin sila nagbabayad.\n" +
"· Mas mahal na ulam (lechon kawali, kare-kare) at mas malaking kita.\n" +
"· Mag-hire ng WEYTER para siya ang kumuha ng order at maghain.",
                bodyEn =
"Once you're a restaurant, customers sit at a table first.\n\n" +
"· Tap the button over the table to TAKE THE ORDER, then serve once the food is on the trays.\n" +
"· They pay at the table too.\n" +
"· Pricier dishes (lechon kawali, kare-kare) and bigger earnings.\n" +
"· Hire a WAITER to take the orders and serve." },

            new HandbookChapter { pic = "ui:icon_heart",
                titleFil = "Galing at alaala", titleEn = "Mastery and memories",
                bodyFil =
"Habang tumatagal, gumagaling ka - at may naiipon kang alaala.\n\n" +
"• GALING SA ULAM: bawat kaldero na ikaw ang nagluto ay bilang. Lv 2 sa 5 luto, Lv 3 sa 15, Lv 4 (Maestro) sa 30. Bawat level: +₱5 sa presyo at mas magandang plating sa tray.\n" +
"• SCRAPBOOK: Cellphone > Scrapbook. Napupuno ito ng litrato habang lumalaki ka - unang customer, unang staff, renobasyon, restaurant...\n" +
"• SUKI: sa malaking araw nila, may kasama silang bisita (apo, tropa, fiancee, nanay). Pakainin ang buong grupo para sa dagdag na tip.\n" +
"• JEEP RUSH: minsan humihinto ang jeep at sabay-sabay na pumipila ang 4-6 na pasahero. Bilisan!\n" +
"• Kapag umuulan, karamihan ay take-out.\n" +
"• MADALING LARO (Settings): mas mapasensya ang customer, walang pa-lista, at may \"Sakto na sukli\" na button.\n" +
"• TIPID BATERYA (Settings): mas mabagal ang animation para tumagal ang baterya.",
                bodyEn =
"The longer you run the stall, the better you get - and the more memories you collect.\n\n" +
"• DISH MASTERY: every pot you cook yourself counts. Lv 2 at 5 pots, Lv 3 at 15, Lv 4 (Master) at 30. Each level: +₱5 on the price and nicer plating on the tray.\n" +
"• SCRAPBOOK: Phone > Scrapbook. It fills with photos as you grow - first customer, first staff, the renovation, the restaurant...\n" +
"• SUKI: on their big day they bring someone (grandson, crew, fiancee, mom). Feed the whole group for a thank-you tip.\n" +
"• JEEPNEY RUSH: now and then a jeepney stops and 4-6 passengers line up at once. Be quick!\n" +
"• When it rains, most people take their food to go.\n" +
"• EASY MODE (Settings): more patient customers, no pay-later, and an \"Exact change\" button.\n" +
"• BATTERY SAVER (Settings): smoother on the battery, a little less smooth on screen." },

            new HandbookChapter { pic = "ui:icon_star",
                titleFil = "Mga tip", titleEn = "Tips",
                bodyFil =
"· REPUTASYON (bituin sa itaas): tumataas kapag masaya ang customer at malinis ang tindahan; bumababa kapag naghintay sila nang matagal, malamig o sunog ang pagkain, o madumi.\n" +
"· May LAYUNIN araw-araw (makikita sa itaas) - tapusin para sa premyo.\n" +
"· Magluto at magsaing BAGO magbukas. Tingnan lagi ang kanin, inumin, gas, supot at pinggan.\n" +
"· Gamitin ang mga button sa kanan (Kusina, Kainan, Kahera, Bodega) para lumipat. Lumayo para makita ang buong tindahan. I-drag para tumingin sa paligid kapag malapit.\n" +
"· Ang badge sa button = may kailangan doon (luto na, may kalat, may naghihintay, may kahon).\n" +
"· Laki ng text at wika: nasa Settings.",
                bodyEn =
"· REPUTATION (the star at the top): goes up when customers are happy and the stall is clean; goes down when they wait too long, the food is cold or burnt, or it's dirty.\n" +
"· There's a GOAL every day (shown at the top) - finish it for a reward.\n" +
"· Cook ulam and rice BEFORE opening. Keep an eye on rice, drinks, gas, take-out packs and plates.\n" +
"· Use the buttons on the right (Kitchen, Dining, Counter, Storage) to move around. Zoom out to see the whole stall. Drag to look around when zoomed in.\n" +
"· A badge on a button = something needs you there (food ready, a mess, someone waiting, a box).\n" +
"· Text size and language: in Settings." },
        };

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> handbookPics = new System.Collections.Generic.Dictionary<string, Texture2D>();
        static Texture2D HandbookPic(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (handbookPics.TryGetValue(key, out var t)) return t;
            string path = key.StartsWith("ui:") ? "CarinderiaUI/" + key.Substring(3)
                        : key.StartsWith("cook:") ? "CarinderiaUI/cook_" + key.Substring(5)
                        : key.StartsWith("dish:") ? "CarinderiaUI/dish_" + key.Substring(5)
                        : key.StartsWith("money:") ? "CarinderiaUI/money_" + key.Substring(6) : key;
            t = Resources.Load<Texture2D>(path);
            handbookPics[key] = t;
            return t;
        }

        public int HandbookChapterCount => Handbook.Length;
        public void Test_CloseHandbook() => CloseHandbook();

        public void OpenHandbook(int chapter = -1)
        {
            if (chapter >= 0) handbookChapter = Mathf.Clamp(chapter, 0, Handbook.Length - 1);
            handbookScroll = Vector2.zero;
            settingsOpen = false;
            if (InMainMenu) { menuHandbook = true; Sfx.Play("tap"); return; }
            if (ActiveModal != Modal.Handbook) { handbookReturn = ActiveModal; handbookPrevScale = Time.timeScale; }
            ActiveModal = Modal.Handbook;
            Time.timeScale = 0f;   // the game waits while you read
            Sfx.Play("tap");
        }

        void CloseHandbook()
        {
            if (menuHandbook) { menuHandbook = false; return; }
            ActiveModal = handbookReturn == Modal.Handbook ? Modal.None : handbookReturn;
            handbookReturn = Modal.None;
            Time.timeScale = handbookPrevScale > 0f ? handbookPrevScale : 1f;
        }

        void DrawHandbook(float w)
        {
            GUI.Box(new Rect(-2000f, -2000f, 6000f, 6000f), GUIContent.none, UiKit.Slice(new Color(0.24f, 0.16f, 0.1f, 0.6f), 2f, 2));
            float pw = Mathf.Min(1180f, w - 30f);
            var r = new Rect(w / 2f - pw / 2f, 16f, pw, VirtualHeight - 32f);
            if (UiKit.PanelWithHeader(r, Lang.T("Gabay", "Guide"), Lang.T("Lahat ng dapat mong malaman", "Everything you need to know"), UiKit.Orange, "star"))
            { CloseHandbook(); return; }

            // left: chapters
            float lx = r.x + 20f, ly = r.y + 100f, lwid = Mathf.Min(300f, pw * 0.3f), lh = r.yMax - 20f - ly;
            var listArea = new Rect(lx, ly, lwid, lh);
            float listH = Handbook.Length * 58f;
            UiKit.DragScroll(listArea, ref handbookListScroll, listH, "handbook_list");
            handbookListScroll = GUI.BeginScrollView(listArea, handbookListScroll, new Rect(0, 0, lwid - 4f, listH));
            for (int i = 0; i < Handbook.Length; i++)
            {
                bool on = i == handbookChapter;
                var br = new Rect(0, i * 58f, lwid - 8f, 52f);
                string title = (i + 1) + ". " + Lang.T(Handbook[i].titleFil, Handbook[i].titleEn);
                if (GUI.Button(br, GUIContent.none, UiKit.ButtonFor(br, on ? UiKit.Orange : UiKit.Card, 18)) && !on)
                { handbookChapter = i; handbookScroll = Vector2.zero; Sfx.Play("tap"); }
                GUI.Label(new Rect(br.x + 12f, br.y, br.width - 20f, br.height - 4f), title,
                          FitLabel(UiKit.Label(18, on ? Color.white : UiKit.Brown, TextAnchor.MiddleLeft, true), title, br.width - 20f, 13));
            }
            GUI.EndScrollView();

            // right: the chapter
            var ch = Handbook[handbookChapter];
            float px = lx + lwid + 20f, pwid = r.xMax - 20f - px;
            var page = new Rect(px, ly, pwid, lh - 70f);
            GUI.Box(new Rect(page.x - 6f, page.y - 6f, page.width + 12f, page.height + 12f), GUIContent.none, UiKit.Slice(UiKit.Paper, 18f, 18, UiKit.CardEdge, 3f));
            string body = Lang.T(ch.bodyFil, ch.bodyEn);
            var bodyStyle = UiKit.Label(21, UiKit.Brown, TextAnchor.UpperLeft);
            float picS = 130f;
            float textW = pwid - 30f;
            float bodyH = bodyStyle.CalcHeight(new GUIContent(body), textW);
            float contentH = picS + 24f + bodyH + 20f;
            UiKit.DragScroll(page, ref handbookScroll, contentH, "handbook_page");
            handbookScroll = GUI.BeginScrollView(page, handbookScroll, new Rect(0, 0, pwid - 16f, contentH));
            var pic = HandbookPic(ch.pic);
            if (pic != null) GUI.DrawTexture(new Rect(10f, 6f, picS * (ch.pic == "ui:menu_logo" ? 2f : 1f), picS), pic, ScaleMode.ScaleToFit);
            float tx = ch.pic == "ui:menu_logo" ? 10f + picS * 2f + 16f : 10f + picS + 16f;
            GUI.Label(new Rect(tx, 6f, pwid - tx - 20f, picS), Lang.T(ch.titleFil, ch.titleEn), UiKit.Label(34, UiKit.Orange, TextAnchor.MiddleLeft, true));
            GUI.Label(new Rect(14f, picS + 24f, textW, bodyH + 10f), body, bodyStyle);
            GUI.EndScrollView();

            // previous / next
            float by = r.yMax - 76f, bw = 220f;
            bool prev = GUI.enabled;
            GUI.enabled = prev && handbookChapter > 0;
            if (GUI.Button(new Rect(px, by, bw, 58f), Lang.T("Nakaraan", "Previous"), UiKit.ButtonH(58, UiKit.Gray, 22)))
            { handbookChapter--; handbookScroll = Vector2.zero; Sfx.Play("tap"); }
            GUI.enabled = prev && handbookChapter < Handbook.Length - 1;
            if (GUI.Button(new Rect(r.xMax - 20f - bw, by, bw, 58f), Lang.T("Susunod", "Next"), UiKit.ButtonH(58, UiKit.Green, 22)))
            { handbookChapter++; handbookScroll = Vector2.zero; Sfx.Play("tap"); }
            GUI.enabled = prev;
            GUI.Label(new Rect(px + bw, by, pwid - 2f * bw, 58f), (handbookChapter + 1) + " / " + Handbook.Length,
                      UiKit.Label(20, UiKit.Muted, TextAnchor.MiddleCenter, true));
        }
    }
}
