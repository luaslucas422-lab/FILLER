using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Filler.EditorTools
{
    /// <summary>
    /// FILLER &gt; Setup URP for Quest
    /// Creates a Quest-friendly URP asset (Forward path so the PS1 shader gets flashlight lighting,
    /// no HDR, no MSAA, 0.8 render scale) and assigns it to Graphics + every Quality level.
    /// </summary>
    public static class FillerProjectSetup
    {
        const string Folder = "Assets/FILLER/Generated";

        [MenuItem("FILLER/Setup URP for Quest", priority = 0)]
        public static void SetupURP()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/FILLER", "Generated");

            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            renderer.renderingMode = RenderingMode.Forward;
            AssetDatabase.CreateAsset(renderer, Folder + "/FILLER_Renderer.asset");

            var urp = UniversalRenderPipelineAsset.Create(renderer);
            urp.supportsHDR = false;
            urp.msaaSampleCount = 1;
            urp.renderScale = 0.8f;
            AssetDatabase.CreateAsset(urp, Folder + "/FILLER_URP.asset");

            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);

            AssetDatabase.SaveAssets();
            EditorUtility.DisplayDialog("FILLER", "URP is set up for Quest (Forward rendering).\n\nNext: XR Plug-in Management > OpenXR (see README), then FILLER > Build Greybox Park.", "OK");
        }
    }
}
