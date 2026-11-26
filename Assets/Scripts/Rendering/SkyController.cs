using UnityEngine;

namespace Overrun.Rendering
{
    /// <summary>Static evening atmosphere: low warm sun, purple ambient, fog, procedural sky globals.</summary>
    public class SkyController : MonoBehaviour
    {
        public static SkyController I { get; private set; }

        public Light Sun;

        static readonly int IdZenith = Shader.PropertyToID("_OverrunZenith");
        static readonly int IdHorizon = Shader.PropertyToID("_OverrunHorizon");
        static readonly int IdSunColor = Shader.PropertyToID("_OverrunSunColor");
        static readonly int IdSunDir = Shader.PropertyToID("_OverrunSunDir");

        void Awake() { I = this; }

        public void Init(Light sun)
        {
            Sun = sun;
            Color zenith = new Color(0.17f, 0.18f, 0.38f);
            Color horizon = new Color(0.98f, 0.55f, 0.42f);
            Color sunCol = new Color(1f, 0.68f, 0.45f);

            sun.transform.rotation = Quaternion.Euler(32f, 215f, 0f);
            sun.color = sunCol;
            sun.intensity = 1.1f;

            RenderSettings.skybox = MatLib.Sky();
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = 0.011f;
            RenderSettings.fogColor = new Color(0.42f, 0.32f, 0.42f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.4f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.36f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.17f, 0.22f);
            DynamicGI.UpdateEnvironment(); // rebuild the ambient probe for the runtime-changed ambient settings

            Shader.SetGlobalColor(IdZenith, zenith);
            Shader.SetGlobalColor(IdHorizon, horizon);
            Shader.SetGlobalColor(IdSunColor, sunCol);
            Shader.SetGlobalVector(IdSunDir, -sun.transform.forward);
        }
    }
}
