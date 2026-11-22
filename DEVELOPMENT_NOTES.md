# VA — remaining work

## Contextual tutorial — implemented

The mountain scene now contains **VA Contextual Tutorial**. A fresh run waits until the intro video and eye-opening animation have released gameplay, then introduces looking and moving. One small card appears at a time, above the health bars. It never freezes gameplay or captures clicks.

- Move the mouse to look around; use **WASD** to walk. The hints finish after actual camera movement and travel.
- **F** appears when looking at an eligible nearby pickup or interactive object. Collecting supplies or opening an inspection completes it.
- **Tab** is introduced after obtaining supplies; **1–4** teaches selecting an occupied hotbar slot.
- **M** opens the map and **Esc** opens the pause menu. Opening these screens completes their hints.
- When carrying the lantern near the cave, the tutorial explains selecting it and using **E**. It also explains moving the lantern out of the backpack when necessary. Actual lantern light completes this hint.
- **H** dismisses the current hint. Completed or dismissed hints stay hidden for that run; a new game starts a fresh tutorial.
- Cards stay hidden during the intro, menus, puzzle inspections, trail events, unconsciousness, and the rescue sequence. They do not change quest, inventory, health, or rescue state.

Still to do: observe a first-time player completing the tutorial and the full adventure, then adjust wording or timing based on where they hesitate. Internet co-op is now integrated; see the section below.

## In-game menu

The gameplay scene now has an Escape menu with Resume, Settings, Return to Menu, and Quit. Settings share the main menu's saved volume, mouse sensitivity, and fullscreen preferences. Exiting the current run requires confirmation. Existing map, inventory, and puzzle screens handle Escape before the pause menu.

The menu pauses offline Editor testing. In online co-op it suspends only the local player's input; the shared world and sound continue. The exit confirmation tells the host that leaving ends the session for both players.


## Tutorial verification

The contextual tutorial passed 35 behavior checks, including a successful interaction that does not open a screen. The actual eye-opening sequence was checked separately with video playback omitted: hints stayed hidden throughout the reveal, then a fresh tutorial began. The card layout was inspected at 1280×720 and 1024×768.

The existing intro video stalled at frame 0 in two automated Editor runs (including a focus attempt), and the existing fallback continued into gameplay. No video code or media was changed in this task. Follow-up: the packaged Windows release played the intro through its later crash-site shot and continued into gameplay while a Relay partner waited; both then completed the shared map handshake. This verifies the normal packaged startup flow on this computer.

## Internet co-op - implemented 2026-11-22

Start the Game now opens a private two-player host/join menu. The host shares a Relay code; the guest marks Ready and the host chooses Start Together. The original intro and eye-opening remain before gameplay, with a ready handshake that waits for both players. The connection menu now follows the moonlit main-menu artwork, pale pixel text and red accents, with the existing click sound.

Unity Netcode for GameObjects and Unity Transport carry poses and reliable host-authoritative world updates through Unity Relay. Each copy owns its own camera and controls and renders an animated partner hiker. Personal inventory remains separate; cave parts, cabin progress, generator, radio, optional trail events, rescue and ending are shared. The online generator/radio use their two-person requirements even in the Editor.

The host retains the guest's inventory layout, health, position and radio request sequence during a disconnect. Reconnect uses a private seat token and rebuilds the guest scene from the host baseline. The host must remain running: there is no host migration, durable save or restore after the host exits. Losing an operator releases their puzzle station. Returning to the menu closes the session cleanly.

Validation used two standalone development players connected through real Relay (not a LAN-only substitute). 24 functional checks cover lobby, ready gating, loading, avatars/camera ownership, online pause, guest pickups, backpack movement, consumables, shared cabin/cave parts, two-person generator and radio, shared trail radio, reconnect, rescue/ending and host exit. Tests used position fixtures to reach gameplay checkpoints rather than walking the full route. Eight separate Play Mode checks verify that batched live snapshots preserve radio/generator sound while reconnect baselines do not replay it. The development-only command surface is excluded from release builds.

A two-physical-PC playthrough, new-player usability session and poor-network testing remain before wider release. Smelling-salts co-op revival was added in the follow-up below. Persistent saves and a broader game-over recovery flow remain future work.
## Smelling salts revival - 2026-11-22

The imported PS1 smelling salts bottle is now a real collectible (two near the crash spawn, one near the cabin, one near the generator). Select it in the hotbar and press E while looking at an unconscious partner within 2 metres, with a clear line of sight. One successful revive consumes one bottle and restores 35 HP. Both host and guest are supported. Downed players see recovery guidance; their partner sees a DOWN label and instructions. If both players are down, return to the menu for a new session.

The host validates inventory ownership, partner status, connection, distance, aim and obstruction. Health revision updates prevent stale pose packets from undoing a revival. A downed guest remains down on reconnect and can subsequently be revived. Revival restores movement, physics, inventory and item use, including when the backpack was open at the time of the fall. Food/water still cannot revive. Network protocol 2 requires both peers to use the updated build.

17 recorded functional checks passed in two standalone processes over real Relay; tests include both revival directions, actual fall damage, reconnect while down, repeated use without consuming another bottle, invalid targets/range/obstruction and backpack-open fainting. Position fixtures were used. Pure presentation checks verified down/upright partner rotations and non-null item texture/icon. The final test logs contained no managed exceptions. A two-physical-PC playthrough remains outstanding.

## Main menu and connection screen styling - 2026-11-22

Host, Join, session lobby, reconnect and waiting screens now use the main menu's pale pixel lettering, red rules and red selection arrows. The moonlit ruins and VA title remain visible during connection setup. Opening online choices hides the original main-menu buttons; returning restores their keyboard selection. The main-menu composition keeps resizing while online choices are open. The creator credit reads exactly "Made by Efe Aksoy und Lysander Sieber" and is saved in the main-menu scene, with an idempotent runtime fallback.

Validation: live Play Mode frames advanced; main/choice/join/lobby captures were visually inspected. A real Relay host lobby returned a six-character code and kept Start Together disabled without a ready partner. Invalid-code feedback, clearing the error on Back, main-menu restoration, Settings access, selection arrow and a single creator-credit instance were checked. No networking or quest rules changed in this styling update.

## Centered menu layout correction - 2026-11-22

The main choices, online choice/Join/lobby content, and Settings panel now align to the screen centre beneath the VA title. Buttons use centred labels, symmetric padding, larger type and red arrows positioned beside the selected label. The online panel's rightward offset, redundant border and extra capacity caption were removed. The requested creator credit remains visible at the bottom.

Both canvases use a single uniform reference-composition fit; neither horizontal nor vertical scaling can independently compress the artwork or text. Real Game View resolutions were set to 1920x1080, 1024x768 and 2560x1080 before native-size capture (capture resizing alone is not a responsive-layout test). Verified centres: 960, 512 and 1280 respectively; X and Y scales match. Letterboxing preserves the original art proportions at other aspect ratios.

Live checks passed for private Relay hosting, a six-character join code, Copy, Start Together disabled without a partner, invalid join-code feedback, error clearing on Back, keyboard selection, menu/Settings return, one creator-credit instance, and no new runtime errors. The user-approved preview was stopped for editing; temporary Game View sizes and runtime overrides were restored. Existing networking and quest behaviour are unchanged.

## Single-player adventure - 2026-11-22

Start the Game now opens a centred mode choice: Single Player, Play Together, Back. Single Player uses the existing intro video and eye-opening sequence without starting Unity services, Relay or a network world. Play Together leads to the existing private Host/Join flow. Mode selection is explicit; a co-op host waiting for a guest does not receive solo puzzle rules. A busy or closing online session cannot start a solo run.

The cabin and cave remain unchanged. In solo, F latches the generator safety lever so the same player can walk to Start; the generator still requires both parts, correct wiring and its timed startup. Antenna alignment remains saved when the solo player leaves the roof, allowing that same player to tune and transmit at the ground radio. Signal stability and transmission timing remain required. Online authority always retains the two-person generator/radio rules. Quest instructions identify the selected mode rather than referring to an Editor-only test.

Offline Escape pauses the game, including a production solo run. The finished rescue intentionally keeps its cinematic camera/input lock; Escape now allows the pause menu over this completed ending so Return to Menu works. Active puzzle modals and the ongoing rescue still block the pause menu. A downed solo player can return to the menu and start again; saves and self-revival have not been added.

Validation: a standalone development player completed the cabin, cave, generator, radio and rescue ending through normal interaction/authority requests with position/aim fixtures to skip long walks. The intro video was observed playing and emitted its natural completion event. Incorrect cabin code and wiring were rejected. Lever latching, retained antenna alignment, one rescue sequence and absence of an online world were checked. A real Relay host lobby still produced a six-character code and could not start alone. Leaving that lobby re-enabled Single Player, and a fresh solo run reset its quests. Downed return-to-menu passed in the standalone player; ending Escape/return passed in the Editor. Model checks cover solo rules and existing generator/radio regressions. These checks do not replace a full manual walking route or a two-physical-PC playthrough.

## Cellular station movement repair - 2026-11-22

The station had been moved and rotated while Puzzle 4 - Emergency Radio Signal remained a separate scene root. The mission hierarchy was transformed from the original station installation frame into the user's saved station pose, then parented beneath the top-level PS1_Cellular_Station. It now includes the ground radio/power gate, rooftop antenna controls, approach/hover/touchdown markers, animated helicopter, rescue camera and radio audio. Move or rotate this entire top-level station object for future map edits; moving only its internal visual mesh will not relocate the complete setup. No quest IDs or object references were replaced. The original touchdown offset and aircraft root height were preserved to keep the skids on the deck and the rotor clear of the tower.

Validation: temporary translation and rotation followed seven mission transforms to within 0.001 metres, then restored and saved the user's tower pose (-194.55, 65.42, -16101.15; yaw about 102.427 degrees). A fresh Play Mode mission test checked the unpowered radio, generator-powered station lights, normal antenna/radio interaction rays, tuning/transmission, animated rescue flight, exact touchdown, rotor audio shutdown and ending artwork. The flight travelled 81.82 metres, with zero final touchdown error and at least 0.17 metres conservative tower clearance. The clearance check uses mesh bounds in their own rotated coordinate frame; a world-axis-aligned box overestimates the rotated tower's occupied area. This placement test supplied completed generator state as a fixture; the generator itself was completed normally in the standalone solo test above.

The saved map is Assets/_Recovery/0 (1).unity. The updated Windows release and verification artifacts are in the workspace outputs/SinglePlayer_20261122 folder. Development-only test commands are excluded from the release, runtime control is disabled for both development and release builds again, and temporary Editor background/auto-tick overrides were restored.


## Final polish pass — 2026-11-22

Mouse/pointer look now uses pixel travel without multiplying it by frame duration again. Sensitivity is calibrated to the former 60 FPS behaviour; gamepad and joystick look remain time-based. A persistent frame-pacing component limits the main menu and offline pause to 60 FPS, and gameplay to 120 FPS. It does not slow an unfocused online host and restores the previous target when disabled. Existing VSync settings remain untouched.

The map shortcut sits at the bottom right, clear of the cave's objective panel. Map labels update ten times per second while the map is open instead of formatting fresh strings every rendered frame. During rescue, gameplay overlay canvases and the local player's body/hands are hidden, while world-space labels, subtitles, ending artwork, pause and connection overlays remain available. Original renderer/canvas states are restored when the cinematic releases. Rescue subtitles now last at least as long as the voice clip. Rotor audio drops to 30% during the rescue voice and smoothly returns over 1.25 seconds afterward. Fixed sound sources no longer change pitch as the listener moves, and rescue dialogue has higher audio priority. The camera near plane is 0.08 m, reducing clipping when inspecting nearby objects.

Authority validation reads primitive properties instead of allocating defensive snapshots solely to inspect actor IDs and revisions. Public snapshots remain independent copies; puzzle requirements, authority checks and transport contracts are unchanged. In a 240-frame idle Editor sample, generator and radio update allocations dropped from 328/680 bytes per frame to zero. Whole-Editor frame timings are not a standalone hardware benchmark; the after sample also includes the new frame limit.

Validation includes generator/radio model regressions, actual pointer input replay at 30 and 120 FPS, physical walks through the cave corridor and up the relocated station stairs, native 1280x720 and 1024x768 HUD checks, offline pause/mute/return checks, and a full antenna-to-rescue presentation test using a powered-generator fixture. Both physical routes finished grounded at 100 HP. The rescue test verifies normal interaction rays, tuning/transmission, rotor animation and clearance, exact landing, dialogue ducking/recovery, hidden gameplay HUD/body, ending artwork and Escape access. The generator's running smoke and station lights remain active when powered. Missing-script and material audit found none. Existing cave lighting and tower lighting were retained after visual checks; no mission geometry or rules were redesigned.

The compilation CLI wait stalled once even though the Editor had reloaded the scripts successfully; only that CLI process was stopped. Subsequent Editor checks and the final Player build validate the compiled project. A first-time full walking playthrough, two physical computers and lower-end hardware testing remain release-readiness work.

