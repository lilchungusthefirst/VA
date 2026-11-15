PS1 SWISS RESCUE HELICOPTER

A real textured 3D reconstruction of your supplied multi-view reference, created
in Blender through the installed Blender MCP execute_blender_code handler.
MCP used local file transport. No computer-use automation or image generation.
This is a close artistic reconstruction, not an exact 1:1 scan.

MODEL
1,228 triangles; 3 mesh objects; 256 x 256 pixel texture atlas.
Red/white fuselage, Swiss crosses on both sides, dark cockpit glazing,
tapered striped boom, enclosed tail fan, four main blades and landing skids.
Both rotors have separate named pivots: MainRotor_Pivot and TailRotor_Pivot.
Doors/windows are static geometry. No flight controller or baked animations.
Metric scale, roughly 10 m fuselage length and 11 m rotor diameter.

UNITY - EASY IMPORT
1. Extract this ZIP.
2. In Unity, choose Assets > Import Package > Custom Package.
3. Select PS1_Rescue_Helicopter.unitypackage and import all files.
4. Choose Tools > VA Grind > Create Rescue Helicopter Prefab.
5. Drag Assets/RescueHelicopterPS1/Prefabs/PS1_Rescue_Helicopter.prefab into your scene.

The setup command creates a point-filtered material and a prefab with its pivot
at landing-skid ground height. The shader targets Built-in and URP. For HDRP,
make an HDRP material using Rescue_Pixel_Atlas.png and Point filtering.
The prefab is created by the setup command; it is not prebuilt in this package.
Alternatively copy Unity/Assets/RescueHelicopterPS1 into your Assets folder.
Do not use both import methods. Setup does not add anything to the open scene.
There is a rough cabin BoxCollider; adjust it for your gameplay and orientation.
Animate the pivot transforms for your rescue sequence; their FBX local axes may
differ from Unity world axes. The main rotation axis follows the mast and the
tail axis passes through the duct. Keep scale 1 when first importing.

BLENDER
Open PS1_Rescue_Helicopter.blend. Pixel texture is packed inside the file.
Body and rotor meshes are editable. Preview lights and a camera are included.
FBX contains the model and pivot hierarchy only; GLB embeds the pixel texture.
Preview PNGs are renders of the actual delivered 3D model.

VERIFICATION AND LIMITS
Inspected front, rear and side renders in Blender.
FBX re-imported into Blender: 3 meshes, 1,228 triangles, UVs, both pivots and
mesh validity checked. See Validation.json.
Unity batch verification could not run because its licensing service failed
to initialize in this environment. Unity setup and shader are supplied but
have not been verified in the running editor. This asset was not installed
into or added to your existing game scene.
