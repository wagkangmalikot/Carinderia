using System.Linq;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Builds the carinderia at runtime, so the scene can be empty.
    /// - If the Blender models are in Resources/CarinderiaModels, it builds with them (BuildWithModels).
    /// - Otherwise it builds the gray box out of primitives (BuildGrayBox).
    /// Camera is south (-Z) looking north: back wall and kitchen at +Z, counter and customers at -Z.
    /// </summary>
    public partial class StallBuilder : MonoBehaviour
    {
        // Layout values the customer spawner reads (set by whichever build runs).
        public bool UsingModels { get; private set; }
        public float CustomerSlotZ { get; private set; } = -4.2f;
        /// <summary>X of the first serving spot. 0 = centred on the counter; the model stall uses a cashier
        /// spot beside the display case so the counter view sees customers' faces with nothing in between.</summary>
        public float CustomerSlotX { get; private set; } = 0f;
        public Vector3 CashierSpot { get; private set; }

        // Camera close-ups (used by CameraRig). Edge Z values decide which half of the stall a tap zooms.
        public Vector3 KitchenFocus { get; private set; }
        public Vector3 LpgTankPos { get; private set; }
        /// <summary>The sangkalan (cutting board) and the lababo (sink), and where a person stands to use them.</summary>
        public Vector3 BoardPos { get; private set; }
        public Vector3 BoardSpot { get; private set; }
        public Vector3 SinkPos { get; private set; }
        public Vector3 SinkSpot { get; private set; }
        public bool HasPrepStations { get; private set; }
        /// <summary>You, shown chopping or washing while you do it by hand.</summary>
        public OwnerActor Owner { get; private set; }
        public Vector3 CounterFocus { get; private set; }
        public float KitchenHalfWidth { get; private set; }
        public float CounterHalfWidth { get; private set; }
        public float KitchenEdgeZ { get; private set; }
        public Vector3 DiningFocus { get; private set; }

        // Bodega (storage room) outside the stall's left wall: deliveries are dropped here.
        public Vector3 StorageFocus { get; private set; }
        public float StorageHalfWidth { get; private set; }
        public float StorageMinX { get; private set; }
        public float StorageMaxX { get; private set; }
        public float StorageMinZ { get; private set; }
        public float StorageMaxZ { get; private set; }
        readonly System.Collections.Generic.List<Vector3> boxSlots = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.HashSet<int> reservedSlots = new System.Collections.Generic.HashSet<int>();
        public float DiningHalfWidth { get; private set; }

        // Dining cleanup: tables to wipe and spills on the floor to sweep.
        public readonly System.Collections.Generic.List<DiningTable> Tables = new System.Collections.Generic.List<DiningTable>();
        readonly System.Collections.Generic.List<GameObject> litter = new System.Collections.Generic.List<GameObject>();
        public float LitterChance = 0.4f;   // chance a finished meal also leaves a spill on the floor
        readonly System.Collections.Generic.List<DeliveryBox> deliveryBoxes = new System.Collections.Generic.List<DeliveryBox>();
        public System.Collections.Generic.IReadOnlyList<DeliveryBox> DeliveryBoxes { get { deliveryBoxes.RemoveAll(b => b == null); return deliveryBoxes; } }
        public int LitterCount { get { litter.RemoveAll(l => l == null); return litter.Count; } }
        public System.Collections.Generic.IReadOnlyList<GameObject> LitterItems { get { litter.RemoveAll(l => l == null); return litter; } }

        /// <summary>Plates to remove + tables to wipe + spills to sweep (for the Dining button badge).</summary>
        public int DiningTasks
        {
            get
            {
                int n = LitterCount;
                foreach (var t in Tables) n += t.DirtyPlates + (t.stained ? 1 : 0);
                return n;
            }
        }
        public float CounterEdgeZ { get; private set; }
        public float StreetZ { get; private set; } = -7f;
        public float SlotSpacing { get; private set; } = 2.4f;
        public float CustomerY { get; private set; } = 0.9f; // capsule pivot is its center; models pivot at the feet

        // Dine-in seats (model layout only; the gray box has none, so customers just leave).
        public readonly System.Collections.Generic.List<Seat> Seats = new System.Collections.Generic.List<Seat>();
        float laneZ = -1.75f;   // walking lane inside the stall, between counter and tables
        float gapX = 3.25f;     // gap between the counter end and the stall post
        float floorY = 0.12f;
        public float FloorY => floorY;

        Transform root;
        GameObject fan, sign;
        float traySpacing = 1.15f;
        float counterMaxHalfWidth = 2.1f;   // trays + rice bowl must fit on the counter
        public RiceCounter RiceCounter { get; private set; }
        public DrinkStation Drinks { get; private set; }      // softdrinks crate
        public DrinkStation Gulaman { get; private set; }     // sago't gulaman jug (its own spot and label)
        public DrinkStation DrinkFor(string id) => id == GameDatabase.GulamanId ? Gulaman : Drinks;
        readonly System.Collections.Generic.List<DishTray> trayOrder = new System.Collections.Generic.List<DishTray>();
        readonly System.Collections.Generic.List<GameObject> thirdBurnerObjects = new System.Collections.Generic.List<GameObject>();

        static readonly Color Wood = new Color(0.55f, 0.38f, 0.22f);
        static readonly Color Concrete = new Color(0.62f, 0.62f, 0.6f);
        static readonly Color Street = new Color(0.4f, 0.42f, 0.47f);    // asphalt
        static readonly Color Wall = new Color(0.9f, 0.85f, 0.7f);
        static readonly Color Steel = new Color(0.75f, 0.77f, 0.8f);

        // Kitchen props are scaled up so they are easy to tap on a phone.
        const float K = 2.0f;
        static readonly string[] DishTrayModels = { "Tray_Adobo", "Tray_Sinigang", "Tray_Menudo", "Tray_Pinakbet" };

        public void Build(GameManager gm)
        {
            gm.Trays.Clear();
            gm.Burners.Clear();
            thirdBurnerObjects.Clear();
            ResetRestoKitchen();
            ResetWing();
            Seats.Clear(); extraTableObjects.Clear(); extraSeats.Clear();
            annexShell.Clear(); annexKitchen.Clear(); annexDining.Clear(); annexSeats.Clear(); annexLand.Clear();
            HasAnnexSite = false;
            renovation = null; annexRenovation = null; RenovationShown = false; renoSignText = null; renoBoard = null; signTexts.Clear(); viewShown = null;
            tablecloths.Clear(); RestaurantShown = false;
            Tables.Clear();
            RiceCounter = null;
            Drinks = null;
            Gulaman = null;
            deliveryBoxes.Clear();
            staff.Clear();
            boxSlots.Clear();
            reservedSlots.Clear();
            litter.Clear();
            trayOrder.Clear();

            bool models = ModelLibrary.Has("CarinderiaStall") && ModelLibrary.Has("Kaldero");
            if (models)
            {
                SetupCamera(gm, 5.15f, new Vector3(0f, 10f, -11.78f));
                BuildWithModels(gm);
                KitchenFocus = new Vector3(0.25f, 1.3f, 2.2f); KitchenHalfWidth = 4.6f; KitchenEdgeZ = 1.2f;   // wide enough that the stoves clear the side buttons
                CounterFocus = new Vector3(0.85f, 1.2f, -3.6f);  CounterHalfWidth = 4.3f; CounterEdgeZ = -2.0f;   // focus between trays and cashier
                DiningFocus = new Vector3(0f, 0.6f, -0.35f);  DiningHalfWidth = 3.1f;
                BuildStorageRoom(-6.6f, -4.0f, -1.4f, 2.6f, floorY);
            }
            else
            {
                SetupCamera(gm, 6.2f, new Vector3(0f, 10f, -13f));
                BuildGrayBox(gm);
                KitchenFocus = new Vector3(0.4f, 1.2f, 1.8f); KitchenHalfWidth = 5.6f; KitchenEdgeZ = 1.0f;
                CounterFocus = new Vector3(0f, 1.2f, -3.4f);  CounterHalfWidth = 5.8f; CounterEdgeZ = -1.8f;
                DiningFocus = new Vector3(0f, 0.5f, -0.2f);   DiningHalfWidth = 5.5f;
                BuildStorageRoom(-9.2f, -6.6f, -1.4f, 2.6f, 0f);
            }
            UsingModels = models;
            Outline.ApplyTo(root);     // ink lines on the pieces built in code (models bring their own)
            if (models)
            {
                var sur = Surroundings.Build(root, floorY);   // the barangay around the stall
                CollectAnnexLand(sur);
                CollectWingLand(sur);
            }
        }

        void SetupCamera(GameManager gm, float orthoSize, Vector3 pos)
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = orthoSize;
            cam.transform.position = pos;
            OverviewSize = orthoSize; OverviewPos = pos;
            cam.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.5f, 0.76f, 0.97f);   // clear blue sky
            gm.Cam = cam;

            // Cozy lighting: warm sun, soft light shadows, bright ambient so nothing goes dark.
            var light = FindFirstObjectByType<Light>();
            if (light == null)
            {
                var lightGo = new GameObject("Sun");
                light = lightGo.AddComponent<Light>();
                light.type = LightType.Directional;
                lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }
            light.color = new Color(1f, 0.96f, 0.9f);
            light.intensity = 0.9f;
            light.shadows = Performance.Web ? LightShadows.Hard : LightShadows.Soft;   // soft shadows are slow in browsers
            light.shadowStrength = 0.45f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.54f, 0.52f, 0.5f);
        }

        // =====================================================================
        // Blender models
        // =====================================================================
        void BuildWithModels(GameManager gm)
        {
            // Compact layout so the camera can zoom in: kitchen at z 2.2, counter at z -2.6, customers at z -3.9.
            // Kitchen props are scaled up (K) so they are big enough to tap on a phone.
            root = new GameObject("Carinderia").transform;
            const float floor = 0.12f;
            const float trayK = 2.2f;
            Vector3 kScale = Vector3.one * K;

            // Cashier spot: right of the display case (inside the front-right corner). Customers line up in front
            // of it, so in the counter view there is no glass case between the camera and their faces.
            CustomerSlotX = 3.3f;
            CustomerSlotZ = -4.4f;
            CashierSpot = new Vector3(CustomerSlotX, floor, -3.35f);
            StreetZ = -6f;
            SlotSpacing = 1.1f;      // 2nd serving spot (upgrade) right beside the cashier
            CustomerY = 0f;
            traySpacing = 1.15f;

            // Street/ground
            // Grass everywhere, a warm packed-earth lot for the stall, asphalt street with painted lines,
            // and terracotta pavers where the customers line up.
            Box("Ground", new Vector3(0f, -0.05f, -2f), new Vector3(40f, 0.1f, 30f), new Color(0.55f, 0.74f, 0.42f));
            Box("Stall lot", new Vector3(0f, -0.045f, 0.6f), new Vector3(15f, 0.1f, 9.8f), new Color(0.86f, 0.74f, 0.58f));
            Box("Street", new Vector3(0f, -0.04f, -6.0f), new Vector3(40f, 0.1f, 3.4f), Street);
            for (float lx = -19f; lx < 20f; lx += 2.4f)                                                         // centre dashes
                Box("Lane dash (ink)", new Vector3(lx, 0.012f, -6.4f), new Vector3(1.2f, 0.01f, 0.1f), new Color(0.98f, 0.82f, 0.25f));
            Box("Edge line (ink)", new Vector3(0f, 0.012f, -7.5f), new Vector3(40f, 0.01f, 0.07f), new Color(0.95f, 0.95f, 0.92f));
            Box("Sidewalk", new Vector3(0f, -0.03f, -4.75f), new Vector3(40f, 0.1f, 0.95f), new Color(0.86f, 0.62f, 0.5f));
            for (float px = -19.5f; px < 20f; px += 0.9f)                                                       // paver joints
                Box("Paver joint (ink)", new Vector3(px, 0.022f, -4.75f), new Vector3(0.03f, 0.005f, 0.95f), new Color(0.74f, 0.5f, 0.4f));
            Box("Curb", new Vector3(0f, 0.0f, -5.25f), new Vector3(40f, 0.1f, 0.08f), new Color(0.92f, 0.9f, 0.84f));

            // Stall shell (roof hidden so the camera sees inside)
            var stall = ModelLibrary.Spawn("CarinderiaStall", root, Vector3.zero, 180f, Vector3.one);
            var roof = ModelLibrary.FindDeep(stall.transform, "Roof");
            if (roof != null) roof.gameObject.SetActive(false);
            var signT = ModelLibrary.FindDeep(stall.transform, "TarpSign");
            sign = signT != null ? signT.gameObject : null;

            // Counter + ulam trays
            displayCounterModel = ModelLibrary.Spawn("DisplayCounter", root, new Vector3(0f, floor, -2.6f), 180f, new Vector3(1.75f, 1f, 1.6f));
            BuildCashier(CashierSpot);
            int n = GameDatabase.Recipes.Count;
            for (int i = 0; i < n; i++)
            {
                var recipe = GameDatabase.Recipes[i];
                var trayRoot = new GameObject("Tray " + recipe.name);
                trayRoot.transform.SetParent(root, false);
                trayRoot.transform.localPosition = new Vector3((i - (n - 1) / 2f) * 1.15f, floor + 0.94f, -2.57f);
                var empty = ModelLibrary.Spawn("Tray", trayRoot.transform, Vector3.zero, 180f, Vector3.one * trayK);
                GameObject full;
                if (recipe.merienda) full = BuildSnackTray(trayRoot.transform, recipe);   // turon / banana cue, made in code
                else if (recipe.premium) full = BuildPremiumTray(trayRoot.transform, recipe, trayK);   // lechon kawali / kare-kare
                else if (recipe.id == "tinola" || recipe.id == "bicolexpress" || recipe.id == "caldereta" || recipe.id == "tortangtalong") full = BuildStewTray(trayRoot.transform, recipe, trayK);
                else
                {
                    string foodModel = i < DishTrayModels.Length ? DishTrayModels[i] : "Tray_Adobo";
                    full = ModelLibrary.Spawn(foodModel, trayRoot.transform, Vector3.zero, 180f, Vector3.one * trayK) ?? empty;
                }
                ModelLibrary.AddBoundsCollider(trayRoot, 1.1f);
                var tray = trayRoot.AddComponent<DishTray>();
                tray.labelHeight = i % 2 == 0 ? 0.35f : 1.3f; // staggered so labels don't overlap
                tray.labelWidth = 118f;
                tray.Init(recipe, full.transform, full != empty ? empty : null, false);
                gm.Trays[recipe.id] = tray;
                trayOrder.Add(tray);
            }

            // Rice on the counter (serves from the kitchen rice pot's cups)
            {
                var riceGo = new GameObject("Rice on counter");
                riceGo.transform.SetParent(root, false);
                riceGo.transform.localPosition = new Vector3(0f, floor + 0.94f, -2.57f);
                var basin = ModelLibrary.Spawn("Tray", riceGo.transform, Vector3.zero, 180f, Vector3.one * trayK);
                var mound = Cylinder("Kanin", riceGo.transform, new Vector3(0f, 0.09f, 0f), new Vector3(0.62f, 0.07f, 0.42f), new Color(0.98f, 0.98f, 0.94f));
                Destroy(mound.GetComponent<Collider>());
                if (basin == null) Cylinder("Basin", riceGo.transform, Vector3.zero, new Vector3(0.8f, 0.05f, 0.55f), Steel);
                ModelLibrary.AddBoundsCollider(riceGo, 1.1f);
                RiceCounter = riceGo.AddComponent<RiceCounter>();
                RiceCounter.Init(mound);
            }
            BuildDrinkStation(new Vector3(0f, floor + 0.94f, -2.57f), 1f);

            passFill.Clear();
            // The back of the stall, left to right:
            //   HUGASAN (dishwashing corner): the lababo, walled off from the kitchen by a low partition
            //   prep table: the sangkalan, and the head cook's stove (his 2nd pot is the 3rd burner upgrade)
            //   your table: your stove (your one pot) and the rice pot; the LPG tank at the end
            Vector3 tableScale = new Vector3(2f, 1f, 1.6f);
            ModelLibrary.Spawn("WorkTable", root, new Vector3(-1.0f, floor, 2.2f), 180f, tableScale);   // prep + cook's stove
            kitRightTable = ModelLibrary.Spawn("WorkTable", root, new Vector3(1.6f, floor, 2.2f), 180f, tableScale);    // your stove + rice
            float tableTop = floor + 0.8f;
            float potY = tableTop + 0.16f * K;
            kitYourStove = ModelLibrary.Spawn("GasStove", root, new Vector3(1.15f, tableTop, 2.2f), 180f, kScale);      // yours
            var stoveB = ModelLibrary.Spawn("GasStove", root, new Vector3(-0.55f, tableTop, 2.2f), 180f, kScale);   // the cook's
            kitTank = ModelLibrary.Spawn("LPGTank", root, new Vector3(3.5f, floor, 2.4f), 180f, Vector3.one * 1.3f);
            LpgTankPos = root.TransformPoint(new Vector3(3.5f, floor, 2.4f));

            // Prep: the sangkalan at the left end of the prep table
            var board = ModelLibrary.Spawn("CuttingBoard", root, new Vector3(-1.65f, tableTop, 2.15f), 180f, Vector3.one * 1.3f);
            BoardPos = root.TransformPoint(new Vector3(-1.65f, tableTop, 2.15f));
            BoardSpot = root.TransformPoint(new Vector3(-1.65f, floor, 1.55f));
            // Dishwashing corner: the lababo in the back-left corner, a partition between it and the kitchen,
            // and a tiled splash wall so it reads as its own place
            var sink = ModelLibrary.Spawn("Sink", root, new Vector3(-2.95f, floor, 2.35f), 180f, Vector3.one);
            Box("Hugasan partition", new Vector3(-2.3f, floor + 0.65f, 2.3f), new Vector3(0.08f, 1.3f, 1.3f), new Color(0.36f, 0.62f, 0.66f), root);
            Box("Hugasan partition cap", new Vector3(-2.3f, floor + 1.32f, 2.3f), new Vector3(0.14f, 0.05f, 1.36f), new Color(0.95f, 0.85f, 0.55f), root);
            Box("Hugasan floor mat", new Vector3(-2.95f, floor + 0.012f, 1.75f), new Vector3(0.9f, 0.02f, 0.5f), new Color(0.32f, 0.5f, 0.7f), root);
            SinkPos = root.TransformPoint(new Vector3(-2.95f, floor + 0.85f, 2.35f));
            SinkSpot = root.TransformPoint(new Vector3(-2.95f, floor, 1.75f));
            HasPrepStations = board != null && sink != null;
            Owner = OwnerActor.Create(root);

            gm.Burners.Add(MakeModelBurner("Kalan 1", new Vector3(1.65f, potY, 2.24f), 0.65f));   // yours
            gm.Burners.Add(MakeModelBurner("Kalan 2", new Vector3(-0.05f, potY, 2.24f), 0.65f));   // the cook's
            kitB1 = gm.Burners[0].gameObject; kitB2 = gm.Burners[1].gameObject;
            var b3 = MakeModelBurner("Kalan 3", new Vector3(-1.05f, potY, 2.24f), 0.65f);
            gm.Burners.Add(b3);
            thirdBurnerObjects.Add(b3.gameObject);
            kitFloor = floor; kitTableTop = tableTop; kitPotY = potY;

            var riceRoot = new GameObject("Rice pot");
            riceRoot.transform.SetParent(root, false);
            riceRoot.transform.localPosition = new Vector3(2.6f, tableTop, 2.2f);
            var ricePot = ModelLibrary.Spawn("RicePot", riceRoot.transform, Vector3.zero, 180f, kScale);
            var kanin = ModelLibrary.FindDeep(ricePot.transform, "Kanin");
            var lid = ModelLibrary.FindDeep(ricePot.transform, "Lid");
            ModelLibrary.AddBoundsCollider(riceRoot, 1.2f);
            gm.RicePot = riceRoot.AddComponent<RicePot>();
            gm.RicePot.labelHeight = 0.8f;   // zoomed out uses chips, so labels no longer need staggering
            gm.RicePot.Init(kanin != null ? kanin.GetComponent<Renderer>() : null, lid != null ? lid.gameObject : null);
            kitRicePot = riceRoot.gameObject;

            // Dining area: 2 tables x 3 chairs, each chair is a Seat facing its table
            foreach (float tx in new[] { -1.9f, 1.9f })
            {
                Vector3 table = new Vector3(tx, floor, -0.3f);
                ModelLibrary.Spawn("MonoblocTable", root, table, 180f, Vector3.one);
                Tables.Add(new DiningTable { center = table });
                AddSeat(new Vector3(tx - 0.25f, floor, -0.95f), table);
                AddSeat(new Vector3(tx + 0.6f, floor, -1.05f), table);
                AddSeat(new Vector3(tx + 0.25f, floor, 0.35f), table);
            }

            // Extra table (Upgrades): a third table in the middle, hidden and locked until bought
            {
                Vector3 table = new Vector3(0f, floor, -0.3f);
                int before = Seats.Count;
                var t3 = ModelLibrary.Spawn("MonoblocTable", root, table, 180f, Vector3.one);
                if (t3 != null) extraTableObjects.Add(t3);
                Tables.Add(new DiningTable { center = table });
                int objs = root.childCount;
                AddSeat(new Vector3(-0.25f, floor, -0.95f), table);
                AddSeat(new Vector3(0.6f, floor, -1.05f), table);
                AddSeat(new Vector3(0.25f, floor, 0.35f), table);
                for (int i = objs; i < root.childCount; i++) extraTableObjects.Add(root.GetChild(i).gameObject);   // the chairs
                for (int i = before; i < Seats.Count; i++) { Seats[i].locked = true; extraSeats.Add(Seats[i]); }
            }

            // Upgrade props
            fan = ModelLibrary.Spawn("ElectricFan", root, new Vector3(3.4f, floor, 0.9f), 310f, Vector3.one);
            if (fan != null)
            {
                var blades = ModelLibrary.FindDeep(fan.transform, "FanBlades");
                if (blades != null) blades.gameObject.AddComponent<FanSpin>();
            }
            BuildDecor(floor);
            BuildDiningDoor(floor);
            BuildAnnex(gm, floor, tableScale, tableTop, potY);
            BuildWing(floor);   // restaurant: dining hall + function room (StallBuilder.Wing.cs)
            BuildRenovation(floor);
            BuildGate(floor);   // rolling door + SARADO/BUKAS sign (StallBuilder.Gate.cs)
        }

        // ---- Cozy decorations (bought in Upgrades) ----------------------------------------------
        GameObject decorPlants, decorTv, decorLights;
        public bool DecorShown(string id) => id == "plants" ? decorPlants != null && decorPlants.activeSelf
                                           : id == "tv" ? decorTv != null && decorTv.activeSelf
                                           : decorLights != null && decorLights.activeSelf;

        void BuildDecor(float floor)
        {
            decorPlants = new GameObject("Decor plants");
            decorPlants.transform.SetParent(root, false);
            foreach (var z in new[] { -1.7f, 0.25f })   // (clear of the bodega door at z 0.9 .. 1.9)
            {
                var pot = new GameObject("Potted plant").transform;
                pot.SetParent(decorPlants.transform, false);
                pot.localPosition = new Vector3(-3.85f, floor, z);
                if (ModelLibrary.Spawn("Prop_PottedPlant", pot, Vector3.zero, z * 70f, Vector3.one) != null) continue;
                Cylinder("Pot", pot, new Vector3(0f, 0.17f, 0f), new Vector3(0.36f, 0.17f, 0.36f), new Color(0.78f, 0.45f, 0.3f));
                Cylinder("Soil", pot, new Vector3(0f, 0.345f, 0f), new Vector3(0.32f, 0.01f, 0.32f), new Color(0.35f, 0.24f, 0.16f));
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad;
                    var leaf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    leaf.name = "Leaf";
                    Destroy(leaf.GetComponent<Collider>());
                    leaf.transform.SetParent(pot, false);
                    leaf.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.13f, 0.55f + (i % 2) * 0.12f, Mathf.Sin(a) * 0.13f);
                    leaf.transform.localScale = new Vector3(0.2f, 0.34f, 0.2f);
                    leaf.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 25f, 0f, -Mathf.Cos(a) * 25f);
                    leaf.GetComponent<Renderer>().material.color = i % 2 == 0 ? new Color(0.36f, 0.68f, 0.35f) : new Color(0.46f, 0.76f, 0.4f);
                }
            }

            decorTv = new GameObject("Decor TV");
            decorTv.transform.SetParent(root, false);
            decorTv.transform.localPosition = new Vector3(-3.85f, floor, -0.6f);
            decorTv.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);   // screen faces the tables
            var t = decorTv.transform;
            if (ModelLibrary.Spawn("Prop_TV", t, Vector3.zero, 0f, Vector3.one) == null)
            {
            Box("TV stand", new Vector3(0f, 0.38f, 0f), new Vector3(0.8f, 0.76f, 0.45f), new Color(0.58f, 0.38f, 0.24f), t);
            Box("TV", new Vector3(0f, 1.02f, 0f), new Vector3(0.72f, 0.5f, 0.3f), new Color(0.25f, 0.26f, 0.3f), t);
            Box("TV screen", new Vector3(-0.05f, 1.04f, 0.155f), new Vector3(0.5f, 0.38f, 0.02f), new Color(0.55f, 0.8f, 0.9f), t);
            Box("TV knob", new Vector3(0.27f, 1.08f, 0.155f), new Vector3(0.07f, 0.07f, 0.02f), new Color(0.9f, 0.75f, 0.3f), t);
            Box("TV antenna L", new Vector3(-0.08f, 1.42f, 0f), new Vector3(0.02f, 0.36f, 0.02f), new Color(0.8f, 0.8f, 0.82f), t).transform.localRotation = Quaternion.Euler(0f, 0f, 25f);
            Box("TV antenna R", new Vector3(0.08f, 1.42f, 0f), new Vector3(0.02f, 0.36f, 0.02f), new Color(0.8f, 0.8f, 0.82f), t).transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
            }

            decorLights = new GameObject("Decor string lights");
            decorLights.transform.SetParent(root, false);
            Color[] bulbs = { new Color(1f, 0.55f, 0.45f), new Color(1f, 0.85f, 0.4f), new Color(0.55f, 0.85f, 0.6f), new Color(0.55f, 0.75f, 1f) };
            for (int i = 0; i <= 20; i++)
            {
                float x = Mathf.Lerp(-4.1f, 4.1f, i / 20f);
                float sag = Mathf.Abs(Mathf.Sin(i / 20f * Mathf.PI * 3f)) * 0.14f;   // three gentle swoops
                var b = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                b.name = "Bulb";
                Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(decorLights.transform, false);
                b.transform.localPosition = new Vector3(x, 2.62f - sag, -4.22f);
                b.transform.localScale = new Vector3(0.09f, 0.12f, 0.09f);
                ModelLibrary.Swap(b, "Mesh_Bulb");
                b.GetComponent<Renderer>().material.color = bulbs[i % bulbs.Length];
            }

            // Fiesta banderitas: zig-zag strings of coloured paper flags over the front and the dining area
            banderitas = new GameObject("Fiesta banderitas");
            banderitas.transform.SetParent(root, false);
            Color[] flags = { new Color(0.93f, 0.25f, 0.25f), new Color(1f, 0.84f, 0.2f), new Color(0.25f, 0.55f, 0.95f),
                              new Color(0.3f, 0.78f, 0.4f), new Color(0.98f, 0.98f, 0.95f), new Color(0.95f, 0.45f, 0.75f) };
            foreach (var (z, y0) in new[] { (-4.3f, 3.0f), (-1.2f, 3.1f), (1.4f, 3.05f) })
            {
                for (int i = 0; i <= 26; i++)
                {
                    float u = i / 26f;
                    float x = Mathf.Lerp(-4.2f, 4.2f, u);
                    float y = y0 - Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Sin(u * Mathf.PI * 2f) * 0.25f;
                    var f = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    f.name = "Flag (ink)";
                    Destroy(f.GetComponent<Collider>());
                    f.transform.SetParent(banderitas.transform, false);
                    f.transform.localPosition = new Vector3(x, y - 0.08f, z);
                    f.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    f.transform.localScale = new Vector3(0.17f, 0.17f, 0.012f);
                    if (ModelLibrary.Swap(f, "Mesh_Banderita"))
                    {   // a paper pennant hanging from the string
                        f.transform.localPosition = new Vector3(x, y + 0.02f, z);
                        f.transform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 3f : -3f));
                        f.transform.localScale = Vector3.one;
                    }
                    f.GetComponent<Renderer>().material.color = flags[Mathf.Abs(i + Mathf.RoundToInt(z * 3f)) % flags.Length];
                    f.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            banderitas.SetActive(false);
        }

        GameObject banderitas;
        /// <summary>Fiesta day decorations on / off.</summary>
        public void SetFiesta(bool on) { if (banderitas != null) banderitas.SetActive(on); }
        public bool FiestaShown => banderitas != null && banderitas.activeSelf;

        void AddSeat(Vector3 pos, Vector3 table, bool annex = false)
        {
            Vector3 d = table - pos;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            ModelLibrary.Spawn("MonoblocChair", root, pos, yaw, Vector3.one);

            var seat = new Seat { position = pos, yaw = yaw, tableCenter = table, approach = new System.Collections.Generic.List<Vector3>() };
            seat.table = Tables.Find(t => (t.center - table).sqrMagnitude < 0.01f);
            if (seat.table != null) seat.table.seats.Add(seat);
            seat.annex = annex;
            seat.doorX = annex ? AnnexDoorX : DiningDoorX;
            if (pos.z < table.z)
            {
                // Front chair: straight up from the lane
                seat.approach.Add(new Vector3(pos.x, floorY, laneZ));
            }
            else
            {
                // Back chair: walk around the side of the table
                float side = table.x + 0.85f * (pos.x >= table.x ? 1f : -1f);
                seat.approach.Add(new Vector3(side, floorY, laneZ));
                seat.approach.Add(new Vector3(side, floorY, pos.z));
            }
            Seats.Add(seat);
        }

        /// <summary>Nearest free, clean seat (or null). Reserves it for the customer.</summary>
        public Seat ReserveSeat(Customer c)
        {
            Seat best = null;
            float bestD = float.MaxValue;
            foreach (var s in Seats)
            {
                if (!s.Free || !SeatAllowed(s)) continue;
                float d = (s.position - c.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best != null) best.occupant = c;
            return best;
        }

        /// <summary>A free, clean seat nearest to a point (not reserved yet), or null.</summary>
        public Seat FreeSeatNear(Vector3 p)
        {
            Seat best = null;
            float bestD = float.MaxValue;
            foreach (var s in Seats)
            {
                if (!s.Free || !SeatAllowed(s)) continue;
                float d = (s.position - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            return best;
        }

        public bool AnySeatOnlyDirty()
        {
            bool anyDirty = false;
            foreach (var s in Seats)
            {
                if (s.Free) return false;
                if (s.dirty || (s.occupant == null && s.table != null && s.table.stained)) anyDirty = true;
            }
            return anyDirty;
        }

        /// <summary>Diners go in and out through the dining entrance on the left side only, so nobody walks
        /// through the cashier (right side) or the food-stand line.</summary>
        public float DiningDoorX => -gapX;
        float WalkwayZ => Mathf.Lerp(CustomerSlotZ - 0.4f, StreetZ, 0.55f);   // between the waiting line and the street

        public System.Collections.Generic.List<Vector3> PathToSeat(Vector3 from, Seat seat)
        {
            float gx = seat.doorX;
            var path = new System.Collections.Generic.List<Vector3>
            {
                new Vector3(from.x, from.y, WalkwayZ),   // step back from the counter, behind the waiting line
                new Vector3(gx, from.y, WalkwayZ),       // along the walkway to the dining entrance
                new Vector3(gx, floorY, laneZ),          // into the stall
            };
            path.AddRange(seat.approach);
            path.Add(seat.position);
            return path;
        }

        public System.Collections.Generic.List<Vector3> PathFromSeat(Seat seat, Vector3 exit)
        {
            float gx = seat.doorX;
            var path = new System.Collections.Generic.List<Vector3>();
            for (int i = seat.approach.Count - 1; i >= 0; i--) path.Add(seat.approach[i]);
            path.Add(new Vector3(gx, floorY, laneZ));
            path.Add(new Vector3(gx, 0f, StreetZ));      // out the dining exit straight to the street
            path.Add(exit);
            return path;
        }

        /// <summary>A little "Kainan / Labasan" sign with arrows and a doormat at the dining entrance.</summary>
        void BuildDiningDoor(float floor)
        {
            var t = new GameObject("Dining entrance").transform;
            t.SetParent(root, false);
            t.localPosition = new Vector3(DiningDoorX, floor, CounterEdgeZ - 1.4f);
            if (ModelLibrary.Spawn("Prop_DiningEntrance", t, Vector3.zero, 0f, Vector3.one) != null) return;
            Box("Doormat", new Vector3(0f, 0.01f, 0f), new Vector3(0.9f, 0.02f, 1.2f), new Color(0.75f, 0.35f, 0.3f), t);
            Box("Doormat stripe", new Vector3(0f, 0.022f, 0f), new Vector3(0.7f, 0.006f, 0.12f), new Color(0.98f, 0.85f, 0.4f), t);
            var post = Box("Sign post", new Vector3(-0.62f, 1.1f, -0.45f), new Vector3(0.06f, 2.2f, 0.06f), new Color(0.45f, 0.32f, 0.22f), t);
            var board = Box("Sign board", new Vector3(-0.62f, 2.05f, -0.45f), new Vector3(0.72f, 0.36f, 0.05f), new Color(0.3f, 0.65f, 0.45f), t);
            // two arrows: in (towards the tables) and out (to the street)
            Box("Arrow in", new Vector3(-0.78f, 2.1f, -0.48f), new Vector3(0.22f, 0.05f, 0.02f), Color.white, t);
            Box("Arrow in tip", new Vector3(-0.66f, 2.1f, -0.48f), new Vector3(0.07f, 0.12f, 0.02f), Color.white, t).transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Box("Arrow out", new Vector3(-0.46f, 1.98f, -0.48f), new Vector3(0.22f, 0.05f, 0.02f), new Color(1f, 0.9f, 0.5f), t);
            Box("Arrow out tip", new Vector3(-0.58f, 1.98f, -0.48f), new Vector3(0.07f, 0.12f, 0.02f), new Color(1f, 0.9f, 0.5f), t).transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            foreach (var c in t.GetComponentsInChildren<Collider>()) Destroy(c);
        }

        /// <summary>Put a plate of food on the table in front of the seat.</summary>
        public void ServePlate(Seat seat)
        {
            ClearPlate(seat);
            Vector3 pos = seat.position + seat.Forward * 0.45f + Vector3.up * 0.74f;
            seat.plate = ModelLibrary.Spawn("Plato_Kanin", root, pos, seat.yaw, Vector3.one * 1.5f);
        }

        /// <summary>Customer finished: leave a dirty plate the player taps to clean.</summary>
        public void MarkDirty(Seat seat)
        {
            seat.occupant = null;
            seat.dirty = true;
            LeaveMess(seat);
            if (seat.plate == null) return;
            foreach (var r in seat.plate.GetComponentsInChildren<Renderer>()) r.material.color = new Color(0.62f, 0.56f, 0.46f);
            ModelLibrary.AddBoundsCollider(seat.plate, 2.6f); // generous tap target
            seat.plate.AddComponent<Tappable>().onTap = () => GameManager.Instance.CleanSeat(seat);
        }

        /// <summary>Called when a customer stands up: crumbs on the table, maybe a spill on the floor.</summary>
        public void LeaveMess(Seat seat)
        {
            var t = seat.table;
            if (t != null && !t.stained)
            {
                t.stained = true;
                t.stain = MakeStain(t);
            }
            if (Random.value < LitterChance)
            {
                // Under/beside the chair, toward the aisle so it is easy to tap.
                Vector3 p = seat.position + (seat.position - seat.tableCenter).normalized * 0.35f;
                SpawnLitter(new Vector3(p.x, floorY, p.z));
            }
        }

        GameObject MakeStain(DiningTable t)
        {
            var go = new GameObject("Stain");
            go.transform.SetParent(root, false);
            go.transform.position = t.center + Vector3.up * 0.74f;
            var a = Cylinder("Sauce", go.transform, new Vector3(-0.12f, 0f, 0.05f), new Vector3(0.32f, 0.004f, 0.24f), new Color(0.45f, 0.28f, 0.15f));
            var b = Cylinder("Crumbs", go.transform, new Vector3(0.15f, 0f, -0.08f), new Vector3(0.18f, 0.004f, 0.15f), new Color(0.85f, 0.8f, 0.6f));
            Destroy(a.GetComponent<Collider>());
            Destroy(b.GetComponent<Collider>());
            ModelLibrary.Swap(a, "Mesh_Splat");
            ModelLibrary.Swap(b, "Mesh_Crumbs");
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1.3f, 0.5f, 1.1f);   // generous tap target over the whole tabletop
            go.AddComponent<Tappable>().onTap = () => GameManager.Instance.PlayerWipeTable(t);   // the rag mini-game
            return go;
        }

        public GameObject SpawnLitter(Vector3 floorPoint)
        {
            var go = new GameObject("Spill");
            go.transform.SetParent(root, false);
            go.transform.position = floorPoint + Vector3.up * 0.01f;
            var puddle = Cylinder("Puddle", go.transform, Vector3.zero, new Vector3(0.42f, 0.004f, 0.32f), new Color(0.5f, 0.32f, 0.16f));
            var napkin = Cylinder("Napkin", go.transform, new Vector3(0.16f, 0.03f, 0.1f), new Vector3(0.14f, 0.03f, 0.12f), Color.white);
            Destroy(puddle.GetComponent<Collider>());
            Destroy(napkin.GetComponent<Collider>());
            ModelLibrary.Swap(puddle, "Mesh_Splat");
            if (ModelLibrary.Swap(napkin, "Mesh_Napkin")) { napkin.transform.localScale = Vector3.one; napkin.transform.localPosition = new Vector3(0.16f, 0.02f, 0.1f); }
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.9f, 0.5f, 0.9f);
            go.AddComponent<Tappable>().onTap = () => GameManager.Instance.PlayerSweep(go);   // the walis mini-game
            litter.Add(go);
            return go;
        }

        /// <summary>Takes away one used plate.</summary>
        public void CleanSeat(Seat seat)
        {
            seat.dirty = false;
            ClearPlate(seat);
        }

        /// <summary>Wipes the table. Returns false if plates are still on it.</summary>
        public bool WipeTable(DiningTable t)
        {
            if (t == null || !t.stained || t.DirtyPlates > 0) return false;
            t.stained = false;
            if (t.stain != null) Destroy(t.stain);
            t.stain = null;
            return true;
        }

        public bool SweepLitter(GameObject item)
        {
            if (item == null || !litter.Remove(item)) return false;
            Destroy(item);
            return true;
        }

        // ---- Bodega ------------------------------------------------------------------------------
        void BuildStorageRoom(float minX, float maxX, float minZ, float maxZ, float floor)
        {
            StorageMinX = minX; StorageMaxX = maxX; StorageMinZ = minZ; StorageMaxZ = maxZ;
            float cx = (minX + maxX) / 2f, cz = (minZ + maxZ) / 2f;
            float w = maxX - minX, d = maxZ - minZ;
            StorageFocus = new Vector3(cx, 0.55f, cz - 0.2f);
            StorageHalfWidth = w / 2f + 0.5f;

            var wall = new Color(0.99f, 0.94f, 0.84f);
            var trim = new Color(0.47f, 0.77f, 0.66f);
            Box("Bodega floor", new Vector3(cx, floor / 2f, cz), new Vector3(w, Mathf.Max(floor, 0.02f), d), new Color(0.93f, 0.86f, 0.78f));
            Box("Bodega back wall", new Vector3(cx, 1.2f, maxZ), new Vector3(w, 2.4f, 0.12f), wall);
            Box("Bodega side wall", new Vector3(minX, 1.2f, cz), new Vector3(0.12f, 2.4f, d), wall);
            // Front: a full wall with the big main door the delivery riders use. The storage camera cuts the front
            // wall away (CameraRig: near clip), so it never blocks the boxes.
            float fd = FrontDoorW, fh = FrontDoorH;
            float sideW = (w - fd) / 2f;
            Box("Bodega front L", new Vector3(minX + sideW / 2f, 1.2f, minZ), new Vector3(sideW, 2.4f, 0.12f), wall);
            Box("Bodega front R", new Vector3(maxX - sideW / 2f, 1.2f, minZ), new Vector3(sideW, 2.4f, 0.12f), wall);
            Box("Bodega front over door", new Vector3(cx, (fh + 0.12f + 2.4f) / 2f, minZ), new Vector3(fd, 2.4f - fh - 0.12f, 0.12f), wall);
            Box("Bodega trim", new Vector3(cx, 2.42f, minZ), new Vector3(w, 0.06f, 0.14f), trim);
            BuildFrontDoor(new Vector3(cx, floor, minZ), trim);
            // Kitchen side: the stall's own tall wall is right there; the door goes through it (models layout).
            if (maxX > -4.5f) BuildStorageDoor(maxX + 0.075f, floor, trim);
            // Shelf with rice sacks and bottles along the back wall (decor).
            Box("Shelf", new Vector3(cx - 0.35f, 0.9f, maxZ - 0.3f), new Vector3(w - 1.1f, 0.05f, 0.45f), new Color(0.78f, 0.58f, 0.40f));
            Box("Shelf top", new Vector3(cx - 0.35f, 1.5f, maxZ - 0.3f), new Vector3(w - 1.1f, 0.05f, 0.45f), new Color(0.78f, 0.58f, 0.40f));
            for (int i = 0; i < 3; i++)
            {
                if (ModelLibrary.Spawn("Prop_RiceSack", root, new Vector3(minX + 0.45f + i * 0.5f, floor, maxZ - 0.35f), i * 23f - 20f, Vector3.one) == null)
                    Box("Rice sack", new Vector3(minX + 0.45f + i * 0.5f, floor + 0.3f, maxZ - 0.35f), new Vector3(0.42f, 0.6f, 0.32f), new Color(0.95f, 0.93f, 0.85f));
                if (ModelLibrary.Spawn("Prop_Bottles", root, new Vector3(minX + 0.5f + i * 0.5f, 0.925f, maxZ - 0.3f), 0f, Vector3.one) == null)
                    Box("Bottles", new Vector3(minX + 0.5f + i * 0.5f, 1.06f, maxZ - 0.3f), new Vector3(0.3f, 0.28f, 0.12f), new Color(0.2f, 0.12f, 0.06f));
            }

            bodegaFridge = SpawnFridge(root, new Vector3(maxX - 0.45f, floor, maxZ - 0.4f));
            bodegaFridge.SetActive(false);

            // Drop spots for delivery boxes (3 x 3), leaving the doorway clear.
            // toward the back (up the screen), away from the front door; the right-hand column stops short of the
            // kitchen door's swing (it opens into the room at z ~0.9 - 1.9), the back row stops at the rice sacks
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 2; col++)
                    boxSlots.Add(new Vector3(minX + w * (col + 0.5f) / 3f, floor, Mathf.Min(maxZ - 0.78f, 0.35f + row * 0.49f)));
            boxSlots.Add(new Vector3(minX + w * 2.5f / 3f, floor, 0.35f));
        }

        /// <summary>Where the kitchen-to-bodega door is (z of its middle, width, height). The kitchen camera only sees
        /// the stall's left wall from z ~0.6 back, and the sink corner takes z 2.4+, so the door sits under the jar
        /// shelf's old spot, at the left edge of the kitchen view. The renovation / restaurant side walls
        /// leave a gap here, and staff and your avatar walk through it (StaffRoute).</summary>
        public const float KitchenDoorZ = 1.4f, KitchenDoorW = 0.95f, KitchenDoorH = 1.95f;   // (the jar shelf that was above it is gone from the stall model)
        public const float FrontDoorH = 2.0f;
        public const float KitchenDoorX = -3.925f;   // the middle of the stall's left wall

        public const float FrontDoorW = 1.25f;

        /// <summary>The bodega's main door, at the front (the delivery riders carry the boxes in through it): a big
        /// frame, a dark doorway and one leaf that swings into the room when someone walks up.</summary>
        void BuildFrontDoor(Vector3 mid, Color trim)
        {
            float h = FrontDoorH, w = FrontDoorW, x0 = mid.x - w / 2f;
            var frame = new Color(0.53f, 0.36f, 0.22f);
            GameObject Piece(string n, Vector3 at, Vector3 size, Color c, Transform parent = null)
            {
                var g = Box(n, at, size, c, parent);
                Destroy(g.GetComponent<Collider>());
                return g;
            }
            Piece("Main doorway", new Vector3(mid.x, mid.y + h / 2f, mid.z + 0.05f), new Vector3(w, h, 0.01f), new Color(0.16f, 0.12f, 0.1f));
            foreach (float x in new[] { x0 - 0.05f, x0 + w + 0.05f })
                Piece("Main door jamb", new Vector3(x, mid.y + (h + 0.1f) / 2f, mid.z), new Vector3(0.1f, h + 0.1f, 0.2f), frame);
            Piece("Main door head", new Vector3(mid.x, mid.y + h + 0.07f, mid.z), new Vector3(w + 0.2f, 0.14f, 0.2f), frame);
            Piece("Main door step", new Vector3(mid.x, mid.y + 0.02f, mid.z - 0.12f), new Vector3(w + 0.2f, 0.04f, 0.2f), new Color(0.7f, 0.68f, 0.64f));

            var hinge = new GameObject("Main door hinge").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(x0, mid.y, mid.z);
            var wood = new Color(0.66f, 0.45f, 0.27f);
            var inset = new Color(0.52f, 0.34f, 0.2f);
            float lw = w - 0.02f;
            if (ModelLibrary.Spawn("Prop_DoorLeaf_Front", hinge, Vector3.zero, 0f, Vector3.one) != null)
            {
                var md = hinge.gameObject.AddComponent<StorageDoor>();
                md.Init(root.TransformPoint(mid), w, 0f, 95f);
                return;
            }
            Piece("Main door leaf", new Vector3(lw / 2f, h / 2f - 0.01f, 0f), new Vector3(lw, h - 0.04f, 0.045f), wood, hinge);
            for (int i = 0; i < 2; i++)
                for (int k = 0; k < 2; k++)   // four raised panels on the street side
                    Piece("Main door panel", new Vector3(lw * (0.27f + 0.46f * k), 0.5f + i * 0.85f, -0.03f), new Vector3(lw * 0.38f, 0.62f, 0.012f), inset, hinge);
            Piece("Main door knob", new Vector3(lw - 0.1f, 0.98f, -0.05f), new Vector3(0.06f, 0.06f, 0.05f), new Color(0.95f, 0.8f, 0.35f), hinge);
            Piece("Main door knob (in)", new Vector3(lw - 0.1f, 0.98f, 0.05f), new Vector3(0.06f, 0.06f, 0.05f), new Color(0.95f, 0.8f, 0.35f), hinge);
            for (int i = 0; i < 3; i++)
                Piece("Main door hinge", new Vector3(0.015f, 0.25f + i * 0.7f, -0.03f), new Vector3(0.03f, 0.11f, 0.015f), new Color(0.3f, 0.3f, 0.32f), hinge);
            var door = hinge.gameObject.AddComponent<StorageDoor>();
            // the leaf lies along +X; yaw 0 -> +95 swings it out to point -Z (onto the street: the boxes stay clear inside)
            door.Init(root.TransformPoint(mid), w, 0f, 95f);
        }

        /// <summary>A full-size door in the wall between the kitchen and the bodega: a frame through the wall, a dark
        /// doorway, and a door leaf on each side (each swings into its own room when someone walks up).</summary>
        void BuildStorageDoor(float wallX, float floor, Color trim)
        {
            float z0 = KitchenDoorZ - KitchenDoorW / 2f, z1 = KitchenDoorZ + KitchenDoorW / 2f, h = KitchenDoorH;
            var frame = new Color(0.53f, 0.36f, 0.22f);
            GameObject Piece(string n, Vector3 at, Vector3 size, Color c, Transform parent = null)
            {
                var g = Box(n, at, size, c, parent);
                Destroy(g.GetComponent<Collider>());
                return g;
            }
            // the opening (dark, a little proud of both faces of the 0.15 m wall) and the frame round it
            Piece("Doorway (kitchen side)", new Vector3(wallX + 0.081f, floor + h / 2f, KitchenDoorZ), new Vector3(0.01f, h, KitchenDoorW), new Color(0.16f, 0.12f, 0.1f));
            Piece("Doorway (bodega side)", new Vector3(wallX - 0.081f, floor + h / 2f, KitchenDoorZ), new Vector3(0.01f, h, KitchenDoorW), new Color(0.16f, 0.12f, 0.1f));
            foreach (float z in new[] { z0 - 0.045f, z1 + 0.045f })
                Piece("Door jamb", new Vector3(wallX, floor + (h + 0.08f) / 2f, z), new Vector3(0.22f, h + 0.08f, 0.09f), frame);
            Piece("Door head", new Vector3(wallX, floor + h + 0.06f, KitchenDoorZ), new Vector3(0.22f, 0.12f, KitchenDoorW + 0.18f), frame);
            Piece("Door head trim", new Vector3(wallX, floor + h + 0.14f, KitchenDoorZ), new Vector3(0.24f, 0.04f, KitchenDoorW + 0.24f), trim);

            // a leaf on each side, hinged at the front jamb; it lies along +Z in the wall and swings away from it
            Transform Leaf(string n, float faceX, float side)   // side: +1 = kitchen (+X), -1 = bodega (-X)
            {
                var hinge = new GameObject(n).transform;
                hinge.SetParent(root, false);
                hinge.localPosition = new Vector3(faceX, floor, z0);
                var wood = new Color(0.66f, 0.45f, 0.27f);
                var inset = new Color(0.52f, 0.34f, 0.2f);
                float w = KitchenDoorW - 0.02f;
                // local axes before turning: leaf along +X; the hinge turns it to run along +Z (yaw -90),
                // which makes local -Z face +X (the kitchen) and local +Z face -X (the bodega)
                float outZ = -side * 0.03f;
                if (ModelLibrary.Spawn("Prop_DoorLeaf_Kitchen", hinge, new Vector3(0f, 0f, outZ * 0.5f), 0f, Vector3.one) != null)
                {
                    hinge.localRotation = Quaternion.Euler(0f, -90f, 0f);
                    return hinge;
                }
                Piece("Door leaf", new Vector3(w / 2f, h / 2f - 0.01f, outZ * 0.5f), new Vector3(w, h - 0.04f, 0.035f), wood, hinge);
                for (int i = 0; i < 2; i++)
                    Piece("Door panel", new Vector3(w / 2f, 0.45f + i * 0.85f, outZ), new Vector3(w - 0.22f, 0.62f, 0.012f), inset, hinge);
                Piece("Door knob", new Vector3(w - 0.09f, 0.98f, outZ * 1.6f), new Vector3(0.06f, 0.06f, 0.05f), new Color(0.95f, 0.8f, 0.35f), hinge);
                for (int i = 0; i < 3; i++)
                    Piece("Door hinge", new Vector3(0.015f, 0.25f + i * 0.7f, outZ), new Vector3(0.03f, 0.11f, 0.015f), new Color(0.3f, 0.3f, 0.32f), hinge);
                hinge.localRotation = Quaternion.Euler(0f, -90f, 0f);
                return hinge;
            }
            // ONE door: it swings into the bodega. From the kitchen you see its kitchen face; that face is a separate
            // piece that hides while the door is open (the solid wall is behind it, so the dark doorway shows).
            var kitchenFace = Leaf("Kitchen door (kitchen face)", wallX + 0.085f, +1f);
            var leaf = Leaf("Kitchen door", wallX - 0.085f, -1f);
            var door = leaf.gameObject.AddComponent<StorageDoor>();
            // yaw -90 -> -185 swings the leaf to point -X (into the bodega)
            door.Init(root.TransformPoint(new Vector3(wallX, floor, KitchenDoorZ)), KitchenDoorW, -90f, -95f);
            door.hideWhenOpen = kitchenFace.gameObject;
        }

        void AddSign(string text, Vector3 pos)
        {
            try
            {
                var go = new GameObject("Sign " + text);
                go.transform.SetParent(root, false);
                go.transform.position = pos;
                var tm = go.AddComponent<TextMesh>();
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font != null) { tm.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
                tm.text = text;
                tm.anchor = TextAnchor.MiddleCenter;
                tm.characterSize = 0.06f;
                tm.fontSize = 48;
                tm.color = new Color(0.72f, 0.1f, 0.1f);
            }
            catch (System.Exception e) { Debug.LogWarning("Sign skipped: " + e.Message); }
        }

        int FreeSlot()
        {
            deliveryBoxes.RemoveAll(b => b == null);
            for (int i = 0; i < boxSlots.Count; i++)
            {
                if (reservedSlots.Contains(i)) continue;
                bool used = false;
                foreach (var b in deliveryBoxes)
                    if ((b.transform.position - boxSlots[i]).sqrMagnitude < 0.04f) { used = true; break; }
                if (!used) return i;
            }
            return boxSlots.Count > 0 ? deliveryBoxes.Count % boxSlots.Count : -1;
        }

        /// <summary>A cardboard box of ingredients in the bodega. Tap it (zoomed in) to put things away.</summary>
        public DeliveryBox SpawnDeliveryBox(System.Collections.Generic.Dictionary<string, int> items, int slot = -1)
        {
            if (slot < 0) slot = FreeSlot();
            reservedSlots.Remove(slot);
            Vector3 pos = slot >= 0 && slot < boxSlots.Count ? boxSlots[slot] : new Vector3(StorageMinX + 0.6f, floorY, StorageMinZ + 1.5f);
            var go = new GameObject("Delivery box");
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            MakeCarton(go.transform, Vector3.zero);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.3f, 0f);
            col.size = new Vector3(0.7f, 0.7f, 0.7f);
            var db = go.AddComponent<DeliveryBox>();
            db.items = new System.Collections.Generic.Dictionary<string, int>(items);
            go.AddComponent<Tappable>().onTap = () => GameManager.Instance.ReceiveBox(db);
            deliveryBoxes.Add(db);
            return db;
        }

        GameObject MakeCarton(Transform parent, Vector3 localPos)
        {
            var holder = new GameObject("Carton");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = localPos;
            if (ModelLibrary.Spawn("Prop_Carton", holder.transform, Vector3.zero, 0f, Vector3.one) != null) return holder;
            var box = Box("Carton body", Vector3.zero, Vector3.one, new Color(0.72f, 0.55f, 0.35f), holder.transform);
            box.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            box.transform.localScale = new Vector3(0.55f, 0.44f, 0.5f);
            var tape = Box("Tape", Vector3.zero, Vector3.one, new Color(0.9f, 0.85f, 0.7f), holder.transform);
            tape.transform.localPosition = new Vector3(0f, 0.445f, 0f);
            tape.transform.localScale = new Vector3(0.12f, 0.01f, 0.51f);
            Destroy(box.GetComponent<Collider>());
            Destroy(tape.GetComponent<Collider>());
            return holder;
        }

        /// <summary>
        /// Sends the scooter: rides in from the left along the street, parks by the bodega door, the rider
        /// carries the box to a free drop spot, then rides off. onDrop(slot) fires when the box is put down.
        /// </summary>
        public DeliveryRun StartDeliveryRun(System.Action<int> onDrop)
        {
            int slot = FreeSlot();
            if (slot >= 0) reservedSlots.Add(slot);
            Vector3 drop = slot >= 0 ? boxSlots[slot] : new Vector3(StorageMinX + 0.6f, floorY, StorageMinZ + 1.5f);
            float doorX = (StorageMinX + StorageMaxX) / 2f;
            float parkZ = StreetZ + 0.9f;
            float roomFloor = drop.y;

            var runGo = new GameObject("Delivery run");
            runGo.transform.SetParent(root, false);

            // Scooter (+ rider sitting on it)
            var bike = new GameObject("Scooter").transform;
            bike.SetParent(runGo.transform, false);
            Transform seated = null;
            if (UsingModels && ModelLibrary.Has("Motorbike"))
            {
                ModelLibrary.Spawn("Motorbike", bike, Vector3.zero, 0f, Vector3.one);
                var r = ModelLibrary.Spawn("Rider_Seated", bike, new Vector3(0f, 0.35f, -0.22f), 0f, Vector3.one);
                seated = r != null ? r.transform : null;
            }
            else
            {
                var body = Box("Scooter body", Vector3.zero, Vector3.one, new Color(0.8f, 0.15f, 0.12f), bike);
                body.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                body.transform.localScale = new Vector3(0.4f, 0.5f, 1.5f);
                Destroy(body.GetComponent<Collider>());
                var rider = Box("Rider (seated)", Vector3.zero, Vector3.one, new Color(1f, 0.5f, 0.1f), bike);
                rider.transform.localPosition = new Vector3(0f, 1.1f, -0.2f);
                rider.transform.localScale = new Vector3(0.4f, 0.8f, 0.3f);
                Destroy(rider.GetComponent<Collider>());
                seated = rider.transform;
            }

            // Rider on foot, carrying the box
            var walker = new GameObject("Rider").transform;
            walker.SetParent(runGo.transform, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(walker, false);
            if (!(UsingModels && ModelLibrary.Spawn("Rider", visual, Vector3.zero, 0f, Vector3.one) != null))
            {
                var body = Box("Rider body", Vector3.zero, Vector3.one, new Color(1f, 0.5f, 0.1f), visual);
                body.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                body.transform.localScale = new Vector3(0.4f, 1.7f, 0.3f);
                Destroy(body.GetComponent<Collider>());
            }
            var carried = MakeCarton(visual, new Vector3(0f, 0.78f, 0.34f));
            carried.SetActive(false);

            var path = new System.Collections.Generic.List<Vector3>
            {
                new Vector3(doorX + 0.55f, 0f, parkZ + 0.15f),          // step off beside the scooter
                new Vector3(doorX, 0f, StorageMinZ - 0.6f),             // outside the door
                new Vector3(doorX, roomFloor, StorageMinZ + 0.45f),     // inside
                new Vector3(drop.x, roomFloor, drop.z - 0.55f),          // in front of the drop spot
            };

            var run = runGo.AddComponent<DeliveryRun>();
            run.onDrop = () => onDrop?.Invoke(slot);
            run.Init(bike, seated, walker, visual, carried.transform,
                     new Vector3(StorageMinX - 9f, 0f, parkZ), new Vector3(doorX, 0f, parkZ), path);
            return run;
        }

        /// <summary>The 5-6 collector rides in on his motorbike (umbrella and all), walks up to the cashier, collects the
        /// day's hulog (onCollect), waves and rides off. onDone fires when he has left.</summary>
        public DeliveryRun StartCollectorRun(System.Action onCollect, System.Action onDone)
        {
            float parkZ = StreetZ + 0.9f, parkX = CustomerSlotX + 1.7f;
            var runGo = new GameObject("5-6 collector");
            runGo.transform.SetParent(root, false);
            var bike = new GameObject("Collector motorbike").transform;
            bike.SetParent(runGo.transform, false);
            Transform seated = null;
            if (UsingModels && ModelLibrary.Has("Motorbike"))
            {
                ModelLibrary.Spawn("Motorbike", bike, Vector3.zero, 0f, Vector3.one);
                var r = ModelLibrary.Spawn(ModelLibrary.Has("Collector_Seated") ? "Collector_Seated" : "Rider_Seated", bike,
                                           new Vector3(0f, 0.35f, -0.22f), 0f, Vector3.one);
                seated = r != null ? r.transform : null;
            }
            else
            {
                var body = Box("Motorbike body", new Vector3(0f, 0.45f, 0f), new Vector3(0.4f, 0.5f, 1.5f), new Color(0.2f, 0.2f, 0.25f), bike);
                Destroy(body.GetComponent<Collider>());
            }
            // the classic big umbrella on the back of the bike
            if (ModelLibrary.Spawn("Prop_VendorUmbrella", bike, Vector3.zero, 0f, Vector3.one) == null)
            {
            var pole = Cylinder("Umbrella pole", bike, new Vector3(0f, 1.25f, -0.62f), new Vector3(0.03f, 0.75f, 0.03f), new Color(0.75f, 0.75f, 0.78f));
            Destroy(pole.GetComponent<Collider>());
            Color[] stripes = { new Color(0.95f, 0.35f, 0.3f), new Color(0.98f, 0.85f, 0.35f), new Color(0.35f, 0.65f, 0.95f), new Color(0.4f, 0.8f, 0.5f) };
            for (int i = 0; i < 8; i++)
            {
                var panel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(panel.GetComponent<Collider>());
                panel.name = "Umbrella panel";
                panel.transform.SetParent(bike, false);
                float a = i * 45f * Mathf.Deg2Rad;
                panel.transform.localPosition = new Vector3(Mathf.Sin(a) * 0.32f, 1.98f, -0.62f + Mathf.Cos(a) * 0.32f);
                panel.transform.localRotation = Quaternion.Euler(0f, i * 45f, 0f) * Quaternion.Euler(-18f, 0f, 0f);
                panel.transform.localScale = new Vector3(0.48f, 0.08f, 0.66f);
                panel.GetComponent<Renderer>().material.color = stripes[i % stripes.Length];
            }
            }

            var walker = new GameObject("Collector").transform;
            walker.SetParent(runGo.transform, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(walker, false);
            string model = ModelLibrary.Has("Collector") ? "Collector" : "Rider";
            if (!(UsingModels && ModelLibrary.Spawn(model, visual, Vector3.zero, 0f, Vector3.one) != null))
            {
                var body = Box("Collector body", new Vector3(0f, 0.85f, 0f), new Vector3(0.4f, 1.7f, 0.3f), Color.white, visual);
                Destroy(body.GetComponent<Collider>());
            }
            var path = new System.Collections.Generic.List<Vector3>
            {
                new Vector3(parkX - 0.55f, CustomerY, parkZ + 0.15f),
                new Vector3(CustomerSlotX, CustomerY, CustomerSlotZ),        // at the cashier, where customers pay
            };
            var run = runGo.AddComponent<DeliveryRun>();
            run.modelName = model;
            run.dropPause = 1.4f;
            run.dropClip = "Place";
            run.onDrop = onCollect;
            run.onDone = onDone;
            Outline.ApplyTo(runGo.transform);
            run.Init(bike, seated, walker, visual, null, new Vector3(parkX + 12f, 0f, parkZ), new Vector3(parkX, 0f, parkZ), path);
            return run;
        }

        public void ReleaseSlot(int slot) => reservedSlots.Remove(slot);
        public void ReleaseAllSlots() => reservedSlots.Clear();

        public void RemoveDeliveryBox(DeliveryBox box)
        {
            deliveryBoxes.Remove(box);
            if (box != null) Destroy(box.gameObject);
        }

        public void DrawDeliveryLabels()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            foreach (var b in DeliveryBoxes)
                if (gm.CompactLabels) gm.WorldChip(b.transform.position + Vector3.up * 0.9f, "box", null, UiKit.Purple, true);
                else gm.WorldLabel(b.transform.position + Vector3.up * 0.9f, Lang.T("Delivery\n(tap)", "Delivery\n(tap)"), 90f, true);
        }

        public void ResetSeats()
        {
            foreach (var s in Seats) { s.occupant = null; s.dirty = false; ClearPlate(s); }
            foreach (var t in Tables) { t.stained = false; if (t.stain != null) Destroy(t.stain); t.stain = null; }
            foreach (var l in litter) if (l != null) Destroy(l);
            litter.Clear();
        }

        static void ClearPlate(Seat seat)
        {
            if (seat.plate != null) Destroy(seat.plate);
            seat.plate = null;
        }

        /// <summary>One label per table (plates first, then wipe) plus one per spill, so labels never overlap.</summary>
        public void DrawSeatLabels()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            // Chores are big tappable buttons right over the mess: tap the button itself, no hunting for the plate.
            bool compact = gm.CompactLabels;
            foreach (var t in Tables.ToList())
            {
                int plates = t.DirtyPlates;
                Vector3 at = t.center + Vector3.up * (compact ? 1.0f : 1.25f);
                if (plates > 0)
                {
                    if (gm.WorldButton(at, "table", compact ? plates.ToString()
                                       : Lang.T("Ligpitin", "Clear plates") + (plates > 1 ? " x" + plates : ""), UiKit.Teal))
                        gm.ClearTablePlates(t);
                }
                else if (t.stained)
                {
                    if (gm.WorldButton(at, "broom", compact ? null : Lang.T("Punasan", "Wipe table"), UiKit.Blue))
                        gm.PlayerWipeTable(t);
                }
            }
            foreach (var l in LitterItems.ToList())
                if (l != null && gm.WorldButton(l.transform.position + Vector3.up * (compact ? 0.4f : 0.5f), "broom",
                                                compact ? null : Lang.T("Walisin", "Sweep"), UiKit.Orange))
                    gm.PlayerSweep(l);
        }

        Burner MakeModelBurner(string name, Vector3 pos, float labelHeight)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            var kaldero = ModelLibrary.Spawn("Kaldero", go.transform, Vector3.zero, 180f, Vector3.one * K);
            var laman = ModelLibrary.FindDeep(kaldero.transform, "Laman");
            ModelLibrary.AddBoundsCollider(go, 1.3f);
            var burner = go.AddComponent<Burner>();
            burner.labelHeight = labelHeight;
            burner.labelWidth = 118f;
            burner.Init(laman != null ? laman.GetComponent<Renderer>() : null);
            return burner;
        }

        // =====================================================================
        // Gray box (fallback when the models aren't imported)
        // =====================================================================
        void BuildGrayBox(GameManager gm)
        {
            root = new GameObject("Carinderia (gray box)").transform;
            CustomerSlotZ = -4.2f;
            StreetZ = -7f;
            SlotSpacing = 2.4f;
            CustomerY = 0.9f;
            traySpacing = 2.4f;

            // ---------- ground, floor, walls ----------
            Box("Street", new Vector3(0f, -0.05f, -6f), new Vector3(30f, 0.1f, 8f), Street);
            Box("Floor", new Vector3(0f, -0.04f, 0.5f), new Vector3(13f, 0.1f, 7f), Concrete);
            Box("Back wall", new Vector3(0f, 1.6f, 3.9f), new Vector3(13f, 3.2f, 0.2f), Wall);
            Box("Left wall", new Vector3(-6.5f, 1.6f, 0.5f), new Vector3(0.2f, 3.2f, 7f), Wall);
            Box("Right wall", new Vector3(6.5f, 1.6f, 0.5f), new Vector3(0.2f, 3.2f, 7f), Wall);

            // ---------- counter + ulam trays ----------
            Box("Counter", new Vector3(0f, 0.5f, -2.2f), new Vector3(11f, 1f, 1f), Wood);
            int n = GameDatabase.Recipes.Count;
            for (int i = 0; i < n; i++)
            {
                var recipe = GameDatabase.Recipes[i];
                float x = (i - (n - 1) / 2f) * 2.4f;
                var trayGo = Box("Tray " + recipe.name, new Vector3(x, 1.08f, -2.2f), new Vector3(1.8f, 0.16f, 0.8f), Steel);
                var food = Box("Food", Vector3.zero, Vector3.one, recipe.color, trayGo.transform);
                food.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                food.transform.localScale = new Vector3(0.85f, 1f, 0.8f);
                var tray = trayGo.AddComponent<DishTray>();
                tray.Init(recipe, food.transform);
                gm.Trays[recipe.id] = tray;
                trayOrder.Add(tray);
            }
            {
                var riceGo = Box("Rice on counter", new Vector3(0f, 1.08f, -2.2f), new Vector3(1.4f, 0.16f, 0.8f), Steel);
                var mound = Box("Kanin", Vector3.zero, Vector3.one, Color.white, riceGo.transform);
                mound.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                mound.transform.localScale = new Vector3(0.8f, 1f, 0.8f);
                Destroy(mound.GetComponent<Collider>());
                RiceCounter = riceGo.AddComponent<RiceCounter>();
                RiceCounter.Init(mound);
            }
            BuildDrinkStation(new Vector3(0f, 1.16f, -2.2f), 1.6f);

            // ---------- kitchen: stove table + burners ----------
            Box("Stove table", new Vector3(-1.2f, 0.45f, 1.8f), new Vector3(7.5f, 0.9f, 1.4f), Steel);
            for (int i = 0; i < 3; i++)
            {
                var b = MakeBurner("Kalan " + (i + 1), new Vector3(-3.6f + i * 2.4f, 0.9f, 1.8f));
                gm.Burners.Add(b);
                if (i == 2) thirdBurnerObjects.Add(b.gameObject);
            }

            // ---------- rice pot ----------
            Box("Rice table", new Vector3(4.4f, 0.45f, 1.8f), new Vector3(1.8f, 0.9f, 1.4f), Wood);
            var riceRoot = new GameObject("Rice pot");
            riceRoot.transform.SetParent(root);
            riceRoot.transform.position = new Vector3(4.4f, 0.9f, 1.8f);
            var pot = Cylinder("Pot", riceRoot.transform, new Vector3(0f, 0.4f, 0f), new Vector3(1.1f, 0.4f, 1.1f), new Color(0.3f, 0.3f, 0.32f));
            var rice = Cylinder("Rice", riceRoot.transform, new Vector3(0f, 0.82f, 0f), new Vector3(1f, 0.03f, 1f), Color.white);
            Destroy(rice.GetComponent<Collider>());
            gm.RicePot = riceRoot.AddComponent<RicePot>();
            gm.RicePot.Init(rice.GetComponent<Renderer>());

            // ---------- upgrade props ----------
            fan = new GameObject("Electric fan");
            fan.transform.SetParent(root);
            fan.transform.position = new Vector3(-5.8f, 0f, -1f);
            Cylinder("Fan pole", fan.transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.12f, 0.8f, 0.12f), Color.white);
            Cylinder("Fan head", fan.transform, new Vector3(0f, 1.7f, 0f), new Vector3(0.7f, 0.08f, 0.7f), new Color(0.3f, 0.6f, 0.9f))
                .transform.localRotation = Quaternion.Euler(70f, 30f, 0f);

            sign = Box("Tarp sign", new Vector3(0f, 2.3f, 3.75f), new Vector3(8f, 0.9f, 0.1f), new Color(0.95f, 0.8f, 0.2f));
            AddSignText(sign.transform, "CARINDERIA NI INAY");
        }

        readonly System.Collections.Generic.List<GameObject> extraTableObjects = new System.Collections.Generic.List<GameObject>();
        readonly System.Collections.Generic.List<Seat> extraSeats = new System.Collections.Generic.List<Seat>();
        public int OpenSeatCount => Seats.Count(s => !s.locked);

        public void ApplyUpgrades(SaveData d)
        {
            foreach (var go in extraTableObjects) if (go != null) go.SetActive(d.extraTable);
            foreach (var s in extraSeats) s.locked = !d.extraTable;
            foreach (var go in thirdBurnerObjects) if (go != null) go.SetActive(d.burners >= 3);
            ApplyExtension(d);
            ApplyWing(d);
            ApplyRenovation(d);
            if (fan != null) fan.SetActive(d.hasFan);
            ApplyRestaurant(d);   // after the fan: the restaurant kitchen moves it
            ShowFridge(d);
            if (decorPlants != null) decorPlants.SetActive(d.decorPlants);
            if (decorTv != null) decorTv.SetActive(d.decorTv);
            if (decorLights != null) decorLights.SetActive(d.decorLights && !RestaurantShown);   // coloured bulbs: carinderia, not restaurant
            ArrangeTrays();
            SyncStaff(d);
            ShowCookPots(d);
        }

        /// <summary>Realistic: every pot but yours belongs to the head cook, so they're only out once one is hired
        /// (a pot with food still in it stays until it's taken).</summary>
        void ShowCookPots(SaveData d)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            for (int i = 1; i < gm.Burners.Count; i++)
            {
                var b = gm.Burners[i];
                if (b == null) continue;
                bool owned = i == 1 || d.burners >= 3;   // Kalan 2, then 3
                bool cooksHere = !GameManager.RealisticProgress || d.staffHeadCook || d.staffHeadCook2
                                 || (d.staffManager && (gm.IsAbsent(StaffRole.HeadCook) || gm.IsAbsent(StaffRole.HeadCook2))) || b.State != BurnerState.Empty;
                b.gameObject.SetActive(owned && cooksHere);
            }
        }

        // ---- Staff ----------------------------------------------------------------------------
        readonly System.Collections.Generic.Dictionary<StaffRole, StaffWorker> staff = new System.Collections.Generic.Dictionary<StaffRole, StaffWorker>();
        public StaffWorker GetStaff(StaffRole role) => staff.TryGetValue(role, out var w) && w != null ? w : null;

        void SyncStaff(SaveData d)
        {
            SetStaff(StaffRole.Cleaner, d.staffCleaner);
            SetStaff(StaffRole.Stocker, d.staffStocker);
            SetStaff(StaffRole.Cook, d.staffCook);
            SetStaff(StaffRole.Waiter, d.staffWaiter);
            SetStaff(StaffRole.Server, d.staffServer);
            SetStaff(StaffRole.Cashier, d.staffCashier);
            SetStaff(StaffRole.HeadCook, d.staffHeadCook);
            SetStaff(StaffRole.Manager, d.staffManager);
            SetStaff(StaffRole.Cleaner2, d.staffCleaner2);
            SetStaff(StaffRole.Waiter2, d.staffWaiter2);
            SetStaff(StaffRole.HeadCook2, d.staffHeadCook2);
        }

        void SetStaff(StaffRole role, bool hired)
        {
            var existing = GetStaff(role);
            if (hired == (existing != null)) return;
            if (!hired) { Destroy(existing.gameObject); staff.Remove(role); return; }

            var go = new GameObject("Staff " + role);
            go.transform.SetParent(root, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            if (!(UsingModels && ModelLibrary.Spawn(StaffLook.ModelFor(role), visual, Vector3.zero, 0f, Vector3.one) != null))
            {
                var body = Box("Staff body", Vector3.zero, Vector3.one, StaffRoles.Base(role) == StaffRole.Cleaner ? new Color(0.2f, 0.62f, 0.62f)
                               : role == StaffRole.Stocker ? new Color(0.3f, 0.62f, 0.28f) : Color.white, visual);
                body.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                body.transform.localScale = new Vector3(0.4f, 1.7f, 0.3f);
                Destroy(body.GetComponent<Collider>());
            }
            if (visual.childCount > 0 && GameManager.Instance != null)   // their look (colours, eyes) from the save
                StaffLook.Apply(visual.GetChild(0).gameObject, role, StaffLook.Get(GameManager.Instance.Data, role));
            var worker = go.AddComponent<StaffWorker>();
            worker.Init(role, StaffHome(role), visual);
            staff[role] = worker;
        }

        public void ApplyStaffLook(StaffRole role, StaffLookData d)
        {
            var w = GetStaff(role);
            if (w == null) return;
            var visual = w.transform.Find("Visual");
            if (visual != null && visual.childCount > 0) StaffLook.Apply(visual.GetChild(0).gameObject, role, d);
        }

        /// <summary>The storage camera cuts away everything near the front wall (CameraRig: near clip), so anyone
        /// closer to it than this loses their head and chest and looks like they're lying on the floor.</summary>
        public const float StockerDepth = 1.55f;

        /// <summary>Behind the display case, beside the server: where the stocker packs takeout.</summary>
        public Vector3 PackingSpot => StaffHome(StaffRole.Server) + new Vector3(-0.9f, 0f, 0f);

        Vector3 StaffHome(StaffRole role)
        {
            var first = StaffRoles.Base(role);
            if (first != role)   // the second one waits right beside the first
                return StaffHome(first) + new Vector3(first == StaffRole.Waiter ? 0.65f : -0.65f, 0f, 0f);
            switch (role)
            {
                case StaffRole.Cleaner:   // beside the dining tables, out of the walking lane
                    return UsingModels ? new Vector3(3.1f, floorY, -0.6f) : new Vector3(5.2f, 0f, -0.8f);
                case StaffRole.Waiter:    // by the dining entrance, ready to go to the tables
                    return UsingModels ? new Vector3(-2.9f, floorY, -1.5f) : new Vector3(-4.5f, 0f, -0.8f);
                case StaffRole.Server:    // behind the display case, by the trays
                    return UsingModels ? new Vector3(1.2f, floorY, -1.75f) : new Vector3(0.6f, 0f, -1.2f);
                case StaffRole.Cashier:   // behind the cashier table
                    return UsingModels ? new Vector3(CashierSpot.x, floorY, CashierSpot.z + 0.7f) : new Vector3(3.2f, 0f, -1.2f);
                case StaffRole.Manager:   // out in the middle, watching everyone
                    return UsingModels ? new Vector3(-0.2f, floorY, -0.4f) : new Vector3(0f, 0f, -0.4f);
                case StaffRole.HeadCook:  // in front of the stoves
                    return UsingModels ? new Vector3(-1.0f, floorY, 1.45f) : new Vector3(-2.0f, 0f, 0.8f);
                case StaffRole.Stocker:   // in the bodega, far enough in that the storage camera sees all of him
                    return new Vector3((StorageMinX + StorageMaxX) / 2f + 0.75f, UsingModels ? floorY : 0f, StorageMinZ + StockerDepth);
                default:                  // in front of the rice pot
                    return RicePotSpot;
            }
        }

        /// <summary>Where your avatar waits in each area (beside, not on, the hired staff's spots), and what it faces.</summary>
        public Vector3 OwnerSpot(CameraView v, out Vector3 face)
        {
            float y = UsingModels ? floorY : 0f;
            switch (v)
            {
                case CameraView.Counter:
                case CameraView.Cashier:
                {
                    // to the side, so it doesn't block the counter camera, but clear of the stall's side wall (its inside
                    // face, with the green wainscot, is at x ~3.82; the avatar is ~0.35 wide each way) and of the table's back edge
                    var p = UsingModels ? new Vector3(Mathf.Min(CashierSpot.x + 0.4f, 3.82f - 0.36f), y, CashierSpot.z + 0.62f) : new Vector3(2.4f, y, -1.2f);
                    face = p + Vector3.back;   // toward the customers
                    return p;
                }
                case CameraView.Dining:
                {
                    var p = UsingModels ? new Vector3(2.3f, y, -0.75f) : new Vector3(4.4f, y, -0.8f);
                    face = Tables.Count > 0 ? Tables[0].center : p + Vector3.right;
                    return p;
                }
                case CameraView.Storage:
                {
                    var p = new Vector3(StorageFocus.x - 0.45f, y, StorageFocus.z - 0.1f);   // in the middle of the bodega, in view
                    face = new Vector3(StorageFocus.x, y, StorageFocus.z + 1f);
                    return p;
                }
                default:   // the kitchen: in front of the stoves, between the head cook's and the rice cook's spots
                {
                    var p = UsingModels ? new Vector3(0.2f, y, 1.45f) : new Vector3(0f, y, 0.8f);
                    face = p + Vector3.forward;
                    return p;
                }
            }
        }

        Vector3 RicePotSpot => UsingModels ? new Vector3(2.6f, floorY, 1.45f) : new Vector3(4.4f, 0f, 0.8f);

        public void DrawStaffLabels()
        {
            foreach (var w in staff.Values) if (w != null) w.DrawLabel();
        }

        /// <summary>Show only the trays of unlocked recipes, centered on the counter.</summary>
        // Which trays are out changes during the day (merienda starts, a tray runs out or gets food): re-lay the counter.
        int trayShownMask = -1;
        float nextTrayCheck;
        int TrayMask()
        {
            var gm = GameManager.Instance;
            int m = 0;
            for (int i = 0; i < trayOrder.Count && i < 31; i++) if (gm != null && gm.TrayOnCounter(trayOrder[i])) m |= 1 << i;
            return m;
        }

        void LateUpdate()
        {
            if (trayOrder.Count == 0 || Time.time < nextTrayCheck) return;
            nextTrayCheck = Time.time + 0.25f;
            if (TrayMask() != trayShownMask) ArrangeTrays();
        }

        /// <summary>Tray labels are staggered so neighbours don't overlap: two rows, or three on a full counter.</summary>
        static float LabelRowHeight(int i, int slots) =>
            slots >= 9 ? (i % 3 == 0 ? 0.35f : i % 3 == 1 ? 0.85f : 1.35f) : (i % 2 == 0 ? 0.35f : 1.3f);

        void ArrangeTrays()
        {
            var gm = GameManager.Instance;
            var visible = new System.Collections.Generic.List<DishTray>();
            foreach (var t in trayOrder)
            {
                bool on = gm != null && gm.TrayOnCounter(t);
                t.gameObject.SetActive(on);
                if (on) visible.Add(t);
            }
            trayShownMask = TrayMask();
            if (UsingModels && CustomerSlotX != 0f) { ArrangeTiers(visible); return; }
            // Ulam trays first, rice bowl at the end, all centred and squeezed to fit the counter.
            int slots = visible.Count + (RiceCounter != null ? 1 : 0) + (Drinks != null ? 1 : 0) + (Gulaman != null ? 1 : 0);
            float half = UsingModels && slots >= 7 ? 2.4f : counterMaxHalfWidth;   // a full counter uses more of its width
            float spacing = slots > 1 ? Mathf.Min(traySpacing, (UsingModels ? half * 2f : 10f) / (slots - 1)) : traySpacing;
            // A full counter nudges towards the cashier end (the left of the counter view), so the last tray isn't
            // tucked under the side buttons there.
            float shift = UsingModels && slots >= 5 ? 0.3f : 0f;
            for (int i = 0; i < visible.Count; i++)
            {
                var p = visible[i].transform.localPosition;
                visible[i].transform.localPosition = new Vector3(shift + (i - (slots - 1) / 2f) * spacing, p.y, p.z);
                if (UsingModels || spacing < 2f) visible[i].labelHeight = LabelRowHeight(i, slots);
                visible[i].counterSpan = spacing;
            }
            if (RiceCounter != null)
            {
                int i = slots - 1 - (Drinks != null ? 1 : 0) - (Gulaman != null ? 1 : 0);   // rice, then the drinks at the very end
                var p = RiceCounter.transform.localPosition;
                RiceCounter.transform.localPosition = new Vector3(shift + (i - (slots - 1) / 2f) * spacing, p.y, p.z);
                RiceCounter.labelHeight = UsingModels || spacing < 2f ? LabelRowHeight(i, slots) : 0.35f;
                RiceCounter.counterSpan = spacing;
            }
            int di = slots - (Drinks != null ? 1 : 0) - (Gulaman != null ? 1 : 0);
            foreach (var ds in new[] { Drinks, Gulaman })
            {
                if (ds == null) continue;
                int i = di++;
                var p = ds.transform.localPosition;
                ds.transform.localPosition = new Vector3(shift + (i - (slots - 1) / 2f) * spacing, p.y, p.z);
                ds.labelHeight = UsingModels || spacing < 2f ? LabelRowHeight(i, slots) : 0.35f;
                ds.counterSpan = spacing;
            }
            // Crowded counter (many dishes unlocked): shrink everything a little so the trays don't overlap.
            float fit = UsingModels ? Mathf.Clamp(spacing / 1.15f, 0.5f, 1f) : 1f;   // always a gap between neighbours
            foreach (var t in visible) Juice.SetRestingScale(t, Vector3.one * fit);
            if (RiceCounter != null) Juice.SetRestingScale(RiceCounter, Vector3.one * fit);
            if (Drinks != null) Juice.SetRestingScale(Drinks, Vector3.one * fit);
            if (Gulaman != null) Juice.SetRestingScale(Gulaman, Vector3.one * fit);
        }

        GameObject tierShelf;

        /// <summary>
        /// Counter in two tiers, kept clear of the spot where customers order, with each kind of food in its own row
        /// so it's easy to tell apart:
        ///  - FRONT row (low, vendor's side, tags under it): the ULAM trays, side by side.
        ///  - BACK row (raised steel step, tags above it): KANIN and the DRINKS, nearest the customer.
        /// If there are more ulam than fit in the front row, the extra ones go on the back row after the drinks.
        /// Everything stays left of the side buttons in the counter view.
        /// </summary>
        void ArrangeTiers(System.Collections.Generic.List<DishTray> visible)
        {
            var side = new System.Collections.Generic.List<Component>();   // rice and drinks
            if (RiceCounter != null) side.Add(RiceCounter);
            if (Drinks != null) side.Add(Drinks);
            if (Gulaman != null) side.Add(Gulaman);
            int d = visible.Count, slots = d + side.Count;
            if (slots == 0) return;

            // Keep clear: from a little outside the ordering spots (the 2nd spot too, if bought) to the cashier.
            var gm = GameManager.Instance;
            int spots = gm != null && gm.Data != null ? gm.Data.ServingSpots : 1;
            float foodStand = CustomerSlotX - 1.6f;
            float gapEdge = foodStand - (spots - 1) * SlotSpacing - 0.62f;   // trays go from here away from the customer
            const float farEdge = -2.25f;                                    // beyond this the counter view's side buttons cover it
            float room = gapEdge - farEdge;
            int maxCols = Mathf.Max(1, Mathf.FloorToInt(room / 0.8f));      // narrower than this and the tags get cramped

            int front = Mathf.Min(d, Mathf.Max(maxCols, (slots + 1) / 2));     // front row: as many ulam as fit, or half of a full counter
            int back = side.Count + (d - front);
            int cols = Mathf.Max(1, Mathf.Max(front, back));
            float spacing = Mathf.Min(1.15f, room / cols);
            float fit = Mathf.Clamp(spacing / 1.15f, 0.5f, 1f) * 0.86f;      // two rows: a bit smaller so they fit front to back
            const float zLow = -2.57f + 0.27f, zHigh = -2.57f - 0.3f, rise = 0.24f;
            float baseY = trayOrder.Count > 0 ? trayOrder[0].transform.localPosition.y : 0.94f;
            if (tierBaseY < 0f) tierBaseY = baseY; else baseY = tierBaseY;

            void Place(Component c, int col, bool high)
            {
                float x = gapEdge - spacing / 2f - col * spacing;
                c.transform.localPosition = new Vector3(x, baseY + (high ? rise : 0f), high ? zHigh : zLow);
                Juice.SetRestingScale(c, Vector3.one * fit);
                if (c is DishTray dt) { dt.counterSpan = spacing; dt.counterTagAbove = high; dt.labelHeight = high ? 1.0f : 0.35f; }
                else if (c is RiceCounter rc) { rc.counterSpan = spacing; rc.counterTagAbove = high; rc.labelHeight = high ? 1.0f : 0.35f; }
                else if (c is DrinkStation ds) { ds.counterSpan = spacing; ds.counterTagAbove = high; ds.labelHeight = high ? 1.0f : 0.35f; }
            }

            for (int i = 0; i < front; i++) Place(visible[i], i, false);                 // ulam, front row
            int bc = 0;
            foreach (var c in side) Place(c, bc++, true);                                 // rice + drinks, back row
            for (int i = front; i < d; i++) Place(visible[i], bc++, true);                // extra ulam after them

            // The steel step the back row stands on
            if (tierShelf == null)
            {
                tierShelf = Box("Counter upper tier", Vector3.zero, Vector3.one, new Color(0.78f, 0.79f, 0.82f), root);
                var col = tierShelf.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }
            tierShelf.SetActive(back > 0);
            if (back > 0)
            {
                float x0 = gapEdge - spacing / 2f, x1 = gapEdge - spacing / 2f - (back - 1) * spacing;
                float w = Mathf.Abs(x0 - x1) + spacing * 0.95f;
                tierShelf.transform.localPosition = new Vector3((x0 + x1) / 2f, baseY + rise / 2f - 0.02f, zHigh);
                tierShelf.transform.localScale = new Vector3(w, rise, 0.62f);
            }
        }

        float tierBaseY = -1f;

        // ---------------------------------------------------------------------
        Burner MakeBurner(string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root);
            go.transform.position = pos;
            Cylinder("Burner ring", go.transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.9f, 0.04f, 0.9f), new Color(0.15f, 0.15f, 0.15f));
            Cylinder("Kaldero", go.transform, new Vector3(0f, 0.45f, 0f), new Vector3(1.3f, 0.35f, 1.3f), new Color(0.6f, 0.6f, 0.62f));
            var contents = Cylinder("Laman", go.transform, new Vector3(0f, 0.82f, 0f), new Vector3(1.15f, 0.03f, 1.15f), Color.gray);
            Destroy(contents.GetComponent<Collider>());
            var burner = go.AddComponent<Burner>();
            burner.Init(contents.GetComponent<Renderer>());
            return burner;
        }

        /// <summary>Merienda on a tray: golden turon rolls, or banana cue sticks (caramelised saba on skewers).</summary>
        /// <summary>Restaurant dishes on a steel tray, made in code: crispy lechon kawali chunks with a dip of liver
        /// sauce, or kare-kare's peanut stew with oxtail rounds, pechay, sitaw and eggplant.</summary>
        GameObject BuildPremiumTray(Transform parent, RecipeDef r, float trayK)
        {
            var g = new GameObject(r.name + " food");
            g.transform.SetParent(parent, false);
            ModelLibrary.Spawn("Tray", g.transform, Vector3.zero, 180f, Vector3.one * trayK);
            GameObject P(PrimitiveType t, Vector3 pos, Vector3 scale, Color c, Vector3 euler = default)
            {
                var o = GameObject.CreatePrimitive(t);
                Destroy(o.GetComponent<Collider>());
                o.transform.SetParent(g.transform, false);
                o.transform.localPosition = pos;
                o.transform.localRotation = Quaternion.Euler(euler);
                o.transform.localScale = scale;
                o.GetComponent<Renderer>().material.color = c;
                return o;
            }
            // real meshes (the cooking pieces and PropMeshes); the code-made shapes below only if they're missing
            GameObject R(Mesh mesh, Vector3 pos, float s, Color c, Vector3 euler = default)
            {
                var o = P(PrimitiveType.Cube, pos, Vector3.one * s, c, euler);
                o.GetComponent<MeshFilter>().sharedMesh = mesh;
                return o;
            }
            bool real = PotContents.CookMesh("Ing_LiempoMeat") != null && ModelLibrary.Mesh("PropMeshes", "Mesh_SauceBowl") != null;
            if (real && r.id == "lechonkawali")
            {   // crispy chunks: golden meat and fat under puffed, crackling skin
                for (int k = 0; k < 8; k++)
                {
                    float x = -0.3f + (k % 4) * 0.17f, z = k < 4 ? -0.08f : 0.1f;
                    var e = new Vector3(0f, 25f * k + 90f, 0f);
                    var at = new Vector3(x, 0.09f, z);
                    R(PotContents.CookMesh("Ing_LiempoMeat"), at, 0.8f, new Color(0.88f, 0.66f, 0.42f), e).name = "Liempo";
                    R(PotContents.CookMesh("Ing_LiempoFat"), at, 0.8f, new Color(0.96f, 0.84f, 0.6f), e).name = "Fat";
                    R(PotContents.CookMesh("Ing_LiempoSkin"), at, 0.8f, new Color(0.72f, 0.4f, 0.14f), e).name = "Crackling";
                }
                R(ModelLibrary.Mesh("PropMeshes", "Mesh_SauceBowl"), new Vector3(0.32f, 0.1f, 0.17f), 1f, new Color(0.95f, 0.95f, 0.92f)).name = "Sauce bowl";
                R(ModelLibrary.Mesh("PropMeshes", "Mesh_SauceSurface"), new Vector3(0.32f, 0.118f, 0.17f), 1f, new Color(0.42f, 0.25f, 0.13f)).name = "Liver sauce";
                return g;
            }
            if (real)
            {   // kare-kare: thick peanut sauce, oxtail rounds, pechay, sitaw, eggplant
                R(ModelLibrary.Mesh("PropMeshes", "Mesh_SaucePool"), new Vector3(0f, 0.07f, 0f), 1f, new Color(0.86f, 0.5f, 0.2f)).name = "Peanut sauce (ink)";
                for (int k = 0; k < 4; k++)
                {
                    var at = new Vector3(-0.24f + k * 0.15f, 0.095f, (k % 2 == 0) ? -0.07f : 0.06f);
                    var e = new Vector3(0f, k * 40f, 0f);
                    R(PotContents.CookMesh("Ing_OxtailMeat"), at, 1f, new Color(0.45f, 0.22f, 0.12f), e).name = "Oxtail";
                    R(PotContents.CookMesh("Ing_OxtailBone"), at, 1f, new Color(0.96f, 0.93f, 0.84f), e).name = "Bone (ink)";
                    R(PotContents.CookMesh("Ing_OxtailMarrow"), at, 1f, new Color(0.62f, 0.36f, 0.24f), e).name = "Marrow";
                }
                for (int k = 0; k < 3; k++)
                {
                    var at = new Vector3(0.24f, 0.1f, -0.12f + k * 0.11f);
                    var e = new Vector3(0f, 30f * k + 90f, 0f);
                    R(PotContents.CookMesh("Ing_Pechay"), at, 1f, new Color(0.24f, 0.52f, 0.24f), e).name = "Pechay";
                    R(PotContents.CookMesh("Ing_PechayStem"), at, 1f, new Color(0.88f, 0.92f, 0.78f), e).name = "Pechay stem";
                }
                for (int k = 0; k < 4; k++)
                    R(PotContents.CookMesh("Ing_Sitaw"), new Vector3(-0.1f + k * 0.07f, 0.1f, 0.17f), 1.2f, new Color(0.45f, 0.72f, 0.3f), new Vector3(0f, 10f * k, 0f)).name = "Sitaw";
                for (int k = 0; k < 2; k++)
                {
                    var at = new Vector3(-0.31f + k * 0.1f, 0.095f, 0.16f);
                    R(PotContents.CookMesh("Ing_EggplantFlesh"), at, 1f, new Color(0.86f, 0.8f, 0.6f)).name = "Talong";
                    R(PotContents.CookMesh("Ing_EggplantSkin"), at, 1f, new Color(0.38f, 0.18f, 0.4f)).name = "Talong skin";
                }
                return g;
            }
            if (r.id == "lechonkawali")
            {
                var meat = new Color(0.9f, 0.74f, 0.55f);
                var skin = new Color(0.74f, 0.42f, 0.15f);
                for (int k = 0; k < 8; k++)
                {
                    float x = -0.3f + (k % 4) * 0.17f, z = k < 4 ? -0.08f : 0.1f;
                    var e = new Vector3(0f, 25f * k, 0f);
                    P(PrimitiveType.Cube, new Vector3(x, 0.08f, z), new Vector3(0.12f, 0.07f, 0.1f), meat, e).name = "Liempo";
                    P(PrimitiveType.Cube, new Vector3(x, 0.125f, z), new Vector3(0.125f, 0.03f, 0.105f), skin, e).name = "Crackling";
                }
                P(PrimitiveType.Cylinder, new Vector3(0.32f, 0.07f, 0.17f), new Vector3(0.13f, 0.03f, 0.13f), new Color(0.95f, 0.95f, 0.92f)).name = "Sauce bowl";
                P(PrimitiveType.Cylinder, new Vector3(0.32f, 0.1f, 0.17f), new Vector3(0.11f, 0.005f, 0.11f), new Color(0.42f, 0.25f, 0.13f)).name = "Liver sauce";
            }
            else
            {
                P(PrimitiveType.Cube, new Vector3(0f, 0.065f, 0f), new Vector3(0.7f, 0.03f, 0.44f), new Color(0.86f, 0.5f, 0.2f)).name = "Peanut sauce (ink)";
                for (int k = 0; k < 4; k++)
                {
                    var at = new Vector3(-0.24f + k * 0.15f, 0.09f, (k % 2 == 0) ? -0.07f : 0.06f);
                    P(PrimitiveType.Cylinder, at, new Vector3(0.12f, 0.03f, 0.12f), new Color(0.45f, 0.22f, 0.12f)).name = "Oxtail";
                    P(PrimitiveType.Cylinder, at + Vector3.up * 0.005f, new Vector3(0.05f, 0.03f, 0.05f), new Color(0.96f, 0.93f, 0.84f)).name = "Bone (ink)";
                }
                for (int k = 0; k < 3; k++)
                    P(PrimitiveType.Sphere, new Vector3(0.24f, 0.09f, -0.12f + k * 0.11f), new Vector3(0.14f, 0.03f, 0.09f), new Color(0.24f, 0.52f, 0.24f), new Vector3(0f, 30f * k, 0f)).name = "Pechay";
                for (int k = 0; k < 4; k++)
                    P(PrimitiveType.Capsule, new Vector3(-0.1f + k * 0.07f, 0.09f, 0.17f), new Vector3(0.025f, 0.09f, 0.025f), new Color(0.45f, 0.72f, 0.3f), new Vector3(0f, 10f * k, 90f)).name = "Sitaw";
                for (int k = 0; k < 2; k++)
                    P(PrimitiveType.Cylinder, new Vector3(-0.31f + k * 0.1f, 0.088f, 0.16f), new Vector3(0.08f, 0.012f, 0.08f), new Color(0.45f, 0.24f, 0.45f)).name = "Talong";
            }
            return g;
        }

        /// <summary>Tinola (broth, chicken, sayote, malunggay) or Bicol express (coconut sauce, pork, chilies) on a tray.</summary>
        GameObject BuildStewTray(Transform parent, RecipeDef r, float trayK)
        {
            var g = new GameObject(r.name + " food");
            g.transform.SetParent(parent, false);
            ModelLibrary.Spawn("Tray", g.transform, Vector3.zero, 180f, Vector3.one * trayK);
            void P(PrimitiveType t, string name, Vector3 pos, Vector3 scale, Color c, float yaw, float roll = 0f)
            {
                var o = GameObject.CreatePrimitive(t);
                o.name = name;
                Destroy(o.GetComponent<Collider>());
                o.transform.SetParent(g.transform, false);
                o.transform.localPosition = pos;
                o.transform.localRotation = Quaternion.Euler(0f, yaw, roll);
                o.transform.localScale = scale;
                o.GetComponent<Renderer>().material.color = c;
            }
            bool tinola = r.id == "tinola";
            if (r.id == "tortangtalong")
            {   // flat golden omelettes with the eggplant stem at one end
                for (int k = 0; k < 6; k++)
                {
                    var at = new Vector3(-0.22f + (k % 3) * 0.22f, 0.075f, k < 3 ? -0.1f : 0.1f);
                    P(PrimitiveType.Sphere, "Torta", at, new Vector3(0.19f, 0.045f, 0.12f), r.color, 20f);
                    P(PrimitiveType.Capsule, "Stem", at + new Vector3(0.09f, 0.015f, -0.035f), new Vector3(0.025f, 0.03f, 0.025f), new Color(0.3f, 0.2f, 0.32f), 20f, 90f);
                }
                return g;
            }
            P(PrimitiveType.Cube, "Sauce (ink)", new Vector3(0f, 0.065f, 0f), new Vector3(0.7f, 0.03f, 0.44f), r.color, 0f);
            for (int k = 0; k < 7; k++)
            {
                var at = new Vector3(-0.27f + (k % 4) * 0.18f, 0.095f, k < 4 ? -0.09f : 0.09f);
                if (tinola) P(PrimitiveType.Sphere, "Manok", at, new Vector3(0.13f, 0.08f, 0.1f), new Color(0.93f, 0.76f, 0.5f), 35f * k);
                else if (r.id == "caldereta") P(PrimitiveType.Cube, "Baka", at, new Vector3(0.1f, 0.07f, 0.09f), new Color(0.36f, 0.16f, 0.09f), 35f * k);
                else P(PrimitiveType.Cube, "Baboy", at, new Vector3(0.09f, 0.06f, 0.08f), new Color(0.78f, 0.5f, 0.36f), 35f * k);
            }
            for (int k = 0; k < 6; k++)
            {
                var at = new Vector3(-0.28f + k * 0.11f, 0.115f, k % 2 == 0 ? 0.13f : -0.01f);
                if (tinola)
                {
                    P(PrimitiveType.Cube, "Sayote", at, new Vector3(0.07f, 0.03f, 0.05f), new Color(0.72f, 0.86f, 0.55f), 50f * k);
                    P(PrimitiveType.Sphere, "Malunggay", at + new Vector3(0.05f, 0.015f, -0.12f), new Vector3(0.06f, 0.012f, 0.04f), new Color(0.18f, 0.45f, 0.18f), 70f * k);
                }
                else if (r.id == "caldereta") P(PrimitiveType.Cube, "Patatas", at, Vector3.one * 0.055f, k % 2 == 0 ? new Color(0.95f, 0.82f, 0.4f) : new Color(0.93f, 0.45f, 0.1f), 50f * k);
                else P(PrimitiveType.Capsule, "Sili", at, new Vector3(0.028f, 0.07f, 0.028f), new Color(k == 2 ? 0.8f : 0.28f, k == 2 ? 0.16f : 0.6f, 0.16f), 45f * k, 90f);
            }
            return g;
        }

        GameObject BuildSnackTray(Transform parent, RecipeDef r)
        {
            var g = new GameObject(r.name + " food");
            g.transform.SetParent(parent, false);
            var gold = new Color(0.86f, 0.58f, 0.22f);
            var caramel = new Color(0.62f, 0.32f, 0.12f);
            if (r.id == "pancit")
            {   // a heap of noodles with carrot bits
                for (int k = 0; k < 46; k++)
                {
                    var o = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    o.name = "Pancit";
                    Destroy(o.GetComponent<Collider>());
                    o.transform.SetParent(g.transform, false);
                    o.transform.localPosition = new Vector3(-0.28f + (k * 37 % 57) / 100f, 0.07f + (k % 4) * 0.012f, -0.15f + (k * 23 % 31) / 100f);
                    o.transform.localRotation = Quaternion.Euler(0f, k * 47f, 90f);
                    bool carrot = k % 9 == 0;
                    o.transform.localScale = carrot ? new Vector3(0.025f, 0.03f, 0.025f) : new Vector3(0.018f, 0.085f, 0.018f);
                    o.GetComponent<Renderer>().material.color = carrot ? new Color(0.93f, 0.45f, 0.1f) : r.color;
                }
                return g;
            }
            Mesh turonM = PotContents.CookMesh("Ing_Turon"), sabaM = PotContents.CookMesh("Ing_Saba"), stickM = ModelLibrary.Mesh("PropMeshes", "Mesh_Skewer");
            if (turonM != null && sabaM != null && stickM != null)
            {
                GameObject R(Mesh mesh, Vector3 pos, float sc, Color c, Vector3 euler)
                {
                    var o = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(o.GetComponent<Collider>());
                    o.GetComponent<MeshFilter>().sharedMesh = mesh;
                    o.transform.SetParent(g.transform, false);
                    o.transform.localPosition = pos;
                    o.transform.localRotation = Quaternion.Euler(euler);
                    o.transform.localScale = Vector3.one * sc;
                    o.GetComponent<Renderer>().material.color = c;
                    return o;
                }
                for (int k = 0; k < 6; k++)
                {
                    float x = -0.32f + (k % 3) * 0.32f, z = k < 3 ? -0.1f : 0.12f;
                    if (r.id == "turon")
                        R(turonM, new Vector3(x, 0.1f, z), 1.15f, k % 2 == 0 ? gold : new Color(0.8f, 0.5f, 0.18f), new Vector3(0f, 90f + 15f * (k - 2), 0f)).name = "Turon";
                    else
                    {   // banana cue: two caramelised saba on a bamboo stick
                        for (int b = 0; b < 2; b++)
                            R(sabaM, new Vector3(x - 0.06f + b * 0.12f, 0.085f, z), 1.55f, caramel, new Vector3(0f, b * 180f, 0f)).name = "Saba";
                        R(stickM, new Vector3(x, 0.09f, z), 1f, new Color(0.86f, 0.75f, 0.55f), Vector3.zero).name = "Stick (ink)";
                    }
                }
                return g;
            }
            for (int k = 0; k < 6; k++)
            {
                float x = -0.32f + (k % 3) * 0.32f, z = k < 3 ? -0.1f : 0.12f;
                if (r.id == "turon")
                {
                    var roll = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    roll.name = "Turon";
                    Destroy(roll.GetComponent<Collider>());
                    roll.transform.SetParent(g.transform, false);
                    roll.transform.localPosition = new Vector3(x, 0.09f, z);
                    roll.transform.localRotation = Quaternion.Euler(0f, 15f * (k - 2), 90f);
                    roll.transform.localScale = new Vector3(0.1f, 0.13f, 0.1f);
                    roll.GetComponent<Renderer>().material.color = k % 2 == 0 ? gold : new Color(0.8f, 0.5f, 0.18f);
                }
                else
                {
                    for (int b = 0; b < 2; b++)
                    {
                        var banana = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        banana.name = "Saba";
                        Destroy(banana.GetComponent<Collider>());
                        banana.transform.SetParent(g.transform, false);
                        banana.transform.localPosition = new Vector3(x - 0.06f + b * 0.12f, 0.08f, z);
                        banana.transform.localScale = new Vector3(0.11f, 0.08f, 0.19f);
                        banana.GetComponent<Renderer>().material.color = caramel;
                    }
                    var stick = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    stick.name = "Stick (ink)";
                    Destroy(stick.GetComponent<Collider>());
                    stick.transform.SetParent(g.transform, false);
                    stick.transform.localPosition = new Vector3(x, 0.085f, z);
                    stick.transform.localScale = new Vector3(0.36f, 0.012f, 0.012f);
                    stick.GetComponent<Renderer>().material.color = new Color(0.86f, 0.75f, 0.55f);
                }
            }
            return g;
        }

        /// <summary>Drinks on the counter, two separate spots: a red crate of softdrink bottles and a jug of sago't gulaman
        /// (the counter layout places each one like a tray).</summary>
        void BuildDrinkStation(Vector3 localPos, float k)
        {
            // each spot: a root the counter layout moves and scales, with the model inside at size k
            var sodaRoot = new GameObject("Softdrinks on counter").transform;
            sodaRoot.SetParent(root, false);
            sodaRoot.localPosition = localPos + new Vector3(-0.3f * k, 0f, 0f);
            var soda = new GameObject("Softdrinks").transform;
            soda.SetParent(sodaRoot, false);
            soda.localScale = Vector3.one * k;
            if (ModelLibrary.Spawn("Prop_SodaCrate", soda, Vector3.zero, 0f, Vector3.one) == null)
            {
                NoCollider(Box("Crate", Vector3.zero, Vector3.one, new Color(0.85f, 0.2f, 0.18f), soda), new Vector3(0f, 0.07f, 0f), new Vector3(0.4f, 0.14f, 0.3f));
                NoCollider(Box("Crate rim", Vector3.zero, Vector3.one, new Color(0.95f, 0.95f, 0.9f), soda), new Vector3(0f, 0.145f, -0.151f), new Vector3(0.4f, 0.025f, 0.01f));
            }
            var bottles = new GameObject("Bottles");
            bottles.transform.SetParent(soda, false);
            for (int bx = 0; bx < 3; bx++)
                for (int bz = 0; bz < 2; bz++)
                {
                    if (ModelLibrary.Spawn("Prop_SodaBottle", bottles.transform, new Vector3(-0.12f + bx * 0.12f, 0.09f, -0.065f + bz * 0.13f), bx * 40f, Vector3.one) != null) continue;
                    var b = Cylinder("Bottle", bottles.transform, new Vector3(-0.12f + bx * 0.12f, 0.2f, -0.065f + bz * 0.13f), new Vector3(0.075f, 0.1f, 0.075f), new Color(0.32f, 0.16f, 0.08f));
                    Destroy(b.GetComponent<Collider>());
                    var cap = Cylinder("Cap", bottles.transform, new Vector3(-0.12f + bx * 0.12f, 0.31f, -0.065f + bz * 0.13f), new Vector3(0.04f, 0.012f, 0.04f), new Color(0.9f, 0.15f, 0.12f));
                    Destroy(cap.GetComponent<Collider>());
                }
            var sc = soda.gameObject.AddComponent<BoxCollider>();
            sc.center = new Vector3(0f, 0.17f, 0f); sc.size = new Vector3(0.46f, 0.4f, 0.4f);

            var jugRoot = new GameObject("Gulaman on counter").transform;
            jugRoot.SetParent(root, false);
            jugRoot.localPosition = localPos + new Vector3(0.3f * k, 0f, 0f);
            var jug = new GameObject("Gulaman").transform;
            jug.SetParent(jugRoot, false);
            jug.localScale = Vector3.one * k;
            bool jugModel = ModelLibrary.Spawn("Prop_Jug", jug, Vector3.zero, 0f, Vector3.one) != null;
            if (!jugModel)
            {
                var body = Cylinder("Jug (empty)", jug, new Vector3(0f, 0.16f, 0f), new Vector3(0.22f, 0.16f, 0.22f), new Color(0.82f, 0.88f, 0.9f));
                Destroy(body.GetComponent<Collider>());
            }
            var drink = new GameObject("Gulaman drink");
            drink.transform.SetParent(jug, false);
            if (jugModel && ModelLibrary.Spawn("Prop_JugDrink", drink.transform, Vector3.zero, 0f, Vector3.one) != null) { }
            else
            {
            var liquid = Cylinder("Liquid", drink.transform, new Vector3(0f, 0.15f, 0f), new Vector3(0.235f, 0.145f, 0.235f), new Color(0.62f, 0.3f, 0.2f));
            Destroy(liquid.GetComponent<Collider>());
            for (int s = 0; s < 4; s++)   // sago pearls / gulaman cubes on top
            {
                var pearl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                pearl.name = "Sago";
                pearl.transform.SetParent(drink.transform, false);
                pearl.transform.localPosition = new Vector3(Mathf.Cos(s * 1.6f) * 0.06f, 0.3f, Mathf.Sin(s * 1.6f) * 0.06f);
                pearl.transform.localScale = Vector3.one * 0.035f;
                pearl.GetComponent<Renderer>().material.color = s % 2 == 0 ? new Color(0.95f, 0.93f, 0.88f) : new Color(0.25f, 0.5f, 0.3f);
                Destroy(pearl.GetComponent<Collider>());
            }
            if (!jugModel)
            {
                var lid = Cylinder("Lid", jug, new Vector3(0f, 0.33f, 0f), new Vector3(0.16f, 0.015f, 0.16f), new Color(0.98f, 0.98f, 0.98f));
                Destroy(lid.GetComponent<Collider>());
            }
            }
            var jc = jug.gameObject.AddComponent<BoxCollider>();
            jc.center = new Vector3(0f, 0.17f, 0f); jc.size = new Vector3(0.36f, 0.4f, 0.4f);

            Drinks = sodaRoot.gameObject.AddComponent<DrinkStation>();
            Drinks.Init(GameDatabase.SoftdrinksId, bottles, soda);
            Gulaman = jugRoot.gameObject.AddComponent<DrinkStation>();
            Gulaman.Init(GameDatabase.GulamanId, drink, jug);
        }

        GameObject NoCollider(GameObject g, Vector3 localPos, Vector3 scale)
        {
            Destroy(g.GetComponent<Collider>());
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            return g;
        }

        /// <summary>Small wooden cashier table with a till, where customers order and pay.</summary>
        void BuildCashier(Vector3 p)
        {
            const float top = 0.84f;
            if (ModelLibrary.Spawn("Prop_CashierTable", root, p, 0f, Vector3.one) == null)
            {
                var desk = Box("Cashier table", p + new Vector3(0f, top / 2f, 0f), new Vector3(1.1f, top, 0.7f), Wood);
                Destroy(desk.GetComponent<Collider>());
            }
            if (ModelLibrary.Spawn("Prop_CashRegister", root, p + new Vector3(0.42f, top, 0.12f), 0f, Vector3.one) == null)
            {
                var till = Box("Cash register", p + new Vector3(0.42f, top + 0.11f, 0.12f), new Vector3(0.22f, 0.22f, 0.28f), new Color(0.36f, 0.38f, 0.44f));
                Destroy(till.GetComponent<Collider>());
                var screen = Box("Register screen", p + new Vector3(0.42f, top + 0.28f, 0.05f), new Vector3(0.2f, 0.12f, 0.03f), new Color(0.45f, 0.8f, 0.6f));
                Destroy(screen.GetComponent<Collider>());
            }
            // Open cash drawer in the middle of the table; change tray at the customer's edge.
            Drawer = new GameObject("Cash drawer").AddComponent<CashDrawer>();
            Drawer.transform.SetParent(root, false);
            Drawer.Build(p + new Vector3(-0.1f, top, 0.07f), p + new Vector3(-0.1f, top + 0.008f, -0.27f));
            // Take-out packs you can see: a stack of food boxes and a paper bag in front of the register.
            if (Packs != null) Destroy(Packs.gameObject);
            Packs = new GameObject("Take-out packs").AddComponent<TakeoutPacks>();
            Packs.transform.SetParent(root, false);
            Packs.Build(p + new Vector3(0.42f, top, -0.18f));
        }

        /// <summary>The visible stack of take-out packs on the cashier table (model layout only).</summary>
        public TakeoutPacks Packs { get; private set; }

        /// <summary>The cashier's cash drawer (model layout only; null in the simple layout).</summary>
        public CashDrawer Drawer { get; private set; }

        GameObject Box(string name, Vector3 pos, Vector3 scale, Color c, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent != null ? parent : root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().material.color = c;
            BlenderPieces.Apply(go);   // the detailed Blender mesh for this piece, if there is one
            return go;
        }

        GameObject Cylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().material.color = c;
            return go;
        }

        static void AddSignText(Transform parent, string text)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) return;
            var go = new GameObject("Sign text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            go.transform.localScale = new Vector3(1f / 8f, 1f, 1f) * 0.1f;
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = 1f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.6f, 0.1f, 0.1f);
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }
    }

    /// <summary>The bodega's swinging door: opens (into the room) while you, a staff member or a delivery rider is
    /// near the doorway, with a creak, and swings shut a moment after.</summary>
    public class StorageDoor : MonoBehaviour
    {
        Vector3 doorway;
        float reach, angle, openUntil;
        bool wasOpen;
        float nextScan;
        readonly System.Collections.Generic.List<Object> walkers = new System.Collections.Generic.List<Object>();

        public bool IsOpen => Mathf.Abs(angle) > Mathf.Abs(openAngle) * 0.5f;

        float baseYaw, openAngle = -95f;
        /// <summary>The door's other face (seen from the kitchen): shown only while the door is shut.</summary>
        public GameObject hideWhenOpen;
        bool quiet;
        public void Init(Vector3 doorwayCentre, float width, float yaw, float open, bool silent = false)
        {
            quiet = silent;
            baseYaw = yaw;
            openAngle = open;
            doorway = doorwayCentre;
            reach = width * 0.5f + 0.9f;
        }

        void Update()
        {
            if (Time.time >= nextScan)
            {   // who could walk through: your avatar, the staff, delivery riders (rescanned now and then)
                nextScan = Time.time + 0.5f;
                walkers.Clear();
                var gm = GameManager.Instance;
                if (gm != null && gm.Builder != null && gm.Builder.Owner != null) walkers.Add(gm.Builder.Owner.transform);
                foreach (var w in FindObjectsByType<StaffWorker>()) walkers.Add(w.transform);
                foreach (var r in FindObjectsByType<DeliveryRun>()) walkers.Add(r);   // the rider who walks in (not the run's anchor)
            }
            foreach (var w in walkers)
            {
                var t = w is DeliveryRun run ? run.Walker : w as Transform;
                if (t == null) continue;
                Vector3 d = t.position - doorway;
                d.y = 0f;
                if (d.magnitude < reach) { openUntil = Time.time + 0.8f; break; }
            }
            bool open = Time.time < openUntil;
            if (open != wasOpen) { wasOpen = open; if (!quiet) Sfx.Play("tap", 0.25f); }   // one creak per door, not per leaf
            angle = Mathf.MoveTowards(angle, open ? openAngle : 0f, (open ? 320f : 200f) * Time.deltaTime);
            transform.localRotation = Quaternion.Euler(0f, baseYaw + angle, 0f);
            if (hideWhenOpen != null) hideWhenOpen.SetActive(Mathf.Abs(angle) < 4f);
        }
    }
}
