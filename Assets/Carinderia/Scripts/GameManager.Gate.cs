using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Morning jobs in the 3D stall: each job's panel docks on the right and the camera zooms in on the real spot
    /// (the rolling door, the counter, the LPG tank, the cash drawer...) on the left, so you watch it happen there.
    /// Also keeps the rolling door and the SARADO / BUKAS sign (StallBuilder.Gate.cs) in step with the day.
    /// </summary>
    public partial class GameManager
    {
        float gateLiftShown = 1f;
        float signCarry;   // 0 sign on the floor .. 1 on the nail (set by the sign panel while you carry it)

        /// <summary>The morning job's panel: right side of the screen, under the top bar, leaving the left for the 3D view.</summary>
        public Rect TaskDockRect(float w, float minHeight = 0f)
        {
            float pw = Mathf.Clamp(w * 0.52f, Mathf.Min(680f, w - 30f), 760f);
            float top = M + TopH + 8f;
            if (minHeight > 0f) top = Mathf.Min(top, VirtualHeight - minHeight - 16f);
            return new Rect(w - pw - 16f, top, pw, VirtualHeight - top - 16f);
        }

        /// <summary>A morning job is up on screen (hands-on panel or the sweep/wipe screen): the HUD steps aside.</summary>
        bool TaskDocked => (openTaskActing && openTaskDoing != null) || ActiveModal == Modal.MiniGame;   // cooking docks the same way

        /// <summary>The camera close-up for a morning job, framed in the part of the screen the panel leaves free.</summary>
        void ApplyOpenTaskShot(string id, CameraView view, Vector3 stand, Vector3 face)
        {
            if (Rig == null || Builder == null) return;
            float fy = Builder.SinkSpot.y;
            Vector3 focus; float pitch, yaw, size;
            switch (id)
            {
                // Each shot looks from the side or across the counter, so you (standing at the job) don't block it.
                case "sweep": focus = stand + new Vector3(0.4f, 0.7f, 0f); pitch = 34f; yaw = 32f; size = 1.5f; break;
                case "wipe": focus = new Vector3(face.x, fy + 0.9f, -2.3f); pitch = 66f; yaw = 0f; size = 1.7f; break;
                case "trays": focus = new Vector3(face.x, fy + 0.9f, -2.4f); pitch = 66f; yaw = 0f; size = 1.8f; break;
                case "tables": focus = Vector3.Lerp(stand, face, 0.6f) + Vector3.up * 0.8f; pitch = 50f; yaw = 200f; size = 1.35f; break;
                case "gas": focus = Vector3.Lerp(stand, Builder.LpgTankPos, 0.55f) + Vector3.up * 0.6f; pitch = 64f; yaw = 0f; size = 1.5f; break;
                case "float": focus = new Vector3(Builder.CashierSpot.x, fy + 0.9f, Builder.CashierSpot.z + 0.3f); pitch = 74f; yaw = 0f; size = 1.3f; break;
                default:
                    if (Builder.HasGate) { focus = Builder.GateFocus; pitch = 15f; yaw = -18f; size = 1.35f; }
                    else { focus = stand + Vector3.up * 1f; pitch = 20f; yaw = 0f; size = 1.4f; }
                    break;
            }
            var dock = TaskDockRect(VW, IsChoreTask(id) ? 600f : 0f);
            var ndc = new Vector2(dock.x / Mathf.Max(1f, VW) - 1f, -dock.y / VirtualHeight);   // centre of the free area
            if (!IsKnownPanelTask(id) && Builder.HasGate) ndc = new Vector2(-0.05f, -0.12f);   // the door job is done on the 3D view itself
            Rig.SetTaskShot(view, focus, pitch, yaw, size, ndc);
        }

        /// <summary>Screen width in GUI units.</summary>
        public float ScreenWidth => VW;

        /// <summary>Paying: the whole customer, centred in the part of the screen left of the money column.</summary>
        public void ApplyPayShot(Customer c, float moneyWidth)
        {
            if (Rig == null || c == null) return;
            float middle = (VW - moneyWidth - 12f) / 2f;   // GUI x of the free area's centre
            float screenX = SafeRect.x + middle / Mathf.Max(1f, VW) * SafeRect.width;
            var ndc = new Vector2(screenX / Mathf.Max(1f, Screen.width) * 2f - 1f, -0.15f);
            Rig.SetTaskShot(CameraView.Cashier, c.transform.position + Vector3.up * 1f, 22f, 180f, 1.25f, ndc, 1.7f);
            Sfx.Play("tap", 0.5f);
        }

        /// <summary>Cooking: your avatar steps up to the stove and the camera zooms in on you and the pot, in the middle of
        /// the screen (the instructions are a slim strip on top, the ingredients a row at the bottom: CookingMiniGame).</summary>
        public void ApplyCookShot(Burner b)
        {
            if (Rig == null || Builder == null || b == null) return;
            Vector3 pot = b.transform.position;
            Vector3 stand = new Vector3(pot.x - 0.15f, Builder.SinkSpot.y, pot.z - 0.62f);
            if (Builder.Owner != null) Builder.Owner.Show(stand, new Vector3(pot.x, stand.y, pot.z), "Work", 0f);
            // close up, looking down into the kaldero from the far side (like a cooking show): you stand behind
            // the pot facing the camera, so your head never covers the food (PotContents). The back wall and
            // anything else nearer the camera than 0.75 m from the pot is clipped away.
            Vector3 focus = pot + Vector3.up * 0.2f;
            Rig.SetTaskShot(CameraView.Kitchen, focus, 60f, 180f, 0.62f, new Vector2(0f, -0.18f), 0.75f);
            cookShotOn = true;
            cookPot = b;
        }
        bool cookShotOn;
        Burner cookPot;
        /// <summary>The pot being cooked in, for the cooking screen (it projects the pot to the screen).</summary>
        public Burner CookPot => cookShotOn ? cookPot : null;

        // ---- your avatar outside of jobs: stands in the area you're looking at
        CameraView ownerArea = CameraView.Kitchen;
        void UpdateOwner()
        {
            var o = Builder != null ? Builder.Owner : null;
            if (o == null) return;
            if (Rig != null)
            {
                var v = Rig.View;
                if (v == CameraView.Kitchen || v == CameraView.Dining || v == CameraView.Counter || v == CameraView.Storage) ownerArea = v;
                else if (v == CameraView.Cashier) ownerArea = CameraView.Counter;
            }
            // the cash-drawer close-up is seen through your own eyes: don't stand in front of it
            o.SetVisible((Rig == null || Rig.View != CameraView.Cashier) && !cookShotOn);   // ...nor over the pot in the cooking close-up
            if (o.OnJob) return;
            Vector3 at = Builder.OwnerSpot(ownerArea, out Vector3 face);
            o.Wait(at, face);
        }

        /// <summary>Done cooking: back to the kitchen view, you step away from the stove.</summary>
        public void EndCookShot()
        {
            cookShotOn = false;
            if (Builder != null && Builder.Owner != null) Builder.Owner.Hide();
            if (Rig != null) Rig.SetView(CameraView.Kitchen);
        }

        /// <summary>Every frame: the rolling door is down and the sign leans on it until the "sign" job is done;
        /// while you do that job they follow the panel; at closing time the door comes down again.</summary>
        void UpdateGate()
        {
            if (cookShotOn && ActiveModal != Modal.MiniGame) EndCookShot();   // cooking was interrupted: step away
            if (Builder == null || !Builder.HasGate) return;
            bool doing = openTaskManual && openTaskDoing == "sign";
            bool morning = (CurrentPhase == Phase.Prep || CurrentPhase == Phase.Palengke) && NeedsOpeningChecklist && !OpenTaskDone("sign");
            bool night = CurrentPhase == Phase.Closing || CurrentPhase == Phase.Upgrades;
            float lift, carry, swing = 0f, flip;
            if (doing) { lift = signLift; carry = signHung ? 1f : signCarry; swing = signSwing; flip = signFlip; }
            else if (morning) { lift = 0f; carry = 0f; flip = 0f; }
            else if (night) { lift = 0f; carry = 1f; flip = 0f; }
            else { lift = 1f; carry = 1f; flip = 1f; }
            gateLiftShown = doing ? lift : Mathf.MoveTowards(gateLiftShown, lift, Time.unscaledDeltaTime * 0.7f);
            bool visible = doing || Rig == null || (Rig.View != CameraView.Counter && Rig.View != CameraView.Cashier);   // would block the counter close-ups
            Builder.SetGate(visible, gateLiftShown, carry, swing, flip, doing);
        }
    }
}
