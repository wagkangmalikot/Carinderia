#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Editor-only preview helper (Play mode): turns the current game into a full restaurant so the restaurant look
    /// can be checked, and jumps the camera between views. It first switches saving to a separate file
    /// (claude_preview_save.json), so your real save is never changed. Safe to delete.
    /// </summary>
    static class ClaudeRestoPreview
    {
        const string PreviewSave = "claude_preview_save.json";

        static GameManager Gm()
        {
            if (!Application.isPlaying) { Debug.LogWarning("[Preview] Enter Play mode first."); return null; }
            var gm = GameManager.Instance;
            if (gm == null) Debug.LogWarning("[Preview] No GameManager yet.");
            else GameManager.SaveFileName = PreviewSave;   // never touch the real save
            return gm;
        }

        [MenuItem("Kain Na/Claude Preview/1 Continue to stall")]
        static void Continue() { var gm = Gm(); if (gm != null) gm.Test_ContinueFromMenu(); }

        [MenuItem("Kain Na/Claude Preview/2 Make restaurant (all upgrades)")]
        static void MakeRestaurant()
        {
            var gm = Gm();
            if (gm == null) return;
            var d = gm.Data;
            d.renovated = true; d.diningExt = true; d.kitchenExt = true; d.restaurant = true;
            d.burners = Mathf.Max(d.burners, 3); d.hasFan = true; d.extraTable = true;
            gm.Builder.ApplyUpgrades(d);
            var m = typeof(GameManager).GetMethod("InitCameraViews", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (m != null) m.Invoke(gm, null);
            Debug.Log("[Preview] Restaurant on (saving to " + PreviewSave + ")");
        }

        [MenuItem("Kain Na/Claude Preview/3 Undo restaurant")]
        static void UndoRestaurant()
        {
            var gm = Gm();
            if (gm == null) return;
            gm.Data.restaurant = false;
            gm.Builder.ApplyUpgrades(gm.Data);
            var m = typeof(GameManager).GetMethod("InitCameraViews", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (m != null) m.Invoke(gm, null);
        }

        [MenuItem("Kain Na/Claude Preview/View Overview")] static void V0() => View(CameraView.Overview);
        [MenuItem("Kain Na/Claude Preview/View Counter")] static void V1() => View(CameraView.Counter);
        [MenuItem("Kain Na/Claude Preview/View Kitchen")] static void V2() => View(CameraView.Kitchen);
        [MenuItem("Kain Na/Claude Preview/View Dining")] static void V3() => View(CameraView.Dining);

        static void View(CameraView v) { var gm = Gm(); if (gm != null && gm.Rig != null) gm.Rig.SetView(v, true); }
    }
}
#endif
