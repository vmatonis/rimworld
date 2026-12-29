# Hearthlight

Ten original instrumentals for RimWorld 1.7. A little clarinet tune drifts through the daytime market. At night the cello and harp come out. When a raid arrives, plucked strings and a low synth pulse pick up the pace.

## Install and play

1. Extract `Hearthlight-0.1.0.zip` into RimWorld's `Mods` folder. You should have `Mods/Hearthlight/About/About.xml`. From a source checkout, copy the `About`, `Defs`, `Patches` and `Sounds` folders into `Mods/Hearthlight`.
2. Enable **Hearthlight** after Core and any official expansions, then restart RimWorld. No DLC, Harmony or additional mods are required.
3. Load an existing colony or start a new one. Adjust **Music volume** in the game's audio options. RimWorld still chooses when to start a track, pause between songs and fade into danger music.

Disable Hearthlight and restart to restore the original score. The mod leaves game files and saves alone.

## Track list

| # | Track | Length | When it plays |
| --- | --- | --- | --- |
| 01 | A Light in the Window | 2:18 | Main menu and peaceful play |
| 02 | Radish Moon | 2:36 | Day |
| 03 | Windmill Market | 2:12 | Day |
| 04 | Glasshouse Orbit | 2:38 | Peaceful play |
| 05 | Glowcap Grotto | 2:32 | Peaceful play |
| 06 | Snow on the Telescope | 2:47 | Night |
| 07 | Porchlight Constellations | 2:30 | Night |
| 08 | All the Way Home | 2:48 | Credits and peaceful play |
| 09 | Before the Rain | 2:24 | Danger |
| 10 | Violet Patrol | 2:30 | Danger |

The album runs **25:15**. The four all-hours tracks join two daytime or two nighttime tracks. During danger the game chooses from the last two tracks. All ten are original recordings made with OpenAI Sound, edited and level-matched for background listening, and packaged as 48 kHz stereo Ogg Vorbis.

## Compatibility

Hearthlight replaces the stock background rotation using XML. It keeps existing song IDs available for references and redirects the menu, credits and named stock music sequences. It leaves alerts, weather, sound effects and music from in-world instruments alone.

The patch targets the game's `Songs/` audio paths. Other music mods using those paths can be suppressed, and mods adding their own paths can still play. Use Hearthlight as the only soundtrack mod for an exclusive playlist. Core is the tested configuration. Expansion-specific events still need live checks.

## Verify and package

From the repository root, run the following with the .NET 10 SDK and a local RimWorld 1.7 installation. For a custom location, set `RIMWORLD_MANAGED` to the directory containing `Assembly-CSharp.dll`.

```sh
dotnet run --project Hearthlight/Tests -c Release
```

The check applies the patches to Core's song definitions with RimWorld's XML reader, verifies the rotation and clip references, checks the ten Vorbis files and creates the install ZIP in `Hearthlight/dist/`. The game needs only XML and audio.

### In-game check

1. Restart with Hearthlight enabled. Listen for **A Light in the Window** at the menu and let it loop.
2. Load a colony and follow playback through daylight and nightfall. In developer mode, the Music Debugger shows the current song ID and the wait until the next song. Use **Stop** and **Start** to sample more tracks.
3. Trigger a raid or use the debugger's danger override. Listen for **Before the Rain** or **Violet Patrol**, then return to peace. Check that the music slider changes the score and that alerts and weather remain audible.
4. Check **All the Way Home** at the credits and look for missing clips or patch errors in the log. Disable the mod and restart to confirm the original music returns.
