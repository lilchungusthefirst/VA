PS1 CELLULAR STATION WITH HELIPAD - VA GRIND

Created as genuine editable 3D geometry in Blender 5.3 using the installed
Blender MCP execute_blender_code tool and addon dispatcher with local-file
transport. No Computer Use. Closely reconstructed from the supplied reference;
it is an artistic recreation, not a guaranteed exact 1:1 scan.

CONTENTS
PS1_Cellular_Station.blend - editable source with packed pixel textures.
PS1_Cellular_Station.fbx - Unity export, textures also embedded.
PS1_Cellular_Station.glb - portable textured 3D model.
PS1_Cellular_Station.unitypackage - model, textures, shader and setup menu.
Unity/Assets/CellularStationPS1 - alternative copy-and-paste installation.
Preview_*.png - renders of the actual model from five views.
Source/build_cellular_station.py - reproducible modelling source.
Validation.json - export and compatibility checks.

MODEL
18 named mesh parts, 16,127 triangles, four materials.
256 x 256 main pixel atlas and 128 x 128 helipad marking texture.
Approx. 14.62 x 12.92 m including scattered snow; total height 17.49 m.
Foundation slab is 13.5 x 12.1 m. Scale 1 means metres.
27 stair treads, 1.38 m clear stair width, landing height 4.905 m.
Raised front helipad, yellow circle/H, rear tapered red/white lattice tower,
six panel antennas, microwave dish, beacon lights, weathered concrete hut,
red door, windows, vents, rear cabinets, snow and diamond chain-link fencing.
The front gate and stair approach are open. The door is a separate static
mesh; no interior or door interaction is installed.

UNITY INSTALL
1. Extract this ZIP.
2. Assets > Import Package > Custom Package > PS1_Cellular_Station.unitypackage.
3. Import all files.
4. Run Tools > VA Grind > Create Cellular Station Prefab.
5. Drag Assets/CellularStationPS1/Prefabs/PS1_Cellular_Station.prefab into
   your scene at scale 1, 1, 1.
Alternatively copy Unity/Assets/CellularStationPS1 into your project's
Assets directory, then use the same menu. Use one installation method.

The menu sets point filtering, creates/remaps all four materials, adds static
collision, and creates a continuous invisible ramp over the staircase for
walking. It never adds the prefab to a scene automatically. Marker-based
coordinate conversion keeps colliders aligned with FBX axis conversion.
The ramp rises about 41 degrees: a CharacterController needs a slope limit
above this. Your own movement script still determines walkability.
For custom collision, inspect the Simple Colliders child of the prefab.
Keep this environment asset static; non-convex colliders are not intended
for dynamic Rigidbody objects.

Included retro shader targets Built-in and URP with fixed faceted lighting.
Beacon/lamp materials have constant visual glow; flashing is not animated.
HDRP requires equivalent HDRP materials using the two included textures.
Use FBX in Unity. GLB needs a suitable GLB importer.
Helipad_Landing_Point is the helicopter placement marker.
Stair_Approach, Door_Entry and Antenna_Target are optional gameplay landmarks.
Collision_Axis_* and Collision_Origin are setup coordinate markers.

This is an environment model. It does not alter your existing radio puzzle,
generator power, helicopter animation, inventory, movement or other systems.

VALIDATION
FBX and GLB were reimported and checked for matching triangle/part counts,
valid UVs, finite geometry, nondegenerate triangles, scale, and landmarks.
The Unity setup C# compiles against Unity 6000.5.10f1 editor assemblies.
See Validation.json for the isolated Unity editor test result.
In-game movement and rescue sequence integration still need scene testing.

SOURCE
Run Source/build_cellular_station.py through Blender MCP in an empty scene.
Set PS1_CELLULAR_OUTPUT to select the output directory.
