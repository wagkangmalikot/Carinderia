using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>A chair at a monobloc table where a dine-in customer can sit and eat.</summary>
    public class Seat
    {
        public Vector3 position;        // chair's floor point
        public float yaw;               // facing the table
        public Vector3 tableCenter;
        public List<Vector3> approach;  // waypoints from the walking lane to the chair
        public Customer occupant;
        public GameObject plate;
        public bool dirty;

        public bool Free => occupant == null && !dirty;

        public Vector3 Forward
        {
            get
            {
                Vector3 f = tableCenter - position;
                f.y = 0f;
                return f.normalized;
            }
        }
    }
}
