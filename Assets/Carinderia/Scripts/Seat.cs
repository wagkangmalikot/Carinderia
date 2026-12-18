using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>A monobloc table. Eating leaves crumbs/sauce (stained) that must be wiped.</summary>
    public class DiningTable
    {
        public Vector3 center;
        public bool stained;
        public GameObject stain;
        public readonly List<Seat> seats = new List<Seat>();
        public int DirtyPlates { get { int n = 0; foreach (var s in seats) if (s.dirty) n++; return n; } }
    }

    /// <summary>A chair at a monobloc table where a dine-in customer can sit and eat.</summary>
    public class Seat
    {
        public Vector3 position;        // chair's floor point
        public float yaw;               // facing the table
        public Vector3 tableCenter;
        public List<Vector3> approach;  // waypoints from the walking lane to the chair
        public Customer occupant;
        public GameObject plate;
        public bool dirty;              // a used plate is still on the table
        public DiningTable table;
        public float doorX;             // x of the entrance diners use (main dining door or the annex front)
        public bool annex;              // in the dining extension (outside the stall's right wall)
        public bool upstairs;           // in the restaurant's 2nd-floor function room (StallBuilder.Wing.cs)

        // A seat can be offered when nobody is on it, its plate is gone and its table is wiped.
        public bool locked;             // part of an upgrade not bought yet (the extra table)
        public bool Free => !locked && occupant == null && !dirty && (table == null || !table.stained);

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
