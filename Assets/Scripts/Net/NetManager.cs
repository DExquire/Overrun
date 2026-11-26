using System.Collections.Generic;
using System.Net;
using UnityEngine;
using Overrun.Core;
using Overrun.Player;
using Overrun.Enemies;
using Overrun.Weapons;
using Overrun.World;
using Overrun.UI;

namespace Overrun.Net
{
    public enum NetRole { None, Host, Client }

    /// <summary>
    /// Host-authoritative networking over raw UDP (adapted from Ballast).
    /// - Host simulates enemies, projectiles, barrels, pickups, waves and all HP.
    /// - Clients own their own movement (client-authoritative, sanity-clamped) and send Fire requests.
    /// - PlayerStates 30 Hz / EnemySnapshot 20 Hz stamped with server time; clients render 100 ms in the past.
    /// - Events carry a sequence number, are sent twice immediately and once more 80 ms later; receivers de-dup.
    /// - Loose physics props: host simulates, PropSnapshot 20 Hz (moved props + full refresh every 2 s), clients interpolate.
    /// - Late join: right after Welcome the host sends WorldState (game state, barrels, prop poses, pickups) to that peer.
    /// - Solo / host-local player uses the same handlers: SendToHost() loops back in-process.
    /// </summary>
    public class NetManager : MonoBehaviour
    {
        public static NetManager I { get; private set; }

        public const int DefaultPort = 7777;
        public const ushort Protocol = 0x0E03;
        public const float TickRate = 30f;
        public const float EnemyRate = 20f;
        public const float InterpDelay = 0.1f;
        public const int MaxHumans = 4;
        public const float Timeout = 5f;

        public NetRole Role { get; private set; }
        public bool IsHost => Role == NetRole.Host;
        public bool IsClient => Role == NetRole.Client;
        public bool Active => Role != NetRole.None;
        public bool Connected { get; private set; }
        public bool Solo { get; private set; }
        public byte LocalId { get; private set; }
        public int WorldSeed { get; private set; }
        public int RttMs { get; private set; }
        public float KBpsIn { get; private set; }
        public float KBpsOut { get; private set; }
        public int NetSimMode { get; private set; }
        public int PeerCount => peers.Count;

        public readonly Dictionary<byte, PlayerInfo> Players = new Dictionary<byte, PlayerInfo>();

        public System.Action<int> OnJoined;
        public System.Action<string> OnFailed;

        class Peer
        {
            public IPEndPoint Ep;
            public string Key;
            public byte Id;
            public float LastRecv;
            public readonly SeqFilter Seen = new SeqFilter();
        }

        struct PendingEvent
        {
            public byte[] Data;
            public float Due;
            public IPEndPoint To; // null = broadcast
        }

        readonly Dictionary<string, Peer> peers = new Dictionary<string, Peer>();
        readonly List<Peer> peerScratch = new List<Peer>();
        readonly List<PendingEvent> pendingEvents = new List<PendingEvent>();
        readonly NetWriter w = new NetWriter();
        readonly NetWriter ew = new NetWriter();
        SeqFilter hostEventsSeen = new SeqFilter();

        UdpTransport transport;
        IPEndPoint hostEp;
        float startTime;
        double clockOffset;
        bool hasOffset;
        float lastHostRecv;
        float helloTimer;
        float connectDeadline;
        float tickAccum;
        float enemyAccum;
        float propRefreshTimer;
        bool worldApplied;
        float worldRequestTimer;
        bool haveEventSeq;
        ushort lastEventSeq;
        int tickCount;
        ushort sendSeq = 1;
        ushort eventSeq = 1;
        float statTimer;
        string localName = "Player";
        Color localColor = Color.white;

        public float Now => Time.realtimeSinceStartup;
        public float ServerTime => IsHost ? Now - startTime : (float)(Now + clockOffset);
        public float RenderTime => ServerTime - InterpDelay;

        void Awake() { I = this; }

        void OnDestroy()
        {
            Shutdown();
            if (I == this) I = null;
        }

        void OnApplicationQuit() { Shutdown(); }

        // ------------------------------------------------------------------ lifecycle

        public bool StartHost(string name, Color color, bool solo, out string error)
        {
            Shutdown();
            error = null;
            localName = name;
            localColor = color;
            Solo = solo;
            if (!solo)
            {
                transport = new UdpTransport();
                string terr = null;
                if (!transport.Start(DefaultPort, out terr))
                {
                    transport = null;
                    error = "Could not open UDP port " + DefaultPort + ": " + terr;
                    return false;
                }
            }
            Role = NetRole.Host;
            Connected = true;
            LocalId = 1;
            startTime = Now;
            WorldSeed = Random.Range(1, 999999);
            eventSeq = 1;
            Players.Clear();
            Players[LocalId] = new PlayerInfo { Id = LocalId, Name = name, Color = color };
            return true;
        }

        public bool StartClient(string address, string name, Color color, out string error)
        {
            Shutdown();
            error = null;
            localName = name;
            localColor = color;
            Solo = false;
            int port = DefaultPort;
            string host = string.IsNullOrEmpty(address) ? "127.0.0.1" : address.Trim();
            int colon = host.LastIndexOf(':');
            if (colon > 0)
            {
                int p = 0;
                if (int.TryParse(host.Substring(colon + 1), out p)) port = p;
                host = host.Substring(0, colon);
            }
            IPAddress ip = null;
            if (!IPAddress.TryParse(host, out ip))
            {
                ip = null;
                try
                {
                    IPAddress[] all = Dns.GetHostAddresses(host);
                    for (int i = 0; i < all.Length && ip == null; i++)
                        if (all[i].AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork) ip = all[i];
                }
                catch (System.Exception) { }
            }
            if (ip == null) { error = "Bad address: " + address; return false; }

            transport = new UdpTransport();
            string terr = null;
            if (!transport.Start(0, out terr)) { transport = null; error = terr; return false; }
            hostEp = new IPEndPoint(ip, port);
            Role = NetRole.Client;
            Connected = false;
            hasOffset = false;
            RttMs = 0;
            hostEventsSeen = new SeqFilter();
            worldApplied = false;
            haveEventSeq = false;
            lastEventSeq = 0;
            helloTimer = 0f;
            connectDeadline = Now + 8f;
            lastHostRecv = Now;
            Players.Clear();
            ApplyNetSim();
            return true;
        }

        public void Shutdown()
        {
            if (Role != NetRole.None && transport != null)
            {
                Begin(MsgType.Disconnect);
                for (int k = 0; k < 3; k++)
                {
                    if (IsHost) BroadcastRaw(w);
                    else transport.Send(w.Buffer, w.Length, hostEp, Now);
                }
                transport.SimLagSec = 0f;
                transport.Flush(double.MaxValue);
            }
            if (transport != null) transport.Dispose();
            transport = null;
            peers.Clear();
            pendingEvents.Clear();
            Players.Clear();
            Role = NetRole.None;
            Connected = false;
            Solo = false;
            hostEp = null;
        }

        void Fail(string reason)
        {
            Shutdown();
            if (OnFailed != null) OnFailed(reason);
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            if (!Active) return;

            if (GameInput.GetKeyDown(GKey.F8) && !Solo)
            {
                NetSimMode = (NetSimMode + 1) % 3;
                ApplyNetSim();
                if (UIManager.I != null) UIManager.I.Notify("Net sim: " + NetSimLabel, new Color(0.7f, 0.9f, 1f));
            }

            if (transport != null)
            {
                transport.Flush(Now);
                NetPacket p;
                int guard = 0;
                while (Active && transport != null && guard++ < 4000 && transport.Incoming.TryDequeue(out p))
                    Handle(p);
            }
            if (!Active) return;

            if (IsClient) ClientUpdate();
            if (!Active) return;

            float udt = Time.unscaledDeltaTime;
            tickAccum += udt;
            float tick = 1f / TickRate;
            if (tickAccum >= tick)
            {
                tickAccum = Mathf.Min(tickAccum - tick, 0.1f);
                tickCount++;
                if (IsHost) HostTick();
                else if (Connected) ClientTick();
            }

            if (IsHost)
            {
                enemyAccum += udt;
                float et = 1f / EnemyRate;
                if (enemyAccum >= et)
                {
                    enemyAccum = Mathf.Min(enemyAccum - et, 0.1f);
                    if (peers.Count > 0 && EnemyManager.I != null) EnemyManager.I.HostBroadcastSnapshots(this);
                    propRefreshTimer -= et;
                    bool fullProps = propRefreshTimer <= 0f;
                    if (fullProps) propRefreshTimer = 2f;
                    if (peers.Count > 0 && ArenaBuilder.I != null) ArenaBuilder.I.HostBroadcastProps(this, fullProps);
                }
                for (int i = 0; i < pendingEvents.Count; i++)
                {
                    if (pendingEvents[i].Due <= Now)
                    {
                        if (pendingEvents[i].To != null) { if (transport != null) transport.Send(pendingEvents[i].Data, pendingEvents[i].Data.Length, pendingEvents[i].To, Now); }
                        else BroadcastBytes(pendingEvents[i].Data, pendingEvents[i].Data.Length);
                        pendingEvents.RemoveAt(i);
                        i--;
                    }
                }
            }

            statTimer += udt;
            if (statTimer >= 1f && transport != null)
            {
                KBpsIn = transport.TakeBytesIn() / 1024f / statTimer;
                KBpsOut = transport.TakeBytesOut() / 1024f / statTimer;
                statTimer = 0f;
            }
        }

        public string NetSimLabel
        {
            get
            {
                switch (NetSimMode)
                {
                    case 1: return "60ms lag, 2% loss";
                    case 2: return "150ms lag, 8% loss";
                    default: return "off";
                }
            }
        }

        void ApplyNetSim()
        {
            if (transport == null) return;
            transport.SimLagSec = NetSimMode == 1 ? 0.06f : NetSimMode == 2 ? 0.15f : 0f;
            transport.SimLoss = NetSimMode == 1 ? 0.02f : NetSimMode == 2 ? 0.08f : 0f;
        }

        void Handle(NetPacket p)
        {
            NetReader r = new NetReader(p.Data, p.Data.Length);
            MsgType t = (MsgType)r.ReadByte();
            if (IsHost) HostHandle(p.From, t, r);
            else ClientHandle(t, r);
        }

        // ------------------------------------------------------------------ sending helpers

        public NetWriter Begin(MsgType t)
        {
            w.Reset();
            w.WriteByte((byte)t);
            return w;
        }

        public NetWriter BeginReliable(MsgType t)
        {
            Begin(t);
            w.WriteUShort(sendSeq++);
            return w;
        }

        /// <summary>Sends the current writer to the host. On the host itself this loops back in-process.</summary>
        public void SendToHost(bool reliable = false)
        {
            if (IsHost)
            {
                byte[] copy = new byte[w.Length];
                System.Buffer.BlockCopy(w.Buffer, 0, copy, 0, w.Length);
                NetReader r = new NetReader(copy, copy.Length);
                MsgType t = (MsgType)r.ReadByte();
                HostProcess(LocalId, t, r, null);
            }
            else if (transport != null && hostEp != null)
            {
                transport.Send(w.Buffer, w.Length, hostEp, Now);
                if (reliable) transport.Send(w.Buffer, w.Length, hostEp, Now);
            }
        }

        public void Broadcast() { BroadcastRaw(w); }

        void BroadcastRaw(NetWriter wr)
        {
            if (transport == null) return;
            foreach (Peer p in peers.Values) transport.Send(wr.Buffer, wr.Length, p.Ep, Now);
        }

        void BroadcastBytes(byte[] data, int len)
        {
            if (transport == null) return;
            foreach (Peer p in peers.Values) transport.Send(data, len, p.Ep, Now);
        }

        void SendTo(IPEndPoint ep, NetWriter wr)
        {
            if (transport != null) transport.Send(wr.Buffer, wr.Length, ep, Now);
        }

        /// <summary>Host: current writer to one peer with event-style redundancy (2x now + 1x after 80 ms).</summary>
        void SendReliableTo(IPEndPoint ep)
        {
            if (transport == null || ep == null) return;
            byte[] copy = new byte[w.Length];
            System.Buffer.BlockCopy(w.Buffer, 0, copy, 0, w.Length);
            transport.Send(copy, copy.Length, ep, Now);
            transport.Send(copy, copy.Length, ep, Now);
            pendingEvents.Add(new PendingEvent { Data = copy, Due = Now + 0.08f, To = ep });
        }

        /// <summary>Host: start a gameplay event (applied locally + broadcast with redundancy).</summary>
        public NetWriter BeginEvent(NetEvent e)
        {
            ew.Reset();
            ew.WriteByte((byte)MsgType.Event);
            ew.WriteUShort(eventSeq++);
            ew.WriteByte((byte)e);
            return ew;
        }

        public void SendEvent()
        {
            if (!IsHost) return;
            byte[] copy = new byte[ew.Length];
            System.Buffer.BlockCopy(ew.Buffer, 0, copy, 0, ew.Length);
            if (peers.Count > 0)
            {
                BroadcastBytes(copy, copy.Length);
                BroadcastBytes(copy, copy.Length);
                pendingEvents.Add(new PendingEvent { Data = copy, Due = Now + 0.08f });
            }
            NetReader r = new NetReader(copy, copy.Length);
            r.ReadByte();
            r.ReadUShort();
            ApplyEvent(r);
        }

        public void HostNotice(string msg, Color c)
        {
            NetWriter e = BeginEvent(NetEvent.Notice);
            e.WriteString(msg, 120);
            e.WriteColor(c);
            SendEvent();
        }

        public string NameOf(byte id)
        {
            PlayerInfo pi = null;
            return Players.TryGetValue(id, out pi) ? pi.Name : "Player " + id;
        }

        public Color ColorOf(byte id)
        {
            PlayerInfo pi = null;
            return Players.TryGetValue(id, out pi) ? pi.Color : Color.white;
        }

        public PlayerInfo InfoOf(byte id)
        {
            PlayerInfo pi = null;
            Players.TryGetValue(id, out pi);
            return pi;
        }

        // ------------------------------------------------------------------ host

        int HumanCount()
        {
            int n = 0;
            foreach (PlayerInfo pi in Players.Values) if (!pi.IsBot) n++;
            return n;
        }

        void HostHandle(IPEndPoint from, MsgType t, NetReader r)
        {
            string key = from.ToString();
            Peer peer = null;
            peers.TryGetValue(key, out peer);

            if (t == MsgType.Hello)
            {
                ushort proto = r.ReadUShort();
                string name = r.ReadString();
                Color col = r.ReadColor();
                if (proto != Protocol) { SendReject(from, "Version mismatch"); return; }
                bool fresh = false;
                if (peer == null)
                {
                    if (HumanCount() >= MaxHumans) { SendReject(from, "Squad is full (4/4)"); return; }
                    byte id = NextId();
                    peer = new Peer { Ep = from, Key = key, Id = id };
                    peers[key] = peer;
                    name = string.IsNullOrEmpty(name) ? "Player " + id : name.Trim();
                    Players[id] = new PlayerInfo { Id = id, Name = name, Color = col };
                    if (PlayerManager.I != null) PlayerManager.I.SyncRemotes();
                    fresh = true;
                }
                peer.LastRecv = Now;
                Begin(MsgType.Welcome);
                w.WriteByte(peer.Id);
                w.WriteInt(WorldSeed);
                w.WriteFloat(ServerTime);
                SendTo(peer.Ep, w);
                SendPlayerList();
                SendWorldState(peer);
                if (fresh) HostNotice(name + " joined the squad", new Color(0.6f, 1f, 0.6f));
                return;
            }
            if (peer == null) return;
            peer.LastRecv = Now;
            HostProcess(peer.Id, t, r, peer);
        }

        byte NextId()
        {
            for (byte i = 2; i < 200; i++) if (!Players.ContainsKey(i)) return i;
            return 199;
        }

        /// <summary>
        /// Full join-time state for one peer: [part]... Core = event-seq stamp, GameState, barrel mask;
        /// then Props / Pickups chunks. Enemies and players are covered by the regular snapshots + PlayerList.
        /// </summary>
        void SendWorldState(Peer peer)
        {
            GameSession gs = GameSession.I;
            ArenaBuilder ab = ArenaBuilder.I;
            PickupManager pk = PickupManager.I;
            if (peer == null || gs == null || ab == null || pk == null) return;

            Begin(MsgType.WorldState);
            w.WriteByte((byte)WorldPart.Core);
            w.WriteUShort(eventSeq); // the snapshot reflects every event with seq < this
            gs.WriteState(w);
            ab.WriteBarrelMask(w);
            SendReliableTo(peer.Ep);

            int next = 0;
            while (next < ab.Props.Count)
            {
                Begin(MsgType.WorldState);
                w.WriteByte((byte)WorldPart.Props);
                next = ab.WritePropPoses(w, next);
                SendReliableTo(peer.Ep);
            }
            next = 0;
            while (next < pk.Count)
            {
                Begin(MsgType.WorldState);
                w.WriteByte((byte)WorldPart.Pickups);
                next = pk.HostWriteWorld(w, next);
                SendReliableTo(peer.Ep);
            }
        }

        void SendReject(IPEndPoint to, string reason)
        {
            Begin(MsgType.Reject);
            w.WriteString(reason);
            SendTo(to, w);
        }

        void HostProcess(byte pid, MsgType t, NetReader r, Peer peer)
        {
            switch (t)
            {
                case MsgType.PlayerInput:
                    if (PlayerManager.I != null) PlayerManager.I.HostReceiveInput(pid, r);
                    return;
                case MsgType.Heartbeat:
                {
                    float ct = r.ReadFloat();
                    ushort rtt = r.ReadUShort();
                    PlayerInfo pi = InfoOf(pid);
                    if (pi != null) pi.PingMs = rtt;
                    if (peer != null)
                    {
                        Begin(MsgType.HeartbeatAck);
                        w.WriteFloat(ct);
                        w.WriteFloat(ServerTime);
                        SendTo(peer.Ep, w);
                    }
                    return;
                }
                case MsgType.Disconnect:
                    if (peer != null) RemovePeer(peer, " left the squad");
                    return;
                case MsgType.WorldRequest:
                    if (peer != null) SendWorldState(peer);
                    return;
                case MsgType.Fire:
                case MsgType.UpgradePick:
                    break;
                default:
                    return;
            }

            // Reliable-ish one-shots: [seq] payload
            ushort seq = r.ReadUShort();
            if (peer != null && peer.Seen.Seen(seq)) return;
            switch (t)
            {
                case MsgType.Fire:
                {
                    Vector3 origin = r.ReadVector3();
                    Vector3 dir = r.ReadVector3();
                    byte weapon = r.ReadByte();
                    int seed = r.ReadInt();
                    if (r.Ok && CombatSystem.I != null && weapon < WeaponDef.Count)
                        CombatSystem.I.HostFire(pid, origin, dir, (WeaponType)weapon, seed);
                    break;
                }
                case MsgType.UpgradePick:
                {
                    byte u = r.ReadByte();
                    if (r.Ok && PlayerManager.I != null && u < PlayerStats.UpgradeCount)
                        PlayerManager.I.HostApplyUpgrade(pid, (UpgradeType)u);
                    break;
                }
            }
        }

        void RemovePeer(Peer p, string suffix)
        {
            peers.Remove(p.Key);
            string name = NameOf(p.Id);
            Players.Remove(p.Id);
            if (PlayerManager.I != null) PlayerManager.I.RemovePlayer(p.Id);
            HostNotice(name + suffix, new Color(1f, 0.75f, 0.5f));
            SendPlayerList();
        }

        void HostTick()
        {
            float t = ServerTime;
            if (peers.Count > 0)
            {
                if (PlayerManager.I != null)
                {
                    Begin(MsgType.PlayerStates);
                    PlayerManager.I.HostWriteStates(w, t);
                    BroadcastRaw(w);
                }
                if (tickCount % 6 == 0 && GameSession.I != null)
                {
                    Begin(MsgType.GameState);
                    GameSession.I.WriteState(w);
                    BroadcastRaw(w);
                }
                if (tickCount % 30 == 0) SendPlayerList();
            }

            peerScratch.Clear();
            foreach (Peer p in peers.Values) if (Now - p.LastRecv > Timeout) peerScratch.Add(p);
            for (int i = 0; i < peerScratch.Count; i++) RemovePeer(peerScratch[i], " timed out");
        }

        public void HostSendPlayerList() { SendPlayerList(); }

        void SendPlayerList()
        {
            if (peers.Count == 0) return;
            Begin(MsgType.PlayerList);
            w.WriteByte((byte)Players.Count);
            foreach (PlayerInfo pi in Players.Values)
            {
                w.WriteByte(pi.Id);
                w.WriteString(pi.Name);
                w.WriteColor(pi.Color);
                w.WriteUShort((ushort)Mathf.Clamp(pi.PingMs, 0, 65535));
                w.WriteUShort((ushort)Mathf.Clamp(pi.Kills, 0, 65535));
                w.WriteUShort((ushort)Mathf.Clamp(pi.Coins, 0, 65535));
                w.WriteBool(pi.IsBot);
            }
            BroadcastRaw(w);
        }

        // ------------------------------------------------------------------ client

        void ClientUpdate()
        {
            if (!Connected)
            {
                helloTimer -= Time.unscaledDeltaTime;
                if (helloTimer <= 0f)
                {
                    helloTimer = 0.5f;
                    Begin(MsgType.Hello);
                    w.WriteUShort(Protocol);
                    w.WriteString(localName);
                    w.WriteColor(localColor);
                    SendToHost();
                }
                if (Now > connectDeadline) Fail("Could not reach host at " + hostEp);
            }
            else if (Now - lastHostRecv > Timeout)
            {
                Shutdown();
                if (Bootstrap.I != null) Bootstrap.I.EndSession("Connection to host lost");
            }
            else if (!worldApplied)
            {
                // Every copy of WorldState/Core lost (or it was older than an event we already applied): ask again.
                worldRequestTimer -= Time.unscaledDeltaTime;
                if (worldRequestTimer <= 0f)
                {
                    worldRequestTimer = 1f;
                    Begin(MsgType.WorldRequest);
                    SendToHost();
                }
            }
        }

        void ClientTick()
        {
            if (PlayerManager.I != null) PlayerManager.I.SendLocalState();
            if (tickCount % 15 == 0)
            {
                Begin(MsgType.Heartbeat);
                w.WriteFloat(Now);
                w.WriteUShort((ushort)Mathf.Clamp(RttMs, 0, 65535));
                SendToHost();
            }
        }

        void ClientHandle(MsgType t, NetReader r)
        {
            lastHostRecv = Now;
            switch (t)
            {
                case MsgType.Welcome:
                {
                    if (Connected) return;
                    byte id = r.ReadByte();
                    int seed = r.ReadInt();
                    float st = r.ReadFloat();
                    if (!r.Ok) return;
                    LocalId = id;
                    WorldSeed = seed;
                    clockOffset = st - Now;
                    Connected = true;
                    worldApplied = false;
                    worldRequestTimer = 1f;
                    Players[LocalId] = new PlayerInfo { Id = LocalId, Name = localName, Color = localColor };
                    if (OnJoined != null) OnJoined(WorldSeed);
                    return;
                }
                case MsgType.Reject:
                    Fail("Rejected: " + r.ReadString());
                    return;
                case MsgType.Disconnect:
                    Shutdown();
                    if (Bootstrap.I != null) Bootstrap.I.EndSession("Host ended the session");
                    return;
            }
            if (!Connected) return;

            switch (t)
            {
                case MsgType.PlayerStates:
                    if (PlayerManager.I != null) PlayerManager.I.ClientReceiveStates(r);
                    break;
                case MsgType.EnemySnapshot:
                    if (EnemyManager.I != null) EnemyManager.I.ReadSnapshot(r);
                    break;
                case MsgType.GameState:
                    if (GameSession.I != null) GameSession.I.ReadState(r);
                    break;
                case MsgType.PropSnapshot:
                    if (ArenaBuilder.I != null) ArenaBuilder.I.ReadPropSnapshot(r);
                    break;
                case MsgType.WorldState:
                    ClientReadWorld(r);
                    break;
                case MsgType.PlayerList:
                {
                    int n = r.ReadByte();
                    Players.Clear();
                    for (int i = 0; i < n; i++)
                    {
                        PlayerInfo pi = new PlayerInfo();
                        pi.Id = r.ReadByte();
                        pi.Name = r.ReadString();
                        pi.Color = r.ReadColor();
                        pi.PingMs = r.ReadUShort();
                        pi.Kills = r.ReadUShort();
                        pi.Coins = r.ReadUShort();
                        pi.IsBot = r.ReadBool();
                        if (!r.Ok) break;
                        Players[pi.Id] = pi;
                    }
                    if (!Players.ContainsKey(LocalId))
                        Players[LocalId] = new PlayerInfo { Id = LocalId, Name = localName, Color = localColor };
                    if (PlayerManager.I != null) PlayerManager.I.SyncRemotes();
                    break;
                }
                case MsgType.HeartbeatAck:
                {
                    float ct = r.ReadFloat();
                    float st = r.ReadFloat();
                    if (!r.Ok) break;
                    float rtt = Mathf.Max(0f, Now - ct);
                    RttMs = Mathf.RoundToInt(rtt * 1000f);
                    double sample = st + rtt * 0.5 - Now;
                    clockOffset = hasOffset ? clockOffset + (sample - clockOffset) * 0.15 : sample;
                    hasOffset = true;
                    break;
                }
                case MsgType.Event:
                {
                    ushort seq = r.ReadUShort();
                    if (hostEventsSeen.Seen(seq)) break;
                    if (!haveEventSeq || (short)(seq - lastEventSeq) > 0) lastEventSeq = seq;
                    haveEventSeq = true;
                    ApplyEvent(r);
                    break;
                }
            }
        }

        void ClientReadWorld(NetReader r)
        {
            WorldPart part = (WorldPart)r.ReadByte();
            switch (part)
            {
                case WorldPart.Core:
                {
                    ushort stamp = r.ReadUShort();
                    if (!r.Ok || worldApplied) return;
                    // A newer event already landed (all earlier copies were lost): this copy may be stale, wait for a fresh one.
                    if (haveEventSeq && (short)(lastEventSeq - stamp) >= 0) return;
                    GameSession gs = GameSession.I;
                    ArenaBuilder ab = ArenaBuilder.I;
                    if (gs == null || ab == null) return;
                    gs.ReadState(r);
                    if (!ab.ReadBarrelMask(r)) return;
                    worldApplied = true;
                    UIManager ui = UIManager.I;
                    if (ui != null)
                    {
                        if (gs.Phase == GamePhase.GameOver) ui.ShowGameOver();
                        else if (gs.Phase == GamePhase.Break && gs.UpgradeRound) ui.ShowUpgradePicker();
                    }
                    return;
                }
                case WorldPart.Props:
                    if (ArenaBuilder.I != null) ArenaBuilder.I.ReadPropPoses(r);
                    return;
                case WorldPart.Pickups:
                    if (PickupManager.I != null) PickupManager.I.ReadWorld(r);
                    return;
            }
        }

        // ------------------------------------------------------------------ events (both sides)

        void ApplyEvent(NetReader r)
        {
            NetEvent e = (NetEvent)r.ReadByte();
            switch (e)
            {
                case NetEvent.Notice:
                {
                    string msg = r.ReadString();
                    Color c = r.ReadColor();
                    if (UIManager.I != null) UIManager.I.Notify(msg, c);
                    break;
                }
                case NetEvent.Shot:
                    if (CombatSystem.I != null) CombatSystem.I.OnShotEvent(r);
                    break;
                case NetEvent.ProjectileSpawn:
                case NetEvent.ProjectileEnd:
                    if (CombatSystem.I != null) CombatSystem.I.OnEvent(e, r);
                    break;
                case NetEvent.EnemyDamaged:
                    if (EnemyManager.I != null) EnemyManager.I.OnDamaged(r);
                    break;
                case NetEvent.EnemyDied:
                    if (EnemyManager.I != null) EnemyManager.I.OnDied(r);
                    break;
                case NetEvent.PlayerHurt:
                case NetEvent.PlayerDowned:
                case NetEvent.PlayerRevived:
                case NetEvent.PlayerDied:
                case NetEvent.PlayerRespawned:
                    if (PlayerManager.I != null) PlayerManager.I.OnEvent(e, r);
                    break;
                case NetEvent.PickupSpawn:
                case NetEvent.PickupTaken:
                    if (PickupManager.I != null) PickupManager.I.OnEvent(e, r);
                    break;
                case NetEvent.BarrelExplode:
                case NetEvent.BarrelsReset:
                    if (ArenaBuilder.I != null) ArenaBuilder.I.OnEvent(e, r);
                    break;
                case NetEvent.WaveStart:
                case NetEvent.WaveCleared:
                case NetEvent.GameOver:
                case NetEvent.GameRestart:
                    if (GameSession.I != null) GameSession.I.OnEvent(e, r);
                    break;
            }
        }
    }
}
