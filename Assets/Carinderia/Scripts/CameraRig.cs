using UnityEngine;

namespace Carinderia
{
    public enum CameraView { Overview, Kitchen, Dining, Counter, Storage, Cashier, Hall, Upstairs }

    /// <summary>
    /// Smoothly moves the orthographic camera between the whole-stall view and three close-ups:
    /// the kitchen (stoves + rice pot), the dining tables (plates, wiping, sweeping) and the
    /// counter (food trays + customers' faces).
    /// </summary>
    public class CameraRig : MonoBehaviour
    {
        public CameraView View { get; private set; } = CameraView.Overview;

        // Which part of the stall a world point belongs to (set from the stall layout).
        public float KitchenEdgeZ = 1.2f;   // z at or above this = kitchen
        public float CounterEdgeZ = -2.0f;  // z at or below this = counter / customers

        // Bodega outside the left wall (x/z box).
        public float StorageMinX = -99f, StorageMaxX = -98f, StorageMinZ, StorageMaxZ;

        // Restaurant dining hall (left wing) and its 2nd-floor function room (StallBuilder.Wing.cs).
        public float HallMinX = -99f, HallMaxX = -98f, HallMinZ, HallMaxZ;
        public float UpstairsY = 99f;   // above this height (over the hall) = the function room

        public CameraView AreaOf(Vector3 p)
        {
            bool overHall = p.x >= HallMinX - 0.4f && p.x <= HallMaxX + 0.1f && p.z >= HallMinZ - 0.4f && p.z <= HallMaxZ + 0.3f;
            if (overHall && p.y > UpstairsY) return CameraView.Upstairs;
            if (overHall) return CameraView.Hall;
            if (p.x <= StorageMaxX + 0.1f && p.x >= StorageMinX - 0.3f && p.z >= StorageMinZ - 0.02f && p.z <= StorageMaxZ + 0.3f)
                return CameraView.Storage;
            return p.z >= KitchenEdgeZ ? CameraView.Kitchen : p.z <= CounterEdgeZ ? CameraView.Counter : CameraView.Dining;
        }

        /// <summary>You can only cook, serve or clean in the area you are zoomed into.</summary>
        public bool CanInteract(Vector3 p) => View != CameraView.Overview && AreaOf(p) == (View == CameraView.Cashier ? CameraView.Counter : View);

        struct Shot { public Vector3 pos; public Quaternion rot; public float size; public float near; public bool persp; public Vector3 focus; public float pitch, yaw, clip; public Vector3 shift; }

        // Close-ups use a perspective lens from an angle (things look solid and 3D); the whole-stall overview stays a
        // flat map. Between the two the projection blends, so the zoom is smooth.
        const float Fov = 34f;
        float perspBlend;   // 0 = orthographic, 1 = perspective

        Camera cam;
        Shot overview, kitchen, dining, counter, storage, cashier, hall, upstairs, target;
        bool hasHall, hasUpstairs;
        bool hasCashier;
        bool hasOverviewAngle;
        Quaternion overviewRot;
        float overviewNear;

        /// <summary>Close-up looking down at the cash drawer (with the customer just behind it), used while paying.</summary>
        public void SetCashierShot(Vector3 focus, float size)
        {
            cashier = AimPersp(focus, 50f, size, 180f, 1.2f);
            hasCashier = true;
        }

        public bool HasCashierShot => hasCashier;
        const float Distance = 20f;   // how far back the camera sits along its view direction
        const float Smooth = 7f;      // higher = snappier

        /// <summary>Call after the stall is built. Focus points are where each close-up centres.</summary>
        public void Init(Camera camera, Vector3 kitchenFocus, Vector3 diningFocus, Vector3 counterFocus,
                         float kitchenSize, float diningSize, float counterSize, Vector3 storageFocus, float storageSize,
                         Vector3? overviewPos = null, float overviewSize = 0f)
        {
            cam = camera;
            // The overview's angle and near plane come from the camera as the stall left it, the first time only:
            // a later Init (the store grew) may run while zoomed in, so it reuses them.
            if (!hasOverviewAngle) { overviewRot = cam.transform.rotation; overviewNear = cam.nearClipPlane; hasOverviewAngle = true; }
            overview = new Shot { pos = overviewPos ?? cam.transform.position, rot = overviewRot,
                                  size = overviewSize > 0f ? overviewSize : cam.orthographicSize, near = overviewNear };
            // Close-ups from a lower, turned angle (not straight down) so the stall reads as 3D.
            kitchen = AimPersp(kitchenFocus, 40f, kitchenSize, -18f);   // into the pots, from the side a little
            dining = AimPersp(diningFocus, 42f, diningSize, 22f);       // across the tables: chairs and table tops in 3D
            // Counter: the vendor's view. Camera behind the counter looking out to the street, so you see
            // the food trays up close and the customers' faces. The near plane starts just behind the
            // counter so the kitchen, dining tables and back wall don't block the shot.
            // Customers order at the cashier beside the display case, so a low angle sees their faces head-on.
            counter = AimPersp(counterFocus, 22f, counterSize, 180f, 1.7f);
            // Bodega: a lower, straighter look through the doorway, aimed further back and a little higher, so the
            // shelves, rice sacks and delivery boxes fill the screen (the old steep shot was mostly empty floor).
            storage = AimPersp(storageFocus + new Vector3(0f, 0.2f, 0.2f), 36f, storageSize * 0.8f, 0f, 1.1f);   // boxes mid-screen, shelves above; the bodega's front wall (and its door) is clipped away
            View = CameraView.Overview;
            target = overview;
        }

        /// <summary>The restaurant's dining hall and function room close-ups (call after Init; off = not built).</summary>
        public void SetHallViews(bool hallOn, Vector3 hallFocus, float hallSize, bool upOn, Vector3 upFocus, float upSize)
        {
            hasHall = hallOn; hasUpstairs = upOn;
            if (hallOn) hall = AimPersp(hallFocus, 42f, hallSize, 22f);
            if (upOn) upstairs = AimPersp(upFocus, 46f, upSize, 22f);
        }

        public bool HasHall => hasHall;
        public bool HasUpstairs => hasUpstairs;

        /// <summary>Perspective close-up framed like an orthographic one of this size (same height at the focus).
        /// clipBehindFocus &gt; 0: the near plane sits that far in front of the focus (hides what's behind the counter).</summary>
        static Shot AimPersp(Vector3 focus, float pitch, float size, float yaw = 0f, float clipBehindFocus = 0f)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 forward = rot * Vector3.forward;
            float d = size / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            float near = clipBehindFocus > 0f ? Mathf.Max(0.3f, d - clipBehindFocus) : 0.3f;
            return new Shot { pos = focus - forward * d, rot = rot, size = size, near = near, persp = true,
                              focus = focus, pitch = pitch, yaw = yaw, clip = clipBehindFocus };
        }

        static Shot Aim(Vector3 focus, float pitch, float size, float yaw = 0f, float near = 0.3f)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 forward = rot * Vector3.forward;
            return new Shot { pos = focus - forward * Distance, rot = rot, size = size, near = near };
        }

        /// <summary>True when looking out from behind the counter (customers face the camera).</summary>
        public bool FacingCustomers => View == CameraView.Counter || View == CameraView.Cashier;

        public void SetView(CameraView v, bool instant = false)
        {
            if (cam == null) return;
            if (v != View) Sfx.Play("tap", 0.5f);
            View = v;
            panOffset = Vector3.zero; yawOffset = 0f; zoomMul = 1f;
            target = v == CameraView.Kitchen ? kitchen : v == CameraView.Dining ? dining : v == CameraView.Counter ? counter
                   : v == CameraView.Storage ? storage : v == CameraView.Cashier ? (hasCashier ? cashier : counter)
                   : v == CameraView.Hall ? (hasHall ? hall : dining) : v == CameraView.Upstairs ? (hasUpstairs ? upstairs : dining) : overview;
            baseShot = target;
            if (instant) Apply(1f);
        }

        /// <summary>A close-up on one spot (the morning jobs). The spot lands at screen point ndc (-1..1, +y up)
        /// instead of the middle, so a panel can cover the rest of the screen without hiding it.</summary>
        public void SetTaskShot(CameraView area, Vector3 focus, float pitch, float yaw, float size, Vector2 ndc, float clipBehindFocus = 0f)
        {
            if (cam == null) return;
            View = area;
            panOffset = Vector3.zero; yawOffset = 0f; zoomMul = 1f;
            var s = AimPersp(focus, pitch, size, yaw, clipBehindFocus);
            s.shift = s.rot * new Vector3(-ndc.x * size * cam.aspect, -ndc.y * size, 0f);
            s.pos += s.shift;
            target = s;
            baseShot = s;
        }

        // ---- Free look in the close-ups: drag to move around, two fingers (or right mouse) to turn, pinch / wheel to zoom.
        Shot baseShot;
        Vector3 panOffset;
        float yawOffset, zoomMul = 1f;
        Vector2 lastPointer, lastTouch0, lastTouch1;
        bool dragging, twoFinger;
        float dragMoved;
        public const float PanRadius = 2.6f, MaxYaw = 55f;
        public bool FreeLookOn => cam != null && baseShot.persp && View != CameraView.Cashier;
        /// <summary>True while (or just after) the player dragged the view, so the release isn't a tap.</summary>
        public bool WasDrag => dragMoved > 14f;

        /// <summary>Called each frame by the game; canStart = the press began over the 3D world (not a button).</summary>
        public void UpdateFreeLook(bool canStart)
        {
            if (Input.GetMouseButtonDown(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)) dragMoved = 0f;
            if (!FreeLookOn) { dragging = false; return; }
            float scale = 1f / Mathf.Max(1f, Screen.height / 720f);
            // two fingers: turn + pinch (phones)
            if (Input.touchCount >= 2)
            {
                Vector2 a = Input.GetTouch(0).position, b = Input.GetTouch(1).position;
                if (!twoFinger) { twoFinger = true; lastTouch0 = a; lastTouch1 = b; dragMoved = 999f; }
                else
                {
                    Vector2 d0 = lastTouch1 - lastTouch0, d1 = b - a;
                    yawOffset = Mathf.Clamp(yawOffset - Vector2.SignedAngle(d0, d1), -MaxYaw, MaxYaw);
                    if (d0.magnitude > 10f) zoomMul = Mathf.Clamp(zoomMul * d0.magnitude / Mathf.Max(10f, d1.magnitude), 0.6f, 1.5f);
                    lastTouch0 = a; lastTouch1 = b;
                }
                dragging = false;
                Rebuild();
                return;
            }
            twoFinger = false;
            // mouse wheel zoom, right-drag turn (editor / PC)
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f && canStart) { zoomMul = Mathf.Clamp(zoomMul * (1f - wheel * 0.1f), 0.6f, 1.5f); Rebuild(); }
            if (Input.GetMouseButton(1) && Input.touchCount == 0)
            {
                if (Input.GetMouseButtonDown(1)) lastPointer = Input.mousePosition;
                Vector2 m = Input.mousePosition;
                yawOffset = Mathf.Clamp(yawOffset + (m.x - lastPointer.x) * 0.25f, -MaxYaw, MaxYaw);
                lastPointer = m;
                Rebuild();
                return;
            }
            // one finger / left mouse: drag the ground under the finger
            if (!TapInput.Pointer(out Vector2 pos, out bool down, out bool held, out bool up)) return;
            if (down) { dragging = canStart; lastPointer = pos; dragMoved = 0f; }
            else if (held && dragging)
            {
                dragMoved += (pos - lastPointer).magnitude * scale;
                if (dragMoved > 14f && GroundPoint(lastPointer, out Vector3 g0) && GroundPoint(pos, out Vector3 g1))
                {
                    var delta = g0 - g1; delta.y = 0f;
                    panOffset = Vector3.ClampMagnitude(panOffset + delta, PanRadius * zoomMul);
                    Rebuild();
                }
                lastPointer = pos;
            }
            if (up) dragging = false;
        }

        bool GroundPoint(Vector2 screen, out Vector3 p)
        {
            var ray = cam.ScreenPointToRay(screen);
            if (new Plane(Vector3.up, new Vector3(0f, baseShot.focus.y, 0f)).Raycast(ray, out float t)) { p = ray.GetPoint(t); return true; }
            p = default; return false;
        }

        void Rebuild()
        {
            var b = baseShot;
            Quaternion rot = Quaternion.Euler(b.pitch, b.yaw + yawOffset, 0f);
            Vector3 forward = rot * Vector3.forward;
            float size = b.size * zoomMul;
            float d = size / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            Vector3 focus = b.focus + panOffset;
            float near = b.clip > 0f ? Mathf.Max(0.3f, d - b.clip) : 0.3f;
            target = new Shot { pos = focus - forward * d + b.shift, rot = rot, size = size, near = near, persp = true,
                                focus = b.focus, pitch = b.pitch, yaw = b.yaw, clip = b.clip, shift = b.shift };
        }

        /// <summary>
        /// From the whole-stall view, a tap zooms into that area (kitchen / dining / counter / bodega).
        /// Once zoomed in, empty taps do nothing: use the Zoom out button.
        /// </summary>
        public void ZoomToward(Vector3 worldPoint)
        {
            if (View == CameraView.Overview) SetView(AreaOf(worldPoint));
        }

        public bool Settled => cam == null || (Mathf.Abs(cam.orthographicSize - target.size) < 0.01f && perspBlend == (target.persp ? 1f : 0f));

        void LateUpdate()
        {
            if (cam == null) return;
            Apply(1f - Mathf.Exp(-(dragging || twoFinger ? 20f : Smooth) * Time.unscaledDeltaTime));
        }

        void Apply(float k)
        {
            var t = cam.transform;
            t.position = Vector3.Lerp(t.position, target.pos, k);
            t.rotation = Quaternion.Slerp(t.rotation, target.rot, k);
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, target.size, k);
            cam.nearClipPlane = Mathf.Lerp(cam.nearClipPlane, target.near, k);
            cam.fieldOfView = Fov;

            float goal = target.persp ? 1f : 0f;
            perspBlend = k >= 1f ? goal : Mathf.Lerp(perspBlend, goal, k);
            if (Mathf.Abs(perspBlend - goal) < 0.01f) perspBlend = goal;
            if (perspBlend <= 0f || perspBlend >= 1f)
            {
                bool ortho = perspBlend <= 0f;
                if (cam.orthographic != ortho) cam.orthographic = ortho;
                cam.ResetProjectionMatrix();
                return;
            }
            // mid-zoom: blend the two lenses so the change from map to 3D close-up is smooth
            float aspect = cam.aspect, size = cam.orthographicSize, n = cam.nearClipPlane, f = cam.farClipPlane;
            Matrix4x4 o = Matrix4x4.Ortho(-size * aspect, size * aspect, -size, size, n, f);
            Matrix4x4 p = Matrix4x4.Perspective(Fov, aspect, n, f);
            Matrix4x4 m = new Matrix4x4();
            float b = perspBlend * perspBlend * (3f - 2f * perspBlend);
            for (int i = 0; i < 16; i++) m[i] = Mathf.Lerp(o[i], p[i], b);
            cam.projectionMatrix = m;
        }

        /// <summary>True when the camera is drawing a 3D (perspective) close-up.</summary>
        public bool Perspective => cam != null && !cam.orthographic;
    }
}
