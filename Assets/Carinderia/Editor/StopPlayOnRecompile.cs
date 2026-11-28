using UnityEditor;
using UnityEditor.Compilation;

namespace Carinderia.EditorTools
{
    /// <summary>
    /// If scripts change while the game is playing, stop Play mode first.
    /// Recompiling mid-play wipes the game's memory and causes errors in the labels.
    /// </summary>
    [InitializeOnLoad]
    static class StopPlayOnRecompile
    {
        static StopPlayOnRecompile()
        {
            CompilationPipeline.compilationStarted += _ =>
            {
                if (EditorApplication.isPlaying)
                {
                    UnityEngine.Debug.Log("[Carinderia] Scripts changed - stopping Play mode so they can reload cleanly.");
                    EditorApplication.isPlaying = false;
                }
            };
        }
    }
}
