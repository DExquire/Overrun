# Overrun

A co-op top-down survival shooter for 1–4 players. Waves climb out of four portals; you shoot, roll,
blow up barrels, pick your downed friends back up and draft upgrades between waves.

The arena, characters, enemies, UI, audio and particles are all built procedurally in code — the
repository contains nothing but shaders.

**Networking is raw UDP**, so this is a desktop build: Windows, macOS and Linux over localhost, LAN or
a forwarded port. See [Networking](#networking) for why there is no browser version.

<!-- Add a gameplay GIF here once captured. -->

---

## What this project demonstrates

The netcode is the point of this project. Everything else is built to give it something to synchronise.

- **A hand-rolled UDP transport** — no Mirror, no Netcode for GameObjects, no relay service.
- **A hybrid authority model** chosen deliberately, and documented as a trade-off rather than hidden.
- **Snapshot interpolation** with a render delay, bounded extrapolation and a stale-entity sweep.
- **A reliable-ish event layer** over an unreliable socket: sequence numbers, redundant sends,
  receive-side deduplication.
- **Late join** that reconstructs full world state for a client who arrives mid-wave.
- Bandwidth work: enemies at ~11 bytes each, crate rotations packed "smallest three" into 4 bytes,
  delta sends with a periodic full refresh.
- Steering AI with group coordination, plus ragdoll-lite physics and chain-reacting explosions.

---

## Networking

### Transport

Raw UDP. A background thread receives into a `ConcurrentQueue`; everything else runs on the main
thread. Hello/Welcome/Reject handshake, heartbeat every 0.5 s carrying RTT and clock sync, 5 s
timeout, clean disconnect, ping shown in the UI.

### Authority

**Host-authoritative for the world.** The host simulates enemies, projectiles, barrels, pickups, waves
and all HP/downed/revive state. Solo play is simply the host with no socket open: `SendToHost()` loops
back in-process, so the host's own player runs the exact same code path as a remote client. One code
path, not two.

**Client-authoritative for movement.** Your own character moves instantly — that *is* the prediction.
The client sends position, aim angle, flags (roll, revive) and weapon 30 times a second; the host only
sanity-clamps to the arena bounds. For a co-op game among friends this buys zero input latency at the
cost of trusting the client, which is the right trade here and the wrong one for a competitive game.

Host teleports (respawn, restart) go through a `TeleportCounter`: until the client acknowledges the
teleport, the host discards its stale positions.

### Shooting

The client draws its own tracer, muzzle flash and sound immediately, then sends
`Fire(origin, dir, weapon, seed)`. The host validates the origin, regenerates the shotgun pellet
spread from the same seed (`WeaponDef.PelletDirs`), raycasts, applies damage, and broadcasts a `Shot`
event with impact points. Everyone draws tracers from it; the shooter ignores its own echo.

### Snapshots

| Channel | Rate | Contents |
|---|---|---|
| `PlayerStates` | 30 Hz | positions and aim |
| `EnemySnapshot` | 20 Hz | id, type, position in cm, yaw, HP fraction, FSM state — ~11 bytes per enemy, chunked at 100 |
| `PropSnapshot` | 20 Hz | moved crates only: index, position in cm, rotation as "smallest three" in 4 bytes |
| `GameState` | 5 Hz | wave, phase |
| `PlayerList` | 1 Hz | names, colours, ping, kills, coins |

Every snapshot carries a server timestamp. Clients render 100 ms in the past through a `PoseBuffer`:
interpolation between two snapshots, with short bounded extrapolation when one is missing. An enemy
absent from snapshots for 1.5 s is removed, which backstops any lost death event.

### Reliable-ish events

Shots, damage, deaths (with the knockback vector), pickups, barrels, waves, downed/revive: each gets a
sequence number, is sent twice immediately and repeated after 80 ms, and is deduplicated on receive
through a `SeqFilter`. Client `Fire` and `UpgradePick` use the same scheme.

### Late join

Right after `Welcome`, the host sends `WorldState` with the same 2+1 redundancy: a `Core` message
(event-seq stamp, `GameState`, a bitmask of exploded barrels), then crate poses and every pickup with
its age, chunked. If no copy of `Core` arrives, or it predates an event the client already applied,
the client sends `WorldRequest` once a second until it syncs. Enemies and players arrive through the
normal snapshot stream.

**F8** toggles simulated bad network conditions (60 ms / 2 % loss → 150 ms / 8 % → off), which is how
the interpolation was tuned on localhost.

### Why there is no WebGL build

Browsers cannot open UDP sockets, and Unity WebGL does not support `System.Net.Sockets` at all. Making
this run in a browser would mean a WebSocket or WebRTC transport behind the same interface, plus a
relay server. Worth doing; not done.

---

## Enemy AI

A finite state machine on the host: `Chase → Windup → Attack → Recover`. Brutes add
`Telegraph → Charge` — direction locks, damage lands along the path, and hitting a wall stuns them.
Shooters hold 7.5–12 m, strafe, and telegraph before firing a slow visible sphere you can dodge-roll.

Targeting picks the nearest standing player. Steering is seek plus separation, with obstacle avoidance
from three spherecast feelers (0°, ±35°) that slide tangentially along the hit normal. Movement runs
through `Rigidbody.velocity` with smooth acceleration, and hits apply a `VelocityChange` impulse plus a
brief stun, so enemies visibly get knocked back.

## Ragdoll-lite and explosions

A death event carries a knockback vector. On every client, each body part of the dead enemy — capsules,
spheres, eyes, horns — becomes its own `Rigidbody` and `BoxCollider` sized to the mesh bounds, takes
the impact velocity plus an outward scatter and spin, then shrinks away after 3 s. It is cosmetic and
computed locally; the network carries only the event.

Barrels: the host broadcasts the explosion and applies radius-falloff damage to enemies (with a strong
upward impulse, so the ragdoll flies), players, and neighbouring barrels for chain reactions. Each peer
applies `AddExplosionForce` to its own ragdoll parts locally.

---

## Playing it

**Solo:** pick 0–3 AI teammates with `-`/`+` in the menu and hit **PLAY SOLO**. With no teammates you
get one self-revive per run — hold E while downed.

**Co-op on one PC:** build (File → Build Settings → Windows/Mac/Linux), run two copies, **HOST GAME**
in the first (UDP 7777) and `127.0.0.1` → **JOIN** in the second. `Application.runInBackground` is on,
so the background window keeps simulating.

**Co-op over LAN:** the host shares its local IP; others type it and JOIN. Allow inbound **UDP 7777**
on the host's firewall. Over the internet, forward UDP 7777 or use a VPN like Tailscale. An explicit
port works too: `1.2.3.4:7777`.

| Action | Key |
|---|---|
| Move | WASD |
| Aim | mouse |
| Shoot | LMB (hold for SMG) |
| Roll (i-frames, charges) | RMB / Space |
| Revive a teammate | hold E nearby, 2.5 s |
| Reload | R |
| Switch weapon | Q, 1–3 |
| Pause (the game does not stop — it's co-op) | Esc |

**Weapons:** Pistol (infinite ammo), SMG (auto), Shotgun (8 pellets), Rifle (high damage). Hitscan with
tracers, muzzle flash and point light, sparks, screen shake, damage numbers and hit-stop on kills.

**Enemies:** Grunt (melee with a windup), Runner (fast, fragile), Brute (telegraphs a charge with a red
floor stripe), Shooter (keeps distance, fires dodgeable spheres).

**Waves:** wave N is `6 + 4N` enemies plus extra per player, with a 10 s break between. Every 3 waves
you draft 1 of 3 upgrade cards, locally per player. At 0 HP you are downed: you crawl, can still fire
the pistol, and have a 20 s bleed-out ring. A teammate holding E for 2.5 s brings you back at 35 % HP.

---

## Running the project

1. Unity Hub → **Add** → the `Overrun` folder → **Unity 2022.3.30f1**, Built-in render pipeline.
2. On import, `Assets/Editor/OverrunSceneSetup.cs` creates `Assets/Scenes/Main.unity` with a single
   `Bootstrap` object, adds it to Build Settings and opens it. If anything goes wrong:
   **Overrun → Rebuild Main Scene**.
3. Press **Play**.

Works with Input Manager, Input System 1.7.0, or Both.

```
Assets/Scripts
  Core/       Bootstrap, GameSession (waves/phases), GameInput, Util/Layers
  Net/        UdpTransport, NetWriter/NetReader, NetTypes, PoseBuffer, NetManager
  Player/     PlayerAvatar (Local/Bot/Remote), HumanRig, BotBrain, PlayerManager, PlayerStats
  Enemies/    Enemy (FSM + steering), EnemyBuilder, EnemyDef, EnemyManager, RagdollLite
  Weapons/    WeaponDef, CombatSystem, EnemyProjectile
  World/      ArenaBuilder, Barrel, NetProp, Pickup, PickupManager
  UI/         UIFactory, UIManager, MenuView, HudView, UpgradePickerView, GameOverView
  Rendering/  MatLib, Fx, CameraRig, SkyController
  Audio/      ProcAudio, AudioManager
Assets/Resources/Shaders   Toon (+ _Flash), Ground, Additive, Particle, Sky
```

---

## Known limits

- Movement trusts the client, clamped only to the arena. Server-side speed validation is the next step.
- Ragdolls are simulated per-client and drift slightly between peers. This does not affect gameplay —
  body parts collide with nothing (layer matrix in `Bootstrap`).
- No lag compensation on hitscan; the host raycasts against present-time enemy positions.
- No NAT traversal or relay, so internet play needs a forwarded port or a VPN.

## Tech

Unity 2022.3.30f1 · Built-in render pipeline · Input System 1.7.0 · raw `System.Net.Sockets` UDP ·
no imported assets beyond shaders.

---

Подробный разбор на русском: [README.ru.md](README.ru.md)
