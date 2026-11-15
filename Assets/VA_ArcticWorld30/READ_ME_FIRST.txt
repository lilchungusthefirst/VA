ARCTIC WORLD - 3 x 3 KM

UPDATE YOUR EXISTING MAP
1. Extract this ZIP outside Unity Assets.
2. Copy VA_ArcticWorld30 into your Unity Assets, replacing matching files.
   Keep this folder name so existing script and asset references stay valid.
3. Stop Play mode. Select the current Arctic map in the Hierarchy.
4. Choose VA Game > Arctic World 3 km > Resize Current World To 3 km.
5. Select each player, then choose Move Selected Player To Start in the same
   menu. Offset the second player slightly to avoid overlapping characters.
6. Save your scene. Keep your existing Forest and soil path objects.

The command targets an absolute 3,000m width and is safe to repeat. It
supports Undo. All terrain sections, lakes, paths and forest placements are
preserved; there is no terrain rebuild or forest regeneration.

WHAT CHANGED
The map is now 3,000 x 3,000 metres, or 9 square kilometres. Relative to the
previous 10km map, terrain, trees, bushes, rocks, paths and their spacing are
30 percent of their previous dimensions. Hill slopes and layout stay the same.
The existing Tree Size Multiplier is retained. With the last update's value
of 3, pine trees are approximately 1.83-3.13m tall and bare trees 1.98-3.14m.
Paths are approximately 1.4m wide, and the highest terrain is about 14.35m.
All 756,403 forest instances and all 16 route sections remain present.

Player size and movement scripts stay unchanged. Nested physics actors keep
their original world size and position during resizing. Use Move Selected
Player To Start after the resize so the player starts on the smaller map.
The marker retains 2.1m of body clearance above the ground.
At the world origin with no rotation, the start is approximately:
X 473.243, Y 4.298, Z -1370.386 metres.

FOREST
Tree Size Multiplier remains adjustable on Forest. It changes the trees
around their bases, without changing the map footprint or placement layout.
On a fresh 3km world it defaults to 3, matching the enlarged-tree version
after the full landscape is reduced from 10km to 3km.
Default draw distances are Trees 120m, Bushes 18m, Rocks 25m. Existing custom
draw distances scale with the map. View Forest Sample shows a nearby grove.
Collision activation uses a 20m physical radius and a pool of 2048 colliders
for the denser map. Tree and rock collider geometry scales with each model.
Assign BOTH players to Collision Targets, especially on a server without
cameras. Existing assignments are retained. Assign dynamically spawned
players when they spawn. Bushes are decorative.

FRESH INSTALL
Use VA Game > Arctic World 3 km > Build Rolling Hills World, then
Add Forest To Current World. Select the player and use Configure Selected
Player and Move Selected Player To Start. Save your scene.

BEFORE EXPORTING A GAME BUILD
Set Edit > Project Settings > Graphics > Shader Stripping > Instancing Variants
to Keep All. Save the scene with Forest before building and test the export.
The importer retains a shader variant collection; global project settings
are not changed automatically.

SOURCE COORDINATES
The package folder and C# namespace retain VA_ArcticWorld30 for compatibility.
The terrain/path/forest data and world_info.json remain byte-identical in
their original 30km LOCAL coordinate system. A 0.1 world-root scale produces
the 3km playable map. Do not divide those data coordinates again or manually
add another scale. The Unity builder applies the correct final transform.

VALIDATION
Validation_Resize3.json records the exact 3km footprint, unchanged source
hashes/counts, proportions, slopes, path clearance and player start.
Validation_CollisionCapacity3.json checks the nearby collision pool for two
players. Validation_Compile.txt records compilation against installed Unity.
Previews are software renders of the actual supplied meshes, not Unity
screenshots. Native rendering, controller physics, frame rate and exported
game builds still require a Unity playtest.
