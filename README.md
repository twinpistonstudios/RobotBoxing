# Iron Knuckle — Robot Boxing

Unity (6000.6, URP) robot boxing game for Android and Windows. Build a fighting robot from 84 parts, upgrade it,
and fight in three arenas — against the AI, through a career, or against a friend online.

![Trailer](Docs/trailer_poster.jpg)

**Trailer:** [`Docs/IronKnuckle_Trailer.mp4`](Docs/IronKnuckle_Trailer.mp4) (recorded in-game, see below)

## Features

- **Realistic metal robots** – physically based armour and steel joints with reflections, normal-mapped panels,
  scratches and wear (a cartoon look is still available in Settings → REALISTIC: OFF).
- **Three arenas**
  - **Steel Dome** – championship stadium: four tiered stands, lighting rig with light beams, video cube,
    press row, corner stools, LED apron.
  - **Rust Barn** – country rodeo barn: octagonal log fence, dirt and straw, hay bales, roof trusses with
    swinging pendant lamps and string lights, a bar with bottles, neon signs, wagon wheels.
  - **Scrap Pit** – underground cage: chain-link octagon, steel deck, shipping containers, catwalk, rotating
    red beacons, steam vents, scrap heaps.
- **Living crowds** – thousands of spectators with faces (eyes, pupils, brows, ears, noses, mouths, beards),
  hair, cowboy hats, caps, drinks and glow sticks; they cheer, jump and fire camera flashes after big hits.
- **Fight feel** – input buffering, faster follow-ups after clean hits, hit-stop on every clean punch, head and
  torso snap back from impacts (spring physics), weight shift into punches, knockout slow motion.
- **Cinematics** – pre-fight crane shot and fighter name cards, slow-motion knockout orbit.
- **Two camera views** – corner (over the shoulder) and ringside broadcast angle (key `C` / CAM button).
- **Online versus** – peer-to-peer over UDP, no account or server: host on one device, the other finds it on
  the same Wi-Fi or joins by IP. The host runs the fight; the client streams its controls.
- **Career, garage and upgrades** – 4 leagues / 12 opponents, parts shop, part levels, presets, paint & finishes,
  special abilities and passives, daily bounty.

## Controls

| Action | Keyboard | Gamepad | Touch |
| --- | --- | --- | --- |
| Move | WASD / arrows | Left stick | Joystick |
| Jab / Cross | J / K | X / Y | JAB / CROSS |
| Hooks / Uppercut | U, O / I | B / A | HOOK / UPPER |
| Guard (hold) | Space, L, Shift | LT | GUARD |
| Slip left / right | Q / E | LB / RB | SLIP buttons |
| Specials | 1 / 2 | RT / D-pad up | SPECIAL buttons |
| Camera view | C | Select | CAM |
| Pause | Esc / P | Start | II |

## Online versus

1. Both players open **ONLINE VERSUS** and enter a fighter name.
2. One player picks an arena and taps **HOST MATCH** (their local address is shown).
3. The other taps **FIND MATCHES ON THIS NETWORK** and picks the host, or types the host's IP and taps **JOIN**.

Over the internet the host must forward UDP port **47777** on their router and share their public IP.

## Building

- Open the project in Unity 6000.6 (URP).
- **Tools → Iron Knuckle → Rebuild Full Project** regenerates materials, data and all scenes.
- **Tools → Iron Knuckle → Build Android APK** / **Build Windows Player**.

Asset generators (Python 3 with `pillow`, `numpy`; `imageio-ffmpeg` for the trailer):

| Script | Output |
| --- | --- |
| `Tools/generate_robot_parts.py` | robot part meshes |
| `Tools/generate_textures_hd.py` | robot / ring textures (2048–4096 px) |
| `Tools/generate_env_textures.py` | wood, dirt, concrete, chain-link, rust, neon signs |
| `Tools/encode_trailer.py` | MP4 from recorded trailer frames |

### Recording the trailer

```
Builds/Windows/IronKnuckle.exe -screen-width 1920 -screen-height 1080 -ikTrailer Builds/TrailerFrames
python Tools/encode_trailer.py Builds/TrailerFrames Docs/IronKnuckle_Trailer.mp4
```

Other command-line modes: `-ikShots <folder>` (review stills), `-ikNetHost` / `-ikNetJoin <ip>` (online self-test).

## Tests

EditMode tests (`Assets/Tests/EditMode`) cover the database, combat maths, save/backup, input buffering,
graphics defaults, network serialisation and the arena build list.
