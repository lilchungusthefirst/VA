VA ARCTIC TERRAIN - SOIL PATH UPDATE
1000 x 1000 metres. Matte snowy landscape with the route from your Paint plan.

UPDATE YOUR EXISTING ARCTIC TERRAIN
1. Extract this updated ZIP.
2. Open Soil_Path_Update, then copy its VA_ArcticTerrain folder into your
   Unity project's Assets folder.
   Merge the folders and replace the included files when asked.
3. Wait for Unity to finish importing and compiling.
4. Choose VA Game > Arctic Terrain > Apply Soil Path Update.

This updates the shared ground texture on the terrain already in your scene.
The small Soil_Path_Update folder contains only the ground PNG and the
editor setup script. Your existing asset IDs and other files are preserved.
You do not need to add a second landscape or remove the current Arctic one.
The mesh source is byte-for-byte identical: shape, collision geometry,
water level, ice placement and all dimensions are preserved.

SOIL PATH ONLY
- Traced the brown routes, lower loop, lake loop and side branches.
- Nominal width 8 metres with irregular edges and granular matte soil.
- Red markers, labels and their objects are excluded.
- No buildings, puzzles, flag, helicopters or other props were added.
- Only the path pixels changed; other ground pixels remain identical.
- This is a surface texture: it does not flatten hills or change collisions.
  Some sections follow steep slopes and may require climbing in your game.
  The path network has not been playtested with your movement controller.
- Water, ice and sky textures are unchanged from the matte version.
The update command preserves your existing ground tint and brightness.
If you made your own ground texture changes after the last version, back
up that texture before replacing it; this contains the supplied terrain's
texture with the drawn soil route added.

MATTE FINISH
- Softer baked sunlight, fewer bright white highlights and granular snow.
- Less contrast in water ripples and subdued ice textures.
- Reduced distance haze and slower water texture movement.
- A Surface Brightness slider on each material for further adjustment.
  For an even darker finish, try 0.85 on Snow_And_Rock.
The surface shader is unlit and has no reflective/specular lighting model.
The change tones down the texture shading that gave the previous version
a shiny appearance. Existing scene post-processing is not modified.

FIRST-TIME INSTALL WITHOUT THE PACKAGE IMPORT WINDOW
1. Extract this ZIP with Extract All.
2. Drag the entire VA_ArcticTerrain folder into Assets in Unity's Project panel.
3. Wait for Unity to finish importing and compiling.
4. Choose VA Game > Arctic Terrain > Add 1 km Landscape in Unity's TOP menu.
5. Select the terrain in the Hierarchy and press F in Scene view to frame it.

If upgrading from the ORIGINAL VA_SnowTerrain map, remove that older scene
object to avoid overlapping maps. This does not apply to an existing
VA_Arctic_Terrain_1km landscape receiving the soil path update above.

OPTIONAL SKY
VA Game > Arctic Terrain > Apply Optional Preview Sky
This changes the active scene's skybox. Adding the landscape alone does not
change your sky, lighting, cameras, player or other game systems.

PLAYER START
Keep terrain Position 0,0,0, Rotation 0,0,0, Scale 1,1,1.
Start your existing player near:
X -240.0, Y 33.1, Z -360.0
Adjust Y for your collider size and pivot. Use a camera Far Clip Plane of at
least 1500 metres. The terrain's default layer is Default; include that in
your ground detection mask, or set the Terrain group and its children to
your existing Ground layer.

WHAT CHANGED
- Connected mountain ridges, broad valleys and wind-shaped snowfields.
- Patchy dark exposed rock with pixelated surface detail.
- Two irregular lakes with dark water and turquoise shallows.
- Flat floating ice plates and a few angular blue shoreline ice outcrops.
- No carved spiral road, trees, buildings or gameplay props.

THE TERRAIN OBJECT
Terrain: 16 ground meshes with non-convex MeshColliders.
Water - visual only: two water meshes, no solid collider.
Ice: optional shoreline and lake ice meshes with non-convex MeshColliders.
Water and Ice are separate groups that you can disable in the Hierarchy.
The land beneath the water remains part of the ground mesh.

WATER AND GAMEPLAY
Water has scrolling pixel textures in Unity. No swimming, drowning, water
triggers, buoyancy or moving ice is implemented. Add those mechanics if your
player can enter the lakes. Ice is static. Steep mountain slopes need your
climbing mechanics; not every part of the map is designed for walking.
A connected land route was found by grid sampling. This is not a controller
playtest and does not determine the game's duration.

STYLE AND LIGHTING
The landscape uses original generated textures with baked daylight shading.
Its unlit material keeps the authored snow/rock colours consistent, so scene
lights do not dynamically relight this terrain or cast shadows onto it.
Distance haze is adjustable on the three generated materials.
Shader targets: Built-in and URP. HDRP is not targeted.
The optional sky is a low-resolution panoramic texture.
Ground-level previews were rendered from the actual mesh at 800 x 450 and
enlarged with nearest-neighbour pixels. Your Unity camera's output resolution
is unchanged; the package does not install a screen pixelation effect.

FILES
Soil_Path_Update/: two-file patch for your existing Arctic landscape.
VA_ArcticTerrain/: complete direct-folder Unity installation.
VA_Arctic_Terrain_1km.unitypackage: alternative import, not required.
Models/: editable GLB plus OBJ/MTL and textures.
Previews/: actual mesh renders, including an overview and ground-level views.
Source/: original Node.js generator and renderer. No third-party assets.
terrain_info.json: dimensions, counts and sampled land route coordinates.
Source/soil_route.json: traced route centreline coordinates in metres.
soil_path_info.json: soil-only validation and slope information.

BLENDER / OTHER EDITORS
Import Models/VA_Arctic_Terrain_1km.glb. It includes the textures and colours.
OBJ is a compatibility copy; OBJ applications may not display vertex colours
on water/ice. Keep all Models files together when importing OBJ.
Units are metres. GLB/OBJ use Y up and right-handed coordinates; Unity's
setup applies its own exact X/Y/Z mesh coordinates automatically.
This is polygon mesh terrain, not Unity TerrainData. Standard Unity Terrain
sculpting tools do not apply. Source meshes can be edited in a 3D editor.

VALIDATION
Exact dimensions, finite vertices, winding, texture/buffer layout, 16-bit
mesh budgets, ZIP integrity and a sampled land connection passed.
Installer C# compiled against Unity 6000.5.10f1 assemblies.
Unity import, shader rendering and physics remain unverified: the local
editor stalled during license initialization. Previews use a software mesh
renderer. See Validation.txt for details.
