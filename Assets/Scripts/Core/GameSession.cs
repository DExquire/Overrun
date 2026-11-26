using UnityEngine;
using Overrun.Net;
using Overrun.Player;
using Overrun.Enemies;
using Overrun.Weapons;
using Overrun.World;
using Overrun.UI;
using Overrun.Audio;

namespace Overrun.Core
{
    public enum GamePhase : byte { Idle, Warmup, Wave, Break, GameOver }

    /// <summary>
    /// Wave director + replicated match state. The host runs the wave logic and broadcasts
    /// GameState (5 Hz) plus one-shot events; clients only display it.
    /// </summary>
    public class GameSession : MonoBehaviour
    {
        public static GameSession I { get; private set; }

        public const float WarmupTime = 4f;
        public const float BreakTime = 10f;
        public const float UpgradeBreakTime = 16f;
        public const int MaxAlive = 40;

        public GamePhase Phase { get; private set; }
        public int Wave { get; private set; }
        public int EnemiesLeft { get; private set; }
        public float PhaseTimer { get; private set; }
        public bool UpgradeRound { get; private set; }
        public int SelfReviveTokens { get; set; }

        public bool InGame => Phase != GamePhase.Idle;
        public bool Fighting => Phase == GamePhase.Warmup || Phase == GamePhase.Wave || Phase == GamePhase.Break;

        int toSpawn;
        float spawnTimer;
        float hpMul = 1f;

        void Awake() { I = this; }

        public void HostBegin()
        {
            Wave = 0;
            toSpawn = 0;
            Phase = GamePhase.Warmup;
            PhaseTimer = WarmupTime;
            UpgradeRound = false;
            SelfReviveTokens = (NetManager.I.Solo && Bootstrap.I.Buddies == 0) ? 1 : 0;
            if (UIManager.I != null) UIManager.I.Announce("GET READY", "Survive the waves together", UIFactory.Gold);
        }

        public void ClientBegin()
        {
            Wave = 0;
            Phase = GamePhase.Warmup;
            PhaseTimer = WarmupTime;
            UpgradeRound = false;
        }

        public void ResetLocal()
        {
            Phase = GamePhase.Idle;
            Wave = 0;
            EnemiesLeft = 0;
            PhaseTimer = 0f;
            toSpawn = 0;
        }

        void Update()
        {
            if (Phase == GamePhase.Idle) return;
            NetManager nm = NetManager.I;
            if (nm == null || !nm.Active) return;
            float dt = Time.deltaTime;
            if (!nm.IsHost)
            {
                PhaseTimer = Mathf.Max(0f, PhaseTimer - dt);
                return;
            }

            switch (Phase)
            {
                case GamePhase.Warmup:
                    PhaseTimer -= dt;
                    if (PhaseTimer <= 0f) HostStartWave(Wave + 1);
                    break;
                case GamePhase.Wave:
                    spawnTimer -= dt;
                    if (toSpawn > 0 && spawnTimer <= 0f && EnemyManager.I.Count < MaxAlive)
                    {
                        EnemyType t = PickType(Wave);
                        EnemyManager.I.HostSpawn(t, ArenaBuilder.I.RandomSpawnPoint(), hpMul);
                        toSpawn--;
                        spawnTimer = Mathf.Lerp(0.9f, 0.28f, Mathf.Clamp01(Wave / 12f)) * Random.Range(0.7f, 1.3f);
                    }
                    if (toSpawn <= 0 && EnemyManager.I.Count == 0) HostWaveCleared();
                    break;
                case GamePhase.Break:
                    PhaseTimer -= dt;
                    if (PhaseTimer <= 0f) HostStartWave(Wave + 1);
                    break;
            }
            EnemiesLeft = toSpawn + EnemyManager.I.Count;
        }

        int HumanAndBotCount()
        {
            return PlayerManager.I != null ? Mathf.Max(1, PlayerManager.I.List.Count) : 1;
        }

        void HostStartWave(int n)
        {
            Wave = n;
            Phase = GamePhase.Wave;
            UpgradeRound = false;
            int players = HumanAndBotCount();
            toSpawn = 6 + n * 4 + (players - 1) * (2 + n);
            hpMul = (1f + 0.09f * (n - 1)) * (1f + 0.15f * (players - 1));
            spawnTimer = 0.6f;
            PhaseTimer = 0f;
            NetWriter e = NetManager.I.BeginEvent(NetEvent.WaveStart);
            e.WriteUShort((ushort)n);
            NetManager.I.SendEvent();
        }

        void HostWaveCleared()
        {
            UpgradeRound = Wave % 3 == 0;
            Phase = GamePhase.Break;
            PhaseTimer = UpgradeRound ? UpgradeBreakTime : BreakTime;
            NetWriter e = NetManager.I.BeginEvent(NetEvent.WaveCleared);
            e.WriteUShort((ushort)Wave);
            e.WriteBool(UpgradeRound);
            NetManager.I.SendEvent();
            PlayerManager.I.HostRespawnDead();
            PickupManager.I.HostBreakDrops();
            ArenaBuilder.I.HostResetBarrels();
            if (UpgradeRound) PlayerManager.I.HostBotsPickUpgrades();
        }

        static EnemyType PickType(int n)
        {
            float wg = 10f;
            float wr = n >= 2 ? 3f + n * 0.8f : 0f;
            float ws = n >= 2 ? 1.5f + n * 0.5f : 0f;
            float wb = n >= 3 ? 0.6f + n * 0.25f : 0f;
            float r = Random.value * (wg + wr + ws + wb);
            if (r < wg) return EnemyType.Grunt;
            r -= wg;
            if (r < wr) return EnemyType.Runner;
            r -= wr;
            if (r < ws) return EnemyType.Shooter;
            return EnemyType.Brute;
        }

        public void HostGameOver()
        {
            if (Phase == GamePhase.GameOver) return;
            Phase = GamePhase.GameOver;
            toSpawn = 0;
            NetManager.I.HostSendPlayerList();
            NetWriter e = NetManager.I.BeginEvent(NetEvent.GameOver);
            e.WriteUShort((ushort)Wave);
            NetManager.I.SendEvent();
        }

        public void HostRestart()
        {
            if (NetManager.I == null || !NetManager.I.IsHost) return;
            NetManager.I.BeginEvent(NetEvent.GameRestart);
            NetManager.I.SendEvent();
            foreach (PlayerInfo pi in NetManager.I.Players.Values) { pi.Kills = 0; pi.Coins = 0; }
            PlayerManager.I.HostResetAll();
            ArenaBuilder.I.HostResetBarrels();
            Wave = 0;
            toSpawn = 0;
            Phase = GamePhase.Warmup;
            PhaseTimer = WarmupTime;
            SelfReviveTokens = (NetManager.I.Solo && Bootstrap.I.Buddies == 0) ? 1 : 0;
            NetManager.I.HostSendPlayerList();
        }

        // ------------------------------------------------------------------ replication

        public void WriteState(NetWriter w)
        {
            w.WriteByte((byte)Phase);
            w.WriteUShort((ushort)Wave);
            w.WriteUShort((ushort)Mathf.Clamp(EnemiesLeft, 0, 65535));
            w.WriteFloat(PhaseTimer);
            w.WriteBool(UpgradeRound);
            w.WriteByte((byte)Mathf.Clamp(SelfReviveTokens, 0, 255));
        }

        public void ReadState(NetReader r)
        {
            byte ph = r.ReadByte();
            int wave = r.ReadUShort();
            int left = r.ReadUShort();
            float timer = r.ReadFloat();
            bool up = r.ReadBool();
            int tokens = r.ReadByte();
            if (!r.Ok || Phase == GamePhase.Idle) return;
            Phase = (GamePhase)ph;
            Wave = wave;
            EnemiesLeft = left;
            PhaseTimer = timer;
            UpgradeRound = up;
            SelfReviveTokens = tokens;
        }

        public void OnEvent(NetEvent e, NetReader r)
        {
            UIManager ui = UIManager.I;
            AudioManager au = AudioManager.I;
            switch (e)
            {
                case NetEvent.WaveStart:
                {
                    int n = r.ReadUShort();
                    Wave = n;
                    if (!NetManager.I.IsHost) Phase = GamePhase.Wave;
                    if (ui != null)
                    {
                        ui.ResolveUpgradePicker();
                        ui.Announce("WAVE " + n, n % 3 == 0 ? "Upgrade after this one!" : "Here they come...", new Color(1f, 0.45f, 0.4f));
                    }
                    if (au != null) au.Play2D(au.Horn, 0.8f, 1f);
                    break;
                }
                case NetEvent.WaveCleared:
                {
                    int n = r.ReadUShort();
                    bool up = r.ReadBool();
                    if (!NetManager.I.IsHost)
                    {
                        Phase = GamePhase.Break;
                        UpgradeRound = up;
                        PhaseTimer = up ? UpgradeBreakTime : BreakTime;
                    }
                    if (ui != null)
                    {
                        ui.Announce("WAVE " + n + " CLEARED", up ? "Pick an upgrade!" : "Grab the drops - next wave soon", new Color(0.55f, 1f, 0.6f));
                        if (up) ui.ShowUpgradePicker();
                    }
                    if (au != null) au.Play2D(au.Revive, 0.7f, 1.2f);
                    break;
                }
                case NetEvent.GameOver:
                {
                    int n = r.ReadUShort();
                    Wave = n;
                    Phase = GamePhase.GameOver;
                    if (ui != null) { ui.HideUpgradePicker(); ui.ShowGameOver(); }
                    if (au != null) au.Play2D(au.Downed, 1f, 0.6f);
                    break;
                }
                case NetEvent.GameRestart:
                {
                    EnemyManager.I.ClearAll();
                    CombatSystem.I.ClearProjectiles();
                    PickupManager.I.ClearAll();
                    PlayerManager.I.OnRestartLocal();
                    Wave = 0;
                    Phase = GamePhase.Warmup;
                    PhaseTimer = WarmupTime;
                    if (ui != null)
                    {
                        ui.HideGameOver();
                        ui.HideUpgradePicker();
                        ui.Announce("GET READY", "Round two. Don't get overrun!", UIFactory.Gold);
                    }
                    break;
                }
            }
        }
    }
}
