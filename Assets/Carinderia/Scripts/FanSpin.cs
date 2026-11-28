using UnityEngine;

namespace Carinderia
{
    /// <summary>Spins the electric fan blades. If they wobble instead of spinning, change the axis.</summary>
    public class FanSpin : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward;
        public float degreesPerSecond = 720f;

        void Update() => transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
