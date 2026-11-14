FOREST UPDATE - FULL 30 x 30 KM MAP

1. Extract the ZIP outside Unity Assets.
2. Copy VA_ArcticWorld30 into Assets, replacing matching files. Keep the current
   hills map and soil paths enabled. Wait for scripts and shaders to import.
3. If your map already has a child named Forest, delete ONLY that Forest child
   in the Hierarchy. Keep the map, hills, water and soil paths. Skip this step
   when no Forest child exists. This replaces the older forest distribution.
4. Choose VA Game > Arctic World 30 km > Add Forest To Current World.
5. The Scene view moves to a nearby grove. Save your scene.
   You can return with VA Game > Arctic World 30 km > View Forest Sample.

The forest is a separate child named Forest beneath your existing map.
Disable that child to hide it, or remove it to remove the forest. The command
selects an existing forest instead of rebuilding it, so remove that child
before adding this update. No terrain, paths,
player movement, or existing placed objects are modified.

YOUR ASSETS
Uses your original snow-covered pine, bare winter tree, snowy bush and snowy
rock models, with their supplied pixel textures. Sizes and rotations vary.
No grass or fallen-log model was present in the folder, so neither was added.
Source GLBs are included as reference copies. The forest importer creates
native Unity meshes/materials/textures from validated data; no GLB plugin is
required, and your original asset folder is not changed.

PLACEMENT
Forest covers suitable land throughout the entire 30 x 30 km map.
There are 433,886 pines, 136,055 bare trees, 145,273 bushes and
41,189 rocks across the 30 x 30 km map, with clustered density and gaps.
The total is 756,403 placed trees, bushes and rocks.
Soil paths and lakes remain clear. A 130m clearing is kept around the start.
The former green-marked boundaries no longer limit the forest distribution.
The top preview is a schematic density map so forest distribution is visible
at 30km scale; ground previews render actual models and saved placements.

VISIBILITY AND PERFORMANCE
Select Forest to change Tree Distance, Bush Distance and Rock Distance.
Defaults are 1200m, 180m and 250m. Pixel dithering softens distance changes.
The forest renders nearby chunks with GPU instancing. Individual trees do not
appear as hundreds of thousands of GameObjects in the Hierarchy.
From a high whole-map Scene view, trees can be outside the draw distance.
Use View Forest Sample to see the actual forest close up.
Native Unity frame rate and standalone build rendering have not been tested.

BEFORE BUILDING THE GAME
Set Edit > Project Settings > Graphics > Shader Stripping > Instancing Variants
to Keep All. This forest draws instances through code, so automatic stripping
can remove the shader variant it needs. The installer also creates and references
a shader variant collection. Your project settings are not changed automatically.
Save the scene with Forest before building, and test the exported game.

COLLISION / CO-OP
Trunks and rocks have simplified colliders near players in Play mode; bushes
are decorative. The nearby collider pool is disabled outside Play mode.
On Forest, set Collision Targets to BOTH co-op player roots, especially if a
server has no camera. When empty, active game cameras are used as a fallback.
For dynamically spawned players, assign their transforms to collisionTargets
when they spawn. Default pool maximum is 512 and the radius is 65m.

VALIDATION AND SOURCE
All placements were checked against the full-map land area, lake boundaries,
path clearances, ground height and the starting clearing. Tree spacing and
source model normals/UVs/triangles were checked. C# compilation passed against
Unity 6000.5.10f1. Ground/path data hashes match the previous version exactly.
These are offline checks; Unity rendering, physics and performance still need
a playtest. See Validation_Forest_*.json and Validation_Compile.txt.
Source/generate_forest.py recreates the deterministic forest placement data.
Source/prepare_forest_assets.py converts your original supplied GLB assets.
Regenerating data is a source workflow; it does not automatically rebuild an
already-added forest. Remove only the Forest child before adding it again.

PREVIOUS TERRAIN AND PATH INSTRUCTIONS
ARCTIC HILLS - 30 KM x 30 KM
Rolling-hills revision: noticeable rounded hills with gentle walking slopes.

INSTALL OR UPDATE
PATH UPDATE: If you already have the hills map in your scene:
Copy the updated VA_ArcticWorld30 folder into Assets, replacing matching files.
Choose VA Game > Arctic World 30 km > Apply Soil Paths To Current World.
Then select your player and choose Move Selected Player To Start. Save the scene.
You do not need to rebuild or disable the current hills world for this update.
The path child can be disabled independently. It uses the existing ground collision.

FOR A NEW INSTALL
1. Extract this ZIP outside your Unity Assets folder.
2. Copy VA_ArcticWorld30 into Assets. If already installed, replace the matching
   files in Assets/VA_ArcticWorld30. The package folder goes directly in Assets.
3. Wait for Unity to finish importing and compiling.
4. Disable your old terrain object in the Hierarchy (or use a new scene).
5. Choose the TOP menu:
   VA Game > Arctic World 30 km > Build Rolling Hills World
6. Select your player root in the Hierarchy, then choose:
   VA Game > Arctic World 30 km > Configure Selected Player
   VA Game > Arctic World 30 km > Move Selected Player To Start
7. Save the scene and enter Play mode.

The rolling-hills build has its own saved assets and prefab in:
VA_ArcticWorld30/GeneratedHills/World_<timestamp>/ArcticWorld30_Hills.prefab
It uses a separate cache from both previous mountain and flat prefabs. Your previous generated assets
are retained. The new scene object is VA_Arctic_World_30km_Hills.
The first build may take a few minutes; later uses reuse the rolling-hills prefab.
Keep the world at Position 0,0,0, Rotation 0,0,0 and Scale 1,1,1.
Select its root and press F in Scene view to frame the map.

WHAT CHANGED
- Soil routes follow your hand-drawn layout, including the loops and branches.
- Actual paths are 14m wide. World_Path_Layout.png uses wider schematic lines
  so the routes are visible across a 30km map.
- Player start is now at your red marker in the southeast.
- Terrain geometry, lakes, and existing textures are unchanged by this path update.
- Sections touched by paths use full visual detail to prevent soil sinking into
  coarse terrain LODs. Untouched sections retain their distance-based detail.
- Paths add no obstacles, buildings, or gameplay code.
- Rounded hills rise above the earlier low ground, with gentle valleys between them.
- The hills are newly shaped broad domes, with no sharp mountain summits.
- Hill rises are about 43-93 m, with rounded shoulders and wide walking valleys.
- Shoreline triangles and underwater terrain retain their exact earlier heights.
- Highest ground: 143.46 metres above the lake surface.
- Maximum land slope: 15.928 degrees, well below your character's 55-degree limit.
- There are no ice climbing faces in this rolling-hills version; climbing is not required
  to cross the land. The previous optional climbing adapter is not needed here.
- Original 30,000 x 30,000 metre footprint and lake outlines are preserved.
- Sparse exposed rock patches remain among the matte snow textures.
- Existing snow, rock and water texture pixels are unchanged.
- Water depth colour is adjusted to preserve the dark lakes and turquoise edges.

PLAYER START
X 4732.4286, Y 24.0793, Z -13703.8571
Move Selected Player To Start uses the updated ground position. Adjust Y if
your player uses a different pivot or collider. Repeat for each co-op player.
Configure Selected Player sets the camera's far clip plane to at least 45,000m.
It does not alter movement speed, gravity, stamina or walking-angle settings.
Objects you placed elsewhere keep their coordinates; adjust their Y positions
to the revised ground where necessary.

WORLD AND PERFORMANCE
900 square kilometres, centred from -15,000 to +15,000 metres on X and Z.
Seven irregular lake/inlet basins, with broad traversable land between them.
1,843,200 ground triangles in 225 sections of 2,000 x 2,000 metres.
Each section has three visual detail levels. Collision stays at full resolution
for both players and is independent of camera distance.
Render skirts cover section boundaries; they have no collision.
The package contains landscape only; place your buildings and puzzles yourself.

Water is a visual surface, with no swimming/drowning code or solid surface
collider. The gently sloped lake bed remains solid ground beneath it.
This is mesh terrain, not Unity TerrainData. Standard Terrain sculpting tools
do not edit it; the included generator can change the source geometry.

STYLE
Matte unlit pixel textures, with directional shading and distant haze.
Low arctic sunlight and cool blue shading make the rounded slopes readable.
The generated material Brightness and Distant Haze controls can be adjusted.
Scene lights do not dynamically relight this terrain or cast shadows on it.
Your sky and camera effects are preserved. The cloudy sky in the previews is
a renderer background, not an installed skybox.
Unity 6, Built-in/URP shader targets; HDRP is not targeted.
Textures are built as native Texture2D assets from supplied raw pixels.

VALIDATION
Every terrain triangle was checked for finite positions, upward winding and
gentle slopes. Footprint, lake boundaries, texture preservation, spawn and
connected walking areas were checked independently of the generator.
C# compilation passed against Unity 6000.5.10f1 assemblies.
Previews show the actual rolling-hills mesh, without vertical exaggeration.
These checks do not replace a Unity character/controller playtest. Native
Unity rendering, physics and performance remain unverified in this session.
See Validation_Geometry.json and Validation_Compile.txt for details.

SOURCE
Source/add_soil_paths.py recreates the soil routes after any terrain regeneration.
Source/generate_world.js regenerates the rolling-hills terrain data (Node.js).
Source/render_world.js renders the actual terrain previews (Node.js).
Source/prepare_reference_ice.py preserves the original ice atlas conversion.
The ice atlas and compatibility scripts remain available for previous assets;
they are not placed as climbing walls in this rolling-hills terrain.
Regenerating source data does not overwrite an already generated Unity prefab.

ASSET PROVENANCE
Terrain geometry and snow/rock/water textures were procedurally authored here.
The retained ice atlas comes from your existing IceCliffPS1 asset.
