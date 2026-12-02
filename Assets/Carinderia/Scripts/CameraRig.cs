using UnityEngine;

namespace Carinderia
{
    public enum CameraView { Overview, Kitchen, Dining, Counter, Storage, Cashier }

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

        public CameraView AreaOf(Vector3 p)
        {
            if (p.x <= StorageMaxX + 0.1f && p.x >= StorageMinX - 0.3f && p.z >= StorageMinZ - 0.4f && p.z <= StorageMaxZ + 0.3f)
                return CameraView.Storage;
            return p.z >= KitchenEdgeZ ? CameraView.Kitchen : p.z <= CounterEdgeZ ? CameraView.Counter : CameraView.Dining;
        }

        /// <summary>You can only cook, serve or clean in the area you are zoomed into.</summary>
        public bool CanInteract(Vector3 p) => View != CameraView.Overview && AreaOf(p) == (View == CameraView.Cashier ? CameraView.Counter : View);

        struct Shot { public Vector3 pos; public Quaternion rot; public float size; public float near; public bool persp; }

        // Close-ups use a perspective lens from an angle (things look solid and 3D); the whole-stall overview stays a
        // flat map. Between the two the projection blends, so the zoom is smooth.
        const float Fov = 34f;
        float perspBlend;   // 0 = orthographic, 1 = perspective

        Camera cam;
        Shot overview, kitchen, dining, counter, storage, cashier, target;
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
            storage = AimPersp(storageFocus, 48f, storageSize, 20f);   // into the bodega over its low front wall
            View = CameraView.Overview;
            target = overview;
        }

        /// <summary>Perspective close-up framed like an orthographic one of this size (same height at the focus).
        /// clipBehindFocus &gt; 0: the near plane sits that far in front of the focus (hides what's behind the counter).</summary>
        static Shot AimPersp(Vector3 focus, float pitch, float size, float yaw = 0f, float clipBehindFocus = 0f)
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 forward = rot * Vector3.forward;
            float d = size / Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad);
            float near = clipBehindFocus > 0f ? Mathf.Max(0.3f, d - clipBehindFocus) : 0.3f;
            return new Shot { pos = focus - forward * d, rot = rot, size = size, near = near, persp = true };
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
            target = v == CameraView.Kitchen ? kitchen : v == CameraView.Dining ? dining : v == CameraView.Counter ? counter
                   : v == CameraView.Storage ? storage : v == CameraView.Cashier ? (hasCashier ? cashier : counter) : overview;
            if (instant) Apply(1f);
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
            Apply(1f - Mathf.Exp(-Smooth * Time.unscaledDeltaTime));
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
