using System;
using System.Collections.Generic;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// One delivery: the scooter rides in along the street and parks by the bodega, the rider
    /// hops off and carries the box inside, puts it down (onDrop), walks back and rides away.
    /// Uses scaled time, so it pauses with the game.
    /// </summary>
    public class DeliveryRun : MonoBehaviour
    {
        enum Step { RideIn, Honk, WalkIn, Drop, WalkOut, RideOut, Done }

        const float BikeSpeed = 7f;
        const float WalkSpeed = 2.2f;

        public Action onDrop;
        public string modelName = "Rider";
        public Action onDone;
        public float dropPause = 0.35f;     // how long they stand at the drop spot
        public string dropClip;             // e.g. "Place" while handing over / collecting
        public bool Dropped { get; private set; }
        /// <summary>Called once when they reach the drop spot (before the pause).</summary>
        public Action onArrive;
        /// <summary>While this returns true they keep standing at the drop spot (e.g. talking in a story scene).</summary>
        public Func<bool> hold;
        public bool Arrived { get; private set; }

        Transform bike, seatedRider, walker, walkerVisual, carried;
        /// <summary>The rider while walking (to and from the bodega); null while on the scooter.</summary>
        public Transform Walker => walker != null && walker.gameObject.activeInHierarchy ? walker : null;
        CharacterAnimator anim;
        Vector3 bikeStart, bikePark;
        List<Vector3> walkIn, walkOut;
        int waypoint;
        Step step;
        float wait;

        public void Init(Transform bikeT, Transform seatedRiderT, Transform walkerT, Transform walkerVisualT, Transform carriedBox,
                         Vector3 start, Vector3 park, List<Vector3> pathIn)
        {
            bike = bikeT; seatedRider = seatedRiderT; walker = walkerT; walkerVisual = walkerVisualT; carried = carriedBox;
            if (walkerVisual != null && walkerVisual.childCount > 0)
                anim = CharacterAnimator.Attach(walkerVisual.GetChild(0).gameObject, modelName, carriedBox != null ? "Carry" : "Walk");
            bikeStart = start; bikePark = park;
            walkIn = pathIn;
            walkOut = new List<Vector3>(pathIn);
            walkOut.Reverse();
            walkOut.RemoveAt(0);                       // already standing at the drop spot; ends beside the scooter

            bike.position = bikeStart;
            Face(bike, bikePark - bikeStart);
            walker.gameObject.SetActive(false);
            step = Step.RideIn;
            Sfx.Play("moto");
        }

        void Update()
        {
            float dt = Time.deltaTime;
            switch (step)
            {
                case Step.RideIn:
                    if (Move(bike, bikePark, BikeSpeed * dt, false))
                    {
                        step = Step.Honk;
                        wait = 0.5f;
                        Sfx.Play("horn");
                    }
                    break;

                case Step.Honk:
                    if ((wait -= dt) > 0f) break;
                    if (seatedRider != null) seatedRider.gameObject.SetActive(false);   // hops off
                    walker.position = walkIn[0];
                    walker.gameObject.SetActive(true);
                    if (carried != null) carried.gameObject.SetActive(true);
                    waypoint = 1;
                    step = Step.WalkIn;
                    break;

                case Step.WalkIn:
                    if (FollowPath(walkIn, dt))
                    {
                        step = Step.Drop; wait = dropPause;
                        Arrived = true;
                        onArrive?.Invoke();
                        if (dropClip != null) walker.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);   // face the counter
                        if (anim != null && dropClip != null) anim.Play(dropClip);
                    }
                    break;

                case Step.Drop:
                    if ((wait -= dt) > 0f) break;
                    if (hold != null && hold()) break;
                    if (carried != null) carried.gameObject.SetActive(false);
                    if (anim != null && dropClip == "Place") anim.Play("Cheer", 0.15f);   // a little wave goodbye
                    Dropped = true;
                    onDrop?.Invoke();
                    waypoint = 0;
                    step = Step.WalkOut;
                    break;

                case Step.WalkOut:
                    if (FollowPath(walkOut, dt))
                    {
                        walker.gameObject.SetActive(false);                              // back on the scooter
                        if (seatedRider != null) seatedRider.gameObject.SetActive(true);
                        Face(bike, bikeStart - bikePark);
                        Sfx.Play("moto");
                        step = Step.RideOut;
                    }
                    break;

                case Step.RideOut:
                    if (Move(bike, bikeStart, BikeSpeed * dt, false))
                    {
                        step = Step.Done;
                        onDone?.Invoke();
                        Destroy(gameObject);
                    }
                    break;
            }
        }

        bool FollowPath(List<Vector3> path, float dt)
        {
            if (waypoint >= path.Count) return true;
            bool reached = Move(walker, path[waypoint], WalkSpeed * dt, true);
            if (anim != null)
                anim.Play(carried != null && carried.gameObject.activeSelf ? "Carry" : "Walk");
            else if (walkerVisual != null)
                walkerVisual.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 12f)) * 0.06f, 0f);
            if (reached) waypoint++;
            return waypoint >= path.Count;
        }

        static bool Move(Transform t, Vector3 target, float step, bool turn)
        {
            Vector3 d = target - t.position;
            d.y = 0f;
            if (turn && d.sqrMagnitude > 0.0001f)
                t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), 0.25f);
            t.position = Vector3.MoveTowards(t.position, target, step);
            return (t.position - target).sqrMagnitude < 0.0004f;
        }

        static void Face(Transform t, Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
    }
}
