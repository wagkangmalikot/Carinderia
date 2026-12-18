using UnityEngine;

namespace Carinderia
{
    /// <summary>
    /// Swaps the stall's plain building boxes (made in code) for detailed Blender meshes from PropMeshes.fbx
    /// (Tools/Blender/build_prop_meshes.py), by the object's name. Each keeps its own colour and material.
    ///  - "cube" meshes fill the same 1 x 1 x 1 box as Unity's cube, so the code's scale still fits.
    ///  - real-size meshes (street, sidewalk, curb, lot, ground) only replace a box of exactly that size; their
    ///    scale goes to 1 and the collider keeps the old size, so taps and raycasts behave the same.
    /// If PropMeshes.fbx is missing a mesh, the plain box simply stays.
    /// </summary>
    public static class BlenderPieces
    {
        // name prefix -> cube-space mesh (first match wins, so longer names come first)
        static readonly (string prefix, string mesh)[] Cube =
        {
            ("Floor tile", "Mesh_Tile"),
            ("Floor base", "Mesh_BevelBox"),
            ("Rolling door slat", "Mesh_Slat"),
            ("Rolling door rail", "Mesh_Rail"),
            ("Rolling door handle", "Mesh_Handle"),
            ("Rolling door", "Mesh_BevelBox"),
            ("Sign frame", "Mesh_Frame"),
            ("Sign nail", "Mesh_Knob"),
            ("Sign string", "Mesh_BevelBox"),
            ("Sign BUKAS", "Mesh_BevelBox"),
            ("Sign SARADO", "Mesh_BevelBox"),
            ("Plywood sign", "Mesh_Plank"),
            ("Plywood edge", "Mesh_Frame"),
            ("Bodega floor", "Mesh_FloorBoards"),
            ("Bodega trim", "Mesh_Trim"),
            ("Bodega", "Mesh_Wall"),
            ("Shelf", "Mesh_Board"),
            ("Counter upper tier", "Mesh_BevelBox"),
            ("Hugasan partition cap", "Mesh_BevelBox"),
            ("Hugasan partition", "Mesh_Wall"),
            ("Hugasan floor mat", "Mesh_Mat"),
            ("Main door panel", "Mesh_Inset"),
            ("Main door knob", "Mesh_Knob"),
            ("Main door jamb", "Mesh_Trim"),
            ("Main door head", "Mesh_Trim"),
            ("Main door leaf", "Mesh_BevelBox"),
            ("Main door hinge", "Mesh_BevelBox"),
            ("Main door step", "Mesh_BevelBox"),
            ("Door jamb", "Mesh_Trim"),
            ("Door head", "Mesh_Trim"),
            ("Lane dash", "Mesh_BevelBox"),
            ("Edge line", "Mesh_BevelBox"),
            ("Tablecloth drop", "Mesh_BevelBox"),
            ("Doorway", "Mesh_BevelBox"),
            ("Main doorway", "Mesh_BevelBox"),
        };

        // exact name + the box size it was made at -> real-size mesh
        static readonly (string name, Vector3 size, string mesh)[] Real =
        {
            ("Sidewalk", new Vector3(40f, 0.1f, 0.95f), "Mesh_Sidewalk40"),
            ("Curb", new Vector3(40f, 0.1f, 0.08f), "Mesh_Curb40"),
            ("Street", new Vector3(40f, 0.1f, 3.4f), "Mesh_Street40"),
            ("Stall lot", new Vector3(15f, 0.1f, 9.8f), "Mesh_Lot"),
            ("Ground", new Vector3(40f, 0.1f, 30f), "Mesh_Ground"),
        };

        /// <summary>Call right after a box is made and scaled (StallBuilder.Box / ABox).</summary>
        public static void Apply(GameObject go)
        {
            if (go == null) return;
            string n = go.name;
            if (n.StartsWith("Paver joint"))
            {   // the Blender sidewalk has its own joints between the pavers
                if (ModelLibrary.Mesh("PropMeshes", "Mesh_Sidewalk40") != null) go.SetActive(false);
                return;
            }
            foreach (var (name, size, mesh) in Real)
            {
                if (n != name || (go.transform.localScale - size).sqrMagnitude > 0.0001f) continue;
                var old = go.transform.localScale;
                if (!ModelLibrary.Swap(go, mesh)) return;
                go.transform.localScale = Vector3.one;
                var bc = go.GetComponent<BoxCollider>();
                if (bc != null) { bc.center = Vector3.zero; bc.size = old; }
                return;
            }
            foreach (var (prefix, mesh) in Cube)
                if (n.StartsWith(prefix)) { ModelLibrary.Swap(go, mesh); return; }
        }
    }
}
