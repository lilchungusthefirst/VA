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

Still to do: observe a first-time player completing the tutorial and the full adventure, then adjust wording or timing based on where they hesitate. Online co-op remains a separate future integration.

## In-game menu

The gameplay scene now has an Escape menu with Resume, Settings, Return to Menu, and Quit. Settings share the main menu's saved volume, mouse sensitivity, and fullscreen preferences. Exiting the current run requires confirmation. Existing map, inventory, and puzzle screens handle Escape before the pause menu.

The menu pauses the current local game. When online co-op is implemented, its pause behavior must be adapted so one player's menu does not freeze the shared session.


## Tutorial verification

The contextual tutorial passed 35 behavior checks, including a successful interaction that does not open a screen. The actual eye-opening sequence was checked separately with video playback omitted: hints stayed hidden throughout the reveal, then a fresh tutorial began. The card layout was inspected at 1280×720 and 1024×768.

The existing intro video stalled at frame 0 in two automated Editor runs (including a focus attempt), and the existing fallback continued into gameplay. No video code or media was changed in this task. Normal focused-player video playback still needs verification before calling the entire Start Game flow tested.
