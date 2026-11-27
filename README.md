# FILLER

**A multiplayer VR horror game for Meta Quest + PC VR.** You're a lemur. Your arms are your legs.
Lemur Land closed years ago, but its mascot, **Filler**, is still walking the park. He's still smiling, and he can hear you.

> Made by **calm.chasm**. Inspired by the feel of GILLA and Gorilla Tag. All of FILLER's code, characters and world are original.

---

## What's in the game

| | |
|---|---|
| **Movement** | Gorilla-Tag-style arm locomotion with a classic, floaty feel. Push off floors and walls, and climb anything. |
| **Players** | Lemurs with glowing eyes and ringed tails, plus cosmetic hats and fur. |
| **Map** | Lemur Land, an abandoned theme park. It has the Ticket Plaza lobby, Funhouse, Carousel, Drop of Doom tower, a STAFF ONLY building, the Log Flume and a Spectator Booth. |
| **Monster** | **Filler**, the broken park mascot. He **hears your voice chat**, **hears your movement** and **sees your flashlight**. |
| **Lobbies** | 10 players. You can play public matchmaking per mode or **private rooms with 4-digit codes**. |
| **Economy** | You earn **tickets** each round and spend them on cosmetics at the wrist Ticket Booth. |
| **Look** | Retro PS1 horror, with vertex wobble, warped textures, colour banding, low-res rendering and thick fog. |
| **UI** | A **wrist watch** that always shows the timer, mode, tickets and a **noise meter**. Turn your palm to your face to open the menu. |
| **Safety** | Mute and report players, basic anti-cheat, and **Lantern Night Light** (a gentler mode for younger players). |

### The 4 modes

1. **LOOT RUN** has the team explore the park and grab prizes. You drop them in the **Prize Counter** to build the ticket pot. Find the **staff keycard** to open the STAFF ONLY building, where the big prizes are. Clock out at the turnstiles. Filler hunts you the whole time.
2. **BE FILLER** makes one random player the monster for **2 minutes**. Every **45 seconds** a **sonar ping** shows every survivor through the walls. Caught players watch the **monster cam** in the Spectator Booth.
3. **LOG FLUME** is a race across sinking logs. Touch the water and *the thing in the water* gets you. The first player across gets bonus tickets.
4. **ESCAPE RUN** starts with the power out and the gates locked. Fix **3 fuse boxes** as a team. Each fix makes a loud clank that Filler comes to check. Then get out through the back gate before the timer ends.

### How Filler finds you

- **Voice:** the louder you talk, the further away he hears you (about 12 m when talking, up to 32 m when shouting). Watch the noise meter on your watch.
- **Movement:** slamming into walls is loud, and gentle climbing is quiet.
- **Flashlight:** it lets you see, but he can see it too, from 30 m.
- **Up close:** he sees you if you're within about 6 m and in front of him.

He plays a broken music box the whole time, so you can hear him coming. It speeds up when he's chasing someone.

---

## Controls

| Input | Action |
|---|---|
| Swing your arms against surfaces | Move, jump and climb |
| **Grip** (near a prize) | Pick up or throw a prize. Also hold it in a fuse box to fix the fuse |
| **A** (right) | Flashlight on/off |
| **Y** (left), or turn your left palm to your face | Open the wrist menu |
| Right index fingertip | Press wrist menu buttons |
| Right stick | Snap turn (you can turn it off in Settings) |

---

## Setup (about 15 minutes)

You need **Unity 6 (6000.0 LTS or newer)** with **Android Build Support** (it includes the OpenJDK and Android SDK/NDK).

1. **Open the project.** In Unity Hub, click **Add > Add project from disk** and pick this folder. Unity installs the packages in `Packages/manifest.json` (URP, OpenXR, XR Management, AI Navigation, Input System).
2. **Import Photon PUN 2.** Get [PUN 2 - FREE](https://assetstore.unity.com/packages/tools/network/pun-2-free-119922) from the Asset Store and import it. When the PUN wizard opens, paste your **App ID** from the [Photon dashboard](https://dashboard.photonengine.com) (create a *PUN* app).
   - *Optional, for voice chat:* import [Photon Voice 2](https://assetstore.unity.com/packages/tools/audio/photon-voice-2-130518) and create a *Voice* app ID. Without it, FILLER still reads your mic for the noise system, but players can't hear each other.
3. **Set up URP.** Choose **FILLER > Setup URP for Quest**. This makes a Forward-rendering URP asset and assigns it.
4. **Set up XR.** In **Edit > Project Settings > XR Plug-in Management**:
   - On the **Android** tab, tick **OpenXR**. Under OpenXR, enable the **Meta Quest Support** feature group and add the **Oculus Touch Controller Profile**.
   - On the **Windows** tab, tick **OpenXR** and add the **Oculus Touch Controller Profile** (and Valve Index if you want it).
   - Set the render mode to **Single Pass Instanced**.
5. **Build the world.** Choose **FILLER > Build Greybox Park**. This creates the whole scene (`Assets/FILLER/Scenes/FillerPark.unity`), the layers (8 Player, 9 Loot, 10 Monster), the materials, the nav mesh and the `NetworkLemur` prefab.
6. **Test in the editor.** Select **Systems** and tick **Offline Mode** on *NetworkBootstrap*. Plug in your Quest with Link (or use SteamVR) and press Play.
7. **Build to Quest.** In **File > Build Profiles**, switch to Android with Texture Compression **ASTC**, then **Build And Run** with the headset plugged in.

### Voice chat (if you imported Photon Voice 2)

- On **Systems**, add **PunVoiceClient** (it was called *PhotonVoiceNetwork* in older versions).
- On the rig's **Head (camera)**, add a **Recorder** and set it as the Primary Recorder. `VoiceNoise` finds it automatically.
- Open `Resources/NetworkLemur` and add **PhotonVoiceView** and a **Speaker** to the root (it uses the AudioSource on *Head*).
- Mute and report on the wrist menu already work with these.

---

## Project layout

```
Assets/FILLER/
  Editor/      FillerBuilder (builds the park), FillerProjectSetup (URP)
  Shaders/     PS1Lit, SonarSeeThrough, FillerText
  Scripts/
    Core/      constants, XR input, tracked nodes, local settings
    Movement/  ArmLocomotion, LocalRig, SnapTurn, SurfaceSlip
    Network/   NetworkBootstrap (matchmaking + room codes), NetworkPlayer, NoiseSystem/NoiseRelay
    Gameplay/  loot, grabbing, Prize Counter, keycard + doors, fuse boxes, exits, logs, flashlight,
               voice/movement noise, tickets + cosmetics, sonar, monster cam, jumpscare, Night Light
    Monster/   FillerMascotAI
    Modes/     RoundManager + LootRun / PlayAsMonster / LogFlume / EscapeRun
    UI/        WristMenu, WristButton
    Safety/    PlayerSafety (mute/report), AntiCheat
    Visual/    RetroSettings, FlickerLight, ShaderRefs
    Audio/     ProceduralAudio (every sound is generated in code for now)
```

There are no art or audio files yet. Everything is built from primitives and generated textures and sounds, so you can swap in real models and recordings piece by piece.

## Things to know / next steps

- **Tickets are saved on the device** (PlayerPrefs). Before release, move them to a server (PlayFab, etc.) so they can't be edited.
- **Anti-cheat is basic.** It stops speed hacks, teleports and long-range tags, but a determined modder needs server-authoritative checks to stop.
- **Reports** are saved on the device and can be POSTed to your own moderation server (`PlayerSafety.reportWebhookUrl`). Don't put a Discord webhook in a public build.
- **Use URP Forward rendering, not Forward+.** The PS1 shader's flashlight lighting needs it, and *Setup URP for Quest* handles this.
- **Wrist menu angles** depend on the controller. If the menu pops open at the wrong time, change `watchOffset`/`panelOffset` and the palm check in `WristMenu`.
- The code compiles against API stubs, but it hasn't been run in a headset yet. Expect to tune numbers (speeds, hearing ranges, text sizes) on the first playtest.

## Credits

- Game by **calm.chasm**
- The arm locomotion approach follows the open-source **GorillaLocomotion** by Another Axiom (MIT). See `THIRD_PARTY_NOTICES.md`.
- Networking by Photon PUN 2 / Photon Voice 2 (imported separately, under their own licences).
