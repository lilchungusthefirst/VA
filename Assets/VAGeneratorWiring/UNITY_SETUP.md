# VA Grind — Puzzle 3: Generator Wiring

## Status and compatibility

Built against the inspected Unity project `C:\Users\Efeak\Documents\VA_GIt\VA`, Unity **6000.5.10f1**, its compiled game assemblies, and current source scripts. The mountain scene is **Assets/_Recovery/0 (1).unity**.

**The live project has not been modified.** Its directory is outside this session's writable workspace. This package contains the complete project-specific source integration and an additive scene installer. It is not the earlier generic generator ZIP. Import this package only; do not also add that older standalone F/inventory implementation.

Existing F, E, Tab, hotbar, inventory, movement, climbing, stamina and health scripts are not overwritten. No multiplayer transport is installed in the current project. The state/request/replica contract is implemented; online co-op transport is not connected or tested.

## Install in the existing project

**Already imported and seeing the footprint error?** Replace only
`Assets/VAGeneratorWiring/Editor/GeneratorSetup.cs` with the file at the same path in this updated ZIP.
Keep your existing `.meta` file. Wait for compilation, then run
**Tools > VA > Generator Wiring > Install In Mountain Map** again. Do not rerun the file installer:
it correctly refuses to overwrite an existing generator folder.

The corrected placement accepts the actual Arctic `Ground collision` mesh tiles and excludes them
from obstacle checks. It checks 416 sites on rings from 6 to 48 metres, preferring no more than
8 cm height variation and retaining the existing 15 cm maximum. Ice, props, walls and roofs
remain excluded. The original six positions were all too uneven.

1. Extract the complete ZIP into a folder.
2. Save your working scene, then close this Unity project.
3. Open PowerShell in the extracted **VAGeneratorWiring** folder and run:

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\InstallToProject.ps1
   ```

   The default destination is the inspected project above. To use a moved copy, add `-ProjectRoot 'C:\Your\UnityProject'`. The installer checks the existing integration scripts against the recorded hashes, backs up the mountain scene outside Assets, and copies only `Assets/VAGeneratorWiring`. It refuses to overwrite an existing generator folder. If a hash changed, stop and inspect the changed API; do not bypass that check blindly.

4. Reopen Unity and open **Assets/_Recovery/0 (1).unity**. Wait for script compilation to finish with no errors.
5. Choose **Tools → VA → Generator Wiring → Install In Mountain Map**.
6. Save the scene. Select **Puzzle 3 - Generator Wiring** to inspect or reposition the station.

No manual Inspector wiring is required for the existing one-player scene. The editor installer finds the installed Lantern Symbols puzzle, the existing player integration, and the mountain lookout tower nearest the cave. It creates the generator, six interaction targets, wiring UI, physical service clue, animated engine and lever, original procedural sound assets, three tower lights and a radio power gate. It appends one procedural forest clearing while preserving existing clearings. It never rebuilds either previous puzzle or replaces the tower prefab.

If every candidate is blocked, it leaves scene objects unchanged and reports rejection counts. Create an Empty GameObject on a clear patch of the mountain map, select it, and choose **Tools > VA > Generator Wiring > Install Near Selected Marker**. This searches at and around your marker with the same ground and obstacle validation; no C# call is required.

## Objects and Inspector references

| Object | Connections created automatically |
|---|---|
| Puzzle 3 - Generator Wiring | `GeneratorPuzzleState`: Puzzle Id `generator-01`, Is Authority on, Lantern Puzzle = existing `lantern-cave-01`, six action targets |
| Generator Machine | Static collision; visually vibrating engine, rotating octagonal flywheel |
| Wiring Access Panel | Existing `CabinInteractable` Kind = Action → GeneratorAction Panel |
| Fuse Socket / Cable Reel Socket | Existing F action → InstallFuse / InstallSpool |
| Safety Lever Station | Existing F press begins hold; F release, leaving aim/range, unconsciousness or lost focus ends hold |
| Generator Start Button | Existing F action → Start; requires another actor at the lever |
| Fire Lookout Tower Lamps | Three real Light components and visible glow meshes, off until authoritative power |
| Puzzle 4 - Emergency Radio Power Gate | `GeneratorRadioPower`, visible powered LED, radio-off/radio-ready prompt |
| Capsule → VA Cabin Local Player → Generator Local Player | `GeneratorPlayer`, `GeneratorWiringUI`, separate `VAGameplayBridge` referencing the existing movement/hotbar/backpack/health |

The tower is the existing mountain instance near **(342.095, 67.52, -17173.814)**. The generator searches within 48 metres of it. The current terrain data has shallow candidate patches about 32-36 metres away; Unity still checks actual scene obstacles before selecting one. The cave is about 328 metres south. The showcase tower near the origin is not selected. Controls sit approximately **0.7 metres** above ground to match your scaled character. The radio terminal is at ground level; this does not add a tower-climbing system.

The lamps are grouped under the new puzzle root but placed at the tower's world pose. If you later move the tower, reposition the **Fire Lookout Tower Lamps** group to match it; moving the generator root also moves its lamps.

## Play sequence

1. Complete Locked Cabin and Lantern Symbols as before. Collect **both** rewards from the cave cache with F.
2. At the generator, press **F** at the fuse socket and wire spool socket.
3. Press **F** at the wiring panel. Drag a wire plug onto a socket, or click a wire and then a socket. Read the service note beside the generator.

   | Wire | Socket |
   |---|---|
   | Red | B |
   | Blue | C |
   | Yellow | A |

4. A wrong drop resets wire connections with feedback. Installed parts remain installed. Three correct connections permanently verify the circuit for the session.
5. Close using **Esc**, **Tab**, or the close button. Gameplay input resumes after closing keys/mouse are released.
6. Player 1 looks at the safety lever and **holds F for at least 1.5 seconds**. Player 2 looks at the start button and presses **F**. Both remain at their controls through the **two-second** startup; Player 1 keeps holding F.
7. The engine runs, the lookout lights illuminate, and radio power becomes available. Starting twice cannot grant power twice.

The current scene has one local player and no networking transport. It can install parts and complete wiring, but cannot legitimately finish the two-player startup until a second properly owned actor is connected. There is no production solo bypass. The included model checks exercise both actors without pretending that an online session was tested.

## How existing systems are reused

- **F:** All six world objects use the current `CabinActionBehaviour` extension. `CabinInteractor` still owns F press, wall occlusion, life/grounding checks, Tab priority and pickup suppression. The generator reads only F-held/release while an already started safety interaction is active.
- **E:** The existing `HealthConsumables` and `LanternController` remain connected. No replacement item-use handler is installed.
- **Tab/hotbar:** The wiring panel leases input through a separate instance of the existing `VAGameplayBridge`. The original cabin bridge is not acquired. Hotbar/backpack input resumes through the existing release logic.
- **Health/stamina/gravity:** Their components stay enabled during wiring. Health loss can close the UI; unconscious controls are not re-enabled by the generator.
- **Parts:** Puzzle 2 uses a team ledger, not inventory stacks. `LanternPuzzleState.Snapshot.HasReward(0/1)` is checked on the authority. Generator installed flags record one-time installation. The acquisition ledger remains true and no duplicate pickup, fake inventory, or destructive item removal is introduced.
- **Persistence:** Fresh session by default, matching Puzzle 2. No disk files are saved and no previous saves are deleted. A fresh Play session resets the generator even with domain/scene reload disabled. Implement coordinated world persistence later if desired; never save this puzzle separately from Puzzle 2's ledger.

## Hook Puzzle 4 to real power

On **Puzzle 4 - Emergency Radio Power Gate → GeneratorRadioPower**:

- Assign Puzzle 4 input/interaction components to **Gated Behaviours**; they will be enabled only while powered. Do not assign the generator state, this gate, player controls or health.
- Assign optional extra radio display objects to **Powered Indicators**.
- Puzzle 4 logic should check `IsPowered` when accepting a radio command. A networked Puzzle 4 must check it on the authority.
- `PowerChanged(bool)` includes baseline changes for joining players. Subscribe and read `IsPowered` immediately to initialize your display.
- `On Power Restored` is a live completion event. A late-join baseline updates power without replaying historical completion events.

The radio prop/LED and power prerequisite are implemented. The actual Puzzle 4 tuning/signal gameplay is not part of Puzzle 3.

## Multiplayer integration

See **NETWORKING.md** for the exact transport boundary. Do not install a second framework merely to make this package compile. Host commands validate live actor eligibility and the existing raycast's nearest unobstructed target. The pure model enforces distinct actors, current parts/wiring, hold duration, lease expiry and startup cancellation.

## Validation and rollback

Run `Validation/RunModelChecks.ps1` for the pure rules and replication checks. Run `Validation/CompileAgainstProject.ps1` while the inspected project's existing assemblies are available. See **VALIDATION.md** for the actual checks run and limitations.

After installation verify cabin unlock, lantern toggle, cave completion, both reward pickups, E healing, Tab drag/drop, hotbar numbers, sprint, climbing, falling and unconscious UI. Then verify generator input release, wrong/right wiring, two distinct actors, lever release/disconnect, initial darkness and final radio/lights. These in-scene regression tests still require Unity Play Mode.

For immediate scene rollback, use Unity Undo before saving. For later rollback, restore the backed-up scene content to its original path while retaining the original scene `.meta` identity, or remove the new puzzle root and **Generator Local Player** child and remove only the generator clearing entry from each `ArcticForest`. Remove `Assets/VAGeneratorWiring` only after scene references have been removed. Existing gameplay source files need no restoration because this package does not replace them.
