using UnityEngine;
using Overrun.Net;
using Overrun.Player;
using Overrun.Enemies;
using Overrun.Weapons;
using Overrun.World;
using Overrun.UI;
using Overrun.Rendering;
using Overrun.Audio;

namespace Overrun.Core
{
    /// <summary>
    /// The only component in the scene. Builds camera, light, managers, arena and UI at runtime;
    /// sessions (solo / host / client) are started and ended from the menu.
    /// </summary>
    public class Bootstrap : MonoBehaviour
    {
        public static Bootstrap I { get; private set; }

        public Camera Cam { get; private set; }
        public Light Sun { get; private set; }
        public bool InSession { get; private set; }
        public int Buddies { get; private set; }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            Application.runInBackground = true; // two instances on one PC keep simulating
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 144;
            QualitySettings.antiAliasing = 4;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.shadowDistance = 70f;
            QualitySettings.shadowCascades = 2;
            QualitySettings.pixelLightCount = 8;
            Time.fixedDeltaTime = 1f / 60f;
            Time.timeScale = 1f;
            MatLib.Clear();

            Physics.IgnoreLayerCollision(Layers.Player, Layers.Player, true);
            Physics.IgnoreLayerCollision(Layers.Player, Layers.Enemy, true);
            Physics.IgnoreLayerCollision(Layers.Player, Layers.Ragdoll, true);
            Physics.IgnoreLayerCollision(Layers.Enemy, Layers.Ragdoll, true);
            // Ragdoll parts are local cosmetics: they must never push the replicated crates (host-authoritative).
            Physics.IgnoreLayerCollision(Layers.Debris, Layers.Ragdoll, true);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Cam = camGo.AddComponent<Camera>();
            Cam.clearFlags = CameraClearFlags.Skybox;
            Cam.nearClipPlane = 0.3f;
            Cam.farClipPlane = 400f;
            Cam.fieldOfView = 42f;
            camGo.AddComponent<CameraRig>();

            GameObject sunGo = new GameObject("Sun");
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.shadows = LightShadows.Soft;
            Sun.shadowStrength = 0.7f;
            Sun.shadowBias = 0.05f;

            GameObject sys = new GameObject("Systems");
            sys.AddComponent<NetManager>();
            sys.AddComponent<GameSession>();
            sys.AddComponent<AudioManager>();
            SkyController sky = sys.AddComponent<SkyController>();
            sys.AddComponent<Fx>();
            sys.AddComponent<ArenaBuilder>();
            sys.AddComponent<EnemyManager>();
            sys.AddComponent<PlayerManager>();
            sys.AddComponent<PickupManager>();
            sys.AddComponent<CombatSystem>();
            UIManager ui = sys.AddComponent<UIManager>();

            sky.Init(Sun);
            ArenaBuilder.I.Build(1337);
            ui.Build();
            ui.ShowMenu(null);

            NetManager.I.OnJoined = OnJoined;
            NetManager.I.OnFailed = OnNetFailed;
        }

        // ------------------------------------------------------------------ session flow (called by the menu)

        public void StartSolo(string name, Color color, int buddies)
        {
            Buddies = Mathf.Clamp(buddies, 0, 3);
            string err = null;
            if (!NetManager.I.StartHost(name, color, true, out err))
            {
                UIManager.I.ShowMenu(err);
                return;
            }
            BuildSession(NetManager.I.WorldSeed, true);
        }

        public void HostGame(string name, Color color)
        {
            Buddies = 0;
            string err = null;
            if (!NetManager.I.StartHost(name, color, false, out err))
            {
                UIManager.I.ShowMenu(err);
                return;
            }
            BuildSession(NetManager.I.WorldSeed, true);
        }

        public void JoinGame(string address, string name, Color color)
        {
            Buddies = 0;
            string err = null;
            if (!NetManager.I.StartClient(address, name, color, out err))
            {
                UIManager.I.ShowMenu(err);
                return;
            }
            UIManager.I.SetMenuStatus("Connecting to " + address + " ...");
        }

        void OnJoined(int seed)
        {
            BuildSession(seed, false);
        }

        void OnNetFailed(string reason)
        {
            if (InSession) EndSession(reason);
            else UIManager.I.ShowMenu(reason);
        }

        void BuildSession(int seed, bool host)
        {
            ArenaBuilder.I.Build(seed);
            EnemyManager.I.ClearAll();
            PickupManager.I.ClearAll();
            CombatSystem.I.ClearProjectiles();
            PlayerManager.I.Clear();
            PlayerManager.I.SpawnLocal();
            InSession = true;
            UIManager.I.ShowGame();
            if (host)
            {
                PlayerManager.I.HostSpawnBots(Buddies);
                GameSession.I.HostBegin();
            }
            else GameSession.I.ClientBegin();
        }

        public void EndSession(string reason)
        {
            if (NetManager.I != null) NetManager.I.Shutdown();
            if (PlayerManager.I != null) PlayerManager.I.Clear();
            if (EnemyManager.I != null) EnemyManager.I.ClearAll();
            if (PickupManager.I != null) PickupManager.I.ClearAll();
            if (CombatSystem.I != null) CombatSystem.I.ClearProjectiles();
            if (GameSession.I != null) GameSession.I.ResetLocal();
            CameraRig.ClearHitStop();
            Time.timeScale = 1f;
            InSession = false;
            if (CameraRig.I != null) CameraRig.I.Target = null;
            if (ArenaBuilder.I != null) ArenaBuilder.I.Build(1337);
            if (UIManager.I != null) UIManager.I.ShowMenu(reason);
        }
    }
}
