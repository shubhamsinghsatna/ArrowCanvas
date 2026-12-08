using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArrowCanvas.EditorTools
{
    /// <summary>
    /// The game's shaders are URP-only. If the project is opened without a render pipeline asset assigned (fresh
    /// clone, first open after adding URP), builds would strip the arrows and render them magenta. This assigns the
    /// project's URP asset automatically after every script reload when none is set.
    /// </summary>
    [InitializeOnLoad]
    internal static class RenderPipelineAutoSetup
    {
        static RenderPipelineAutoSetup() => EditorApplication.delayCall += EnsureAssignedOnLoad;

        private static void EnsureAssignedOnLoad() => EnsureAssigned();

        /// <summary>Returns true when a render pipeline asset is (now) assigned.</summary>
        public static bool EnsureAssigned()
        {
#if ARROWCANVAS_URP
            if (GraphicsSettings.defaultRenderPipeline != null) return true;
            Debug.Log("[Setup] No render pipeline assigned; configuring the project's URP asset.");
            ProjectSetup.ConfigureRenderPipeline();
            return GraphicsSettings.defaultRenderPipeline != null;
#else
            return true; // Built-In pipeline project: nothing to assign
#endif
        }
    }
}
