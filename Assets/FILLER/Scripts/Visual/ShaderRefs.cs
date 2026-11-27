using UnityEngine;

namespace Filler.Visual
{
    /// <summary>
    /// Holds references to FILLER's shaders so Unity includes them in the Quest build
    /// (shaders only found with Shader.Find get stripped otherwise), and makes TextMesh render in both eyes.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public class ShaderRefs : MonoBehaviour
    {
        public static ShaderRefs Instance { get; private set; }

        public Shader ps1;
        public Shader sonar;
        public Shader text;

        void Awake()
        {
            Instance = this;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font && text && font.material) font.material.shader = text;
        }

        public static Shader PS1 => Instance && Instance.ps1 ? Instance.ps1 : Shader.Find("FILLER/PS1 Lit");
        public static Shader Sonar => Instance && Instance.sonar ? Instance.sonar : Shader.Find("FILLER/Sonar SeeThrough");
    }
}
