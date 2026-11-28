using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Builds the carinderia at runtime, so the scene can be empty.
    /// - If the Blender models are in Resources/CarinderiaModels, it builds with them (BuildWithModels).
    /// - Otherwise it builds the gray box out of primitives (BuildGrayBox).
    /// Camera is south (-Z) looking north: back wall and kitchen at +Z, counter and customers at -Z.
    /// </summary>
    public class StallBuilder : MonoBehaviour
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

        Transform root;
        GameObject fan, sign;
        float traySpacing = 1.15f;
        float counterMaxHalfWidth = 2.1f;   // trays + rice bowl must fit on the counter
        public RiceCounter RiceCounter { get; private set; }
        readonly System.Collections.Generic.List<DishTray> trayOrder = new System.Collections.Generic.List<DishTray>();
        readonly System.Collections.Generic.List<GameObject> thirdBurnerObjects = new System.Collections.Generic.List<GameObject>();

        static readonly Color Wood = new Color(0.55f, 0.38f, 0.22f);
        static readonly Color Concrete = new Color(0.62f, 0.62f, 0.6f);
        static readonly Color Street = new Color(0.62f, 0.64f, 0.69f);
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
            Seats.Clear();
            Tables.Clear();
            RiceCounter = null;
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
                KitchenFocus = new Vector3(0.25f, 1.3f, 2.2f); KitchenHalfWidth = 4.6f;   // wide enough that the stoves clear the side buttons KitchenEdgeZ = 1.2f;
                CounterFocus = new Vector3(1.3f, 1.2f, -3.6f);  CounterHalfWidth = 3.9f; CounterEdgeZ = -2.0f;   // focus between trays and cashier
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
            cam.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.74f, 0.88f, 0.96f);   // soft pastel sky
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
            light.intensity = 1.05f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.45f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.66f, 0.64f, 0.62f);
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
            Box("Ground", new Vector3(0f, -0.05f, -2f), new Vector3(40f, 0.1f, 30f), new Color(0.88f, 0.86f, 0.81f));
            Box("Street", new Vector3(0f, -0.04f, -6.0f), new Vector3(40f, 0.1f, 3.4f), Street);

            // Stall shell (roof hidden so the camera sees inside)
            var stall = ModelLibrary.Spawn("CarinderiaStall", root, Vector3.zero, 180f, Vector3.one);
            var roof = ModelLibrary.FindDeep(stall.transform, "Roof");
            if (roof != null) roof.gameObject.SetActive(false);
            var signT = ModelLibrary.FindDeep(stall.transform, "TarpSign");
            sign = signT != null ? signT.gameObject : null;

            // Counter + ulam trays
            ModelLibrary.Spawn("DisplayCounter", root, new Vector3(0f, floor, -2.6f), 180f, new Vector3(1.75f, 1f, 1.6f));
            BuildCashier(CashierSpot);
            int n = GameDatabase.Recipes.Count;
            for (int i = 0; i < n; i++)
            {
                var recipe = GameDatabase.Recipes[i];
                var trayRoot = new GameObject("Tray " + recipe.name);
                trayRoot.transform.SetParent(root, false);
                trayRoot.transform.localPosition = new Vector3((i - (n - 1) / 2f) * 1.15f, floor + 0.94f, -2.57f);
                var empty = ModelLibrary.Spawn("Tray", trayRoot.transform, Vector3.zero, 180f, Vector3.one * trayK);
                string foodModel = i < DishTrayModels.Length ? DishTrayModels[i] : "Tray_Adobo";
                var full = ModelLibrary.Spawn(foodModel, trayRoot.transform, Vector3.zero, 180f, Vector3.one * trayK) ?? empty;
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

            // Kitchen: two work tables, stove A (2 burners), stove B (3rd burner upgrade), rice pot, LPG
            Vector3 tableScale = new Vector3(2f, 1f, 1.6f);
            ModelLibrary.Spawn("WorkTable", root, new Vector3(-2.1f, floor, 2.2f), 180f, tableScale);
            ModelLibrary.Spawn("WorkTable", root, new Vector3(1.6f, floor, 2.2f), 180f, tableScale);
            float tableTop = floor + 0.8f;
            float potY = tableTop + 0.16f * K;
            ModelLibrary.Spawn("GasStove", root, new Vector3(-2.1f, tableTop, 2.2f), 180f, kScale);
            var stoveB = ModelLibrary.Spawn("GasStove", root, new Vector3(0.95f, tableTop, 2.2f), 180f, kScale);
            ModelLibrary.Spawn("LPGTank", root, new Vector3(3.5f, floor, 2.4f), 180f, Vector3.one * 1.3f);

            gm.Burners.Add(MakeModelBurner("Kalan 1", new Vector3(-2.6f, potY, 2.24f), 0.65f));
            gm.Burners.Add(MakeModelBurner("Kalan 2", new Vector3(-1.6f, potY, 2.24f), 0.65f));
            var b3 = MakeModelBurner("Kalan 3", new Vector3(0.45f, potY, 2.24f), 0.65f);
            gm.Burners.Add(b3);
            thirdBurnerObjects.Add(b3.gameObject);
            if (stoveB != null) thirdBurnerObjects.Add(stoveB);

            var riceRoot = new GameObject("Rice pot");
            riceRoot.transform.SetParent(root, false);
            riceRoot.transform.localPosition = new Vector3(2.6f, tableTop, 2.2f);
            var ricePot = ModelLibrary.Spawn("RicePot", riceRoot.transform, Vector3.zero, 180f, kScale);
            var kanin = ModelLibrary.FindDeep(ricePot.transform, "Kanin");
            var lid = ModelLibrary.FindDeep(ricePot.transform, "Lid");
            ModelLibrary.AddBoundsCollider(riceRoot, 1.2f);
            gm.RicePot = riceRoot.AddComponent<RicePot>();
            gm.RicePot.labelHeight = 0.65f;   // zoomed out uses chips, so labels no longer need staggering
            gm.RicePot.Init(kanin != null ? kanin.GetComponent<Renderer>() : null, lid != null ? lid.gameObject : null);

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

            // Upgrade props
            fan = ModelLibrary.Spawn("ElectricFan", root, new Vector3(3.4f, floor, 0.9f), 310f, Vector3.one);
            if (fan != null)
            {
                var blades = ModelLibrary.FindDeep(fan.transform, "FanBlades");
                if (blades != null) blades.gameObject.AddComponent<FanSpin>();
            }
        }

        void AddSeat(Vector3 pos, Vector3 table)
        {
            Vector3 d = table - pos;
            float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            ModelLibrary.Spawn("MonoblocChair", root, pos, yaw, Vector3.one);

            var seat = new Seat { position = pos, yaw = yaw, tableCenter = table, approach = new System.Collections.Generic.List<Vector3>() };
            seat.table = Tables.Find(t => (t.center - table).sqrMagnitude < 0.01f);
            if (seat.table != null) seat.table.seats.Add(seat);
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
                if (!s.Free) continue;
                float d = (s.position - c.transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best != null) best.occupant = c;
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

        public System.Collections.Generic.List<Vector3> PathToSeat(Vector3 from, Seat seat)
        {
            float gx = seat.position.x < 0f ? -gapX : gapX;
            var path = new System.Collections.Generic.List<Vector3>
            {
                new Vector3(gx, from.y, from.z),        // along the counter front to the gap
                new Vector3(gx, floorY, laneZ),          // into the stall
            };
            path.AddRange(seat.approach);
            path.Add(seat.position);
            return path;
        }

        public System.Collections.Generic.List<Vector3> PathFromSeat(Seat seat, Vector3 exit)
        {
            float gx = seat.position.x < 0f ? -gapX : gapX;
            var path = new System.Collections.Generic.List<Vector3>();
            for (int i = seat.approach.Count - 1; i >= 0; i--) path.Add(seat.approach[i]);
            path.Add(new Vector3(gx, floorY, laneZ));
            path.Add(new Vector3(gx, 0f, StreetZ));
            path.Add(exit);
            return path;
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
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(1.3f, 0.5f, 1.1f);   // generous tap target over the whole tabletop
            go.AddComponent<Tappable>().onTap = () => GameManager.Instance.WipeTable(t);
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
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.9f, 0.5f, 0.9f);
            go.AddComponent<Tappable>().onTap = () => GameManager.Instance.SweepLitter(go);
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
            // Front: low wall with a doorway so the camera can see inside.
            float door = 1.1f;
            float leftW = (cx - door / 2f) - minX, rightW = maxX - (cx + door / 2f);
            Box("Bodega front L", new Vector3(minX + leftW / 2f, 0.5f, minZ), new Vector3(leftW, 1f, 0.12f), wall);
            Box("Bodega front R", new Vector3(maxX - rightW / 2f, 0.5f, minZ), new Vector3(rightW, 1f, 0.12f), wall);
            Box("Bodega trim", new Vector3(cx, 1.02f, minZ), new Vector3(w, 0.06f, 0.14f), trim);
            // Shelf with rice sacks and bottles along the back wall (decor).
            Box("Shelf", new Vector3(cx, 0.9f, maxZ - 0.3f), new Vector3(w - 0.4f, 0.05f, 0.45f), new Color(0.78f, 0.58f, 0.40f));
            Box("Shelf top", new Vector3(cx, 1.5f, maxZ - 0.3f), new Vector3(w - 0.4f, 0.05f, 0.45f), new Color(0.78f, 0.58f, 0.40f));
            for (int i = 0; i < 3; i++)
            {
                Box("Rice sack", new Vector3(minX + 0.45f + i * 0.5f, floor + 0.3f, maxZ - 0.35f), new Vector3(0.42f, 0.6f, 0.32f), new Color(0.95f, 0.93f, 0.85f));
                Box("Bottles", new Vector3(minX + 0.5f + i * 0.7f, 1.06f, maxZ - 0.3f), new Vector3(0.3f, 0.28f, 0.12f), new Color(0.2f, 0.12f, 0.06f));
            }

            // Drop spots for delivery boxes (3 x 3), leaving the doorway clear.
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                    boxSlots.Add(new Vector3(minX + w * (col + 0.5f) / 3f, floor, minZ + 1.5f + row * 0.75f));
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
            foreach (var t in Tables)
            {
                int plates = t.DirtyPlates;
                string text = null;
                if (gm.CompactLabels)
                {
                    if (plates > 0) gm.WorldChip(t.center + Vector3.up * 1.0f, "table", plates.ToString(), UiKit.Teal);
                    else if (t.stained) gm.WorldChip(t.center + Vector3.up * 1.0f, "broom", null, UiKit.Teal);
                    continue;
                }
                if (plates > 0) text = Lang.T("Ligpitin ang pinggan", "Clear plates") + (plates > 1 ? " x" + plates : "") + "\n(tap)";
                else if (t.stained) text = Lang.T("Punasan ang mesa", "Wipe table") + "\n(tap)";
                if (text != null) gm.WorldLabel(t.center + Vector3.up * 1.3f, text, 130f, true);
            }
            foreach (var l in LitterItems)
                if (gm.CompactLabels) gm.WorldChip(l.transform.position + Vector3.up * 0.4f, "broom", null, UiKit.Orange);
                else gm.WorldLabel(l.transform.position + Vector3.up * 0.55f, Lang.T("Walisin", "Sweep"), 80f, true);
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

        public void ApplyUpgrades(SaveData d)
        {
            foreach (var go in thirdBurnerObjects) if (go != null) go.SetActive(d.burners >= 3);
            if (fan != null) fan.SetActive(d.hasFan);
            if (sign != null) sign.SetActive(d.hasSignage);
            ArrangeTrays();
            SyncStaff(d);
        }

        // ---- Staff ----------------------------------------------------------------------------
        readonly System.Collections.Generic.Dictionary<StaffRole, StaffWorker> staff = new System.Collections.Generic.Dictionary<StaffRole, StaffWorker>();
        public StaffWorker GetStaff(StaffRole role) => staff.TryGetValue(role, out var w) && w != null ? w : null;

        void SyncStaff(SaveData d)
        {
            SetStaff(StaffRole.Cleaner, d.staffCleaner);
            SetStaff(StaffRole.Stocker, d.staffStocker);
            SetStaff(StaffRole.Cook, d.staffCook);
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
            if (!(UsingModels && ModelLibrary.Spawn("Staff_" + role, visual, Vector3.zero, 0f, Vector3.one) != null))
            {
                var body = Box("Staff body", Vector3.zero, Vector3.one, role == StaffRole.Cleaner ? new Color(0.2f, 0.62f, 0.62f)
                               : role == StaffRole.Stocker ? new Color(0.3f, 0.62f, 0.28f) : Color.white, visual);
                body.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                body.transform.localScale = new Vector3(0.4f, 1.7f, 0.3f);
                Destroy(body.GetComponent<Collider>());
            }
            var worker = go.AddComponent<StaffWorker>();
            worker.Init(role, StaffHome(role), visual);
            staff[role] = worker;
        }

        Vector3 StaffHome(StaffRole role)
        {
            switch (role)
            {
                case StaffRole.Cleaner:   // beside the dining tables, out of the walking lane
                    return UsingModels ? new Vector3(3.1f, floorY, -0.6f) : new Vector3(5.2f, 0f, -0.8f);
                case StaffRole.Stocker:   // just inside the bodega door
                    return new Vector3((StorageMinX + StorageMaxX) / 2f + 0.75f, UsingModels ? floorY : 0f, StorageMinZ + 0.55f);
                default:                  // in front of the rice pot
                    return RicePotSpot;
            }
        }

        Vector3 RicePotSpot => UsingModels ? new Vector3(2.6f, floorY, 1.45f) : new Vector3(4.4f, 0f, 0.8f);

        public void DrawStaffLabels()
        {
            foreach (var w in staff.Values) if (w != null) w.DrawLabel();
        }

        /// <summary>Show only the trays of unlocked recipes, centered on the counter.</summary>
        void ArrangeTrays()
        {
            var gm = GameManager.Instance;
            var visible = new System.Collections.Generic.List<DishTray>();
            foreach (var t in trayOrder)
            {
                bool on = gm != null && gm.IsUnlocked(t.Recipe.id);
                t.gameObject.SetActive(on);
                if (on) visible.Add(t);
            }
            // Ulam trays first, rice bowl at the end, all centred and squeezed to fit the counter.
            int slots = visible.Count + (RiceCounter != null ? 1 : 0);
            float spacing = slots > 1 ? Mathf.Min(traySpacing, (UsingModels ? counterMaxHalfWidth * 2f : 10f) / (slots - 1)) : traySpacing;
            for (int i = 0; i < visible.Count; i++)
            {
                var p = visible[i].transform.localPosition;
                visible[i].transform.localPosition = new Vector3((i - (slots - 1) / 2f) * spacing, p.y, p.z);
                if (UsingModels || spacing < 2f) visible[i].labelHeight = i % 2 == 0 ? 0.35f : 1.3f;
            }
            if (RiceCounter != null)
            {
                int i = slots - 1;
                var p = RiceCounter.transform.localPosition;
                RiceCounter.transform.localPosition = new Vector3((i - (slots - 1) / 2f) * spacing, p.y, p.z);
                RiceCounter.labelHeight = (UsingModels || spacing < 2f) && i % 2 == 1 ? 1.3f : 0.35f;
            }
        }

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

        /// <summary>Small wooden cashier table with a till, where customers order and pay.</summary>
        void BuildCashier(Vector3 p)
        {
            const float top = 0.84f;
            var desk = Box("Cashier table", p + new Vector3(0f, top / 2f, 0f), new Vector3(1.1f, top, 0.7f), Wood);
            Destroy(desk.GetComponent<Collider>());
            var till = Box("Cash register", p + new Vector3(0.42f, top + 0.11f, 0.12f), new Vector3(0.22f, 0.22f, 0.28f), new Color(0.36f, 0.38f, 0.44f));
            Destroy(till.GetComponent<Collider>());
            var screen = Box("Register screen", p + new Vector3(0.42f, top + 0.28f, 0.05f), new Vector3(0.2f, 0.12f, 0.03f), new Color(0.45f, 0.8f, 0.6f));
            Destroy(screen.GetComponent<Collider>());
            // Open cash drawer in the middle of the table; change tray at the customer's edge.
            Drawer = new GameObject("Cash drawer").AddComponent<CashDrawer>();
            Drawer.transform.SetParent(root, false);
            Drawer.Build(p + new Vector3(-0.1f, top, 0.07f), p + new Vector3(-0.1f, top + 0.008f, -0.27f));
        }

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
}
