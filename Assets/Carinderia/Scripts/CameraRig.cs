using UnityEngine;

namespace Carinderia
{
    public enum CameraView { Overview, Kitchen, Dining, Counter }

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

        public CameraView AreaOf(Vector3 p) =>
            p.z >= KitchenEdgeZ ? CameraView.Kitchen : p.z <= CounterEdgeZ ? CameraView.Counter : CameraView.Dining;

        /// <summary>You can only cook, serve or clean in the area you are zoomed into.</summary>
        public bool CanInteract(Vector3 p) => View != CameraView.Overview && AreaOf(p) == View;

        struct Shot { public Vector3 pos; public Quaternion rot; public float size; }

        Camera cam;
        Shot overview, kitchen, dining, counter, target;
        const float Distance = 20f;   // how far back the camera sits along its view direction
        const float Smooth = 7f;      // higher = snappier

        /// <summary>Call after the stall is built. Focus points are where each close-up centres.</summary>
        public void Init(Camera camera, Vector3 kitchenFocus, Vector3 diningFocus, Vector3 counterFocus,
                         float kitchenSize, float diningSize, float counterSize)
        {
            cam = camera;
            overview = new Shot { pos = cam.transform.position, rot = cam.transform.rotation, size = cam.orthographicSize };
            kitchen = Aim(kitchenFocus, 48f, kitchenSize);   // steeper: look down into the pots
            dining = Aim(diningFocus, 55f, diningSize);      // top-down-ish: see plates, table tops and the floor
            counter = Aim(counterFocus, 26f, counterSize);   // flatter: see faces and the food trays
            View = CameraView.Overview;
            target = overview;
        }

        static Shot Aim(Vector3 focus, float pitch, float size)
        {
            Quaternion rot = Quaternion.Euler(pitch, 0f, 0f);
            Vector3 forward = rot * Vector3.forward;
            return new Shot { pos = focus - forward * Distance, rot = rot, size = size };
        }

        public void SetView(CameraView v, bool instant = false)
        {
            if (cam == null) return;
            if (v != View) Sfx.Play("tap", 0.5f);
            View = v;
            target = v == CameraView.Kitchen ? kitchen : v == CameraView.Dining ? dining : v == CameraView.Counter ? counter : overview;
            if (instant) Apply(1f);
        }

        /// <summary>
        /// Tap on an empty spot: back = kitchen, middle = dining tables, front = counter.
        /// Tapping the area you are already zoomed into zooms back out.
        /// </summary>
        public void ZoomToward(Vector3 worldPoint)
        {
            CameraView area = AreaOf(worldPoint);
            SetView(View == area ? CameraView.Overview : area);
        }

        public bool Settled => cam == null || Mathf.Abs(cam.orthographicSize - target.size) < 0.01f;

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
        }
    }
}
