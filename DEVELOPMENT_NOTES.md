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

Start the Game now opens a private two-player host/join menu. The host shares a Relay code; the guest marks Ready and the host chooses Start Together. The original intro and eye-opening remain before gameplay, with a ready handshake that waits for both players. The new menu uses the existing gold/dark pixel style and click sound.

Unity Netcode for GameObjects and Unity Transport carry poses and reliable host-authoritative world updates through Unity Relay. Each copy owns its own camera and controls and renders an animated partner hiker. Personal inventory remains separate; cave parts, cabin progress, generator, radio, optional trail events, rescue and ending are shared. The online generator/radio use their two-person requirements even in the Editor.

The host retains the guest's inventory layout, health, position and radio request sequence during a disconnect. Reconnect uses a private seat token and rebuilds the guest scene from the host baseline. The host must remain running: there is no host migration, durable save or restore after the host exits. Losing an operator releases their puzzle station. Returning to the menu closes the session cleanly.

Validation used two standalone development players connected through real Relay (not a LAN-only substitute). 24 functional checks cover lobby, ready gating, loading, avatars/camera ownership, online pause, guest pickups, backpack movement, consumables, shared cabin/cave parts, two-person generator and radio, shared trail radio, reconnect, rescue/ending and host exit. Tests used position fixtures to reach gameplay checkpoints rather than walking the full route. Eight separate Play Mode checks verify that batched live snapshots preserve radio/generator sound while reconnect baselines do not replay it. The development-only command surface is excluded from release builds.

A two-physical-PC playthrough, new-player usability session and poor-network testing remain before wider release. Smelling-salts co-op revival was added in the follow-up below. Persistent saves and a broader game-over recovery flow remain future work.
## Smelling salts revival - 2026-11-22

The imported PS1 smelling salts bottle is now a real collectible (two near the crash spawn, one near the cabin, one near the generator). Select it in the hotbar and press E while looking at an unconscious partner within 2 metres, with a clear line of sight. One successful revive consumes one bottle and restores 35 HP. Both host and guest are supported. Downed players see recovery guidance; their partner sees a DOWN label and instructions. If both players are down, return to the menu for a new session.

The host validates inventory ownership, partner status, connection, distance, aim and obstruction. Health revision updates prevent stale pose packets from undoing a revival. A downed guest remains down on reconnect and can subsequently be revived. Revival restores movement, physics, inventory and item use, including when the backpack was open at the time of the fall. Food/water still cannot revive. Network protocol 2 requires both peers to use the updated build.

17 recorded functional checks passed in two standalone processes over real Relay; tests include both revival directions, actual fall damage, reconnect while down, repeated use without consuming another bottle, invalid targets/range/obstruction and backpack-open fainting. Position fixtures were used. Pure presentation checks verified down/upright partner rotations and non-null item texture/icon. The final test logs contained no managed exceptions. A two-physical-PC playthrough remains outstanding.
