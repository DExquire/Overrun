using UnityEngine;

namespace Overrun.Net
{
    public enum MsgType : byte
    {
        Hello = 1,          // C->H  protocol, name, colour
        Welcome = 2,        // H->C  assigned id, world seed, server time
        Reject = 3,         // H->C  reason
        Disconnect = 4,     // both
        Heartbeat = 5,      // C->H  client time, last rtt
        HeartbeatAck = 6,   // H->C  echoed client time, server time
        PlayerInput = 7,    // C->H  own position, aim yaw, flags, weapon (30 Hz)
        PlayerStates = 8,   // H->C  every avatar: pose, hp, downed... (30 Hz, server-timestamped)
        EnemySnapshot = 9,  // H->C  id, type, pos, yaw, hp, state (20 Hz, chunked)
        GameState = 10,     // H->C  phase, wave, enemies left, timer (5 Hz)
        PlayerList = 11,    // H->C  ids, names, colours, pings, kills, coins (1 Hz + on change)
        Event = 12,         // H->C  [seq] gameplay event (sent 3x, de-duplicated)
        Fire = 13,          // C->H  [seq] origin, dir, weapon, seed
        UpgradePick = 14,   // C->H  [seq] upgrade type
        PropSnapshot = 15,  // H->C  idx, pos (cm), rot (smallest-three) of moved physics props (20 Hz, chunked)
        WorldState = 16,    // H->C  [part] join-time state: game state + barrels / prop poses / pickups (sent 3x)
        WorldRequest = 17,  // C->H  re-request WorldState if no usable copy arrived after Welcome
    }

    public enum WorldPart : byte { Core = 0, Props = 1, Pickups = 2 }

    public enum NetEvent : byte
    {
        Notice = 1,
        Shot,
        EnemyDamaged,
        EnemyDied,
        PlayerHurt,
        PlayerDowned,
        PlayerRevived,
        PlayerDied,
        PlayerRespawned,
        PickupSpawn,
        PickupTaken,
        BarrelExplode,
        BarrelsReset,
        ProjectileSpawn,
        ProjectileEnd,
        WaveStart,
        WaveCleared,
        GameOver,
        GameRestart,
    }

    public class PlayerInfo
    {
        public byte Id;
        public string Name;
        public Color Color;
        public int PingMs;
        public int Kills;
        public int Coins;
        public bool IsBot;
    }

    /// <summary>Remembers the last 128 sequence numbers to drop duplicated "reliable-ish" messages.</summary>
    public class SeqFilter
    {
        readonly ushort[] ring = new ushort[128];
        int count, head;

        public bool Seen(ushort s)
        {
            for (int i = 0; i < count; i++) if (ring[i] == s) return true;
            ring[head] = s;
            head = (head + 1) % ring.Length;
            if (count < ring.Length) count++;
            return false;
        }
    }
}
