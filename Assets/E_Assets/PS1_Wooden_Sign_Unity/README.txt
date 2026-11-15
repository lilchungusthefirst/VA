PS1 WOODEN RANGER SIGN

Real 3D asset created using the installed Blender MCP execute_blender_code
tool and add-on with local file transport. No computer-use automation.
Close artistic reconstruction of the supplied reference, not an exact 1:1 scan.

Four solid chipped wooden planks, rear post, six metal bolt heads, snow dusting.
One mesh, 664 triangles, one 512 x 512 nearest-filtered pixel atlas.
Dimensions approximately 1.82 m wide x 1.69 m high x 0.31 m deep.
Ground-level origin. Editable Blender source, FBX and textured GLB included.
All Preview PNGs are renders of the actual delivered 3D model.

Text:
RANGER SERVICE
RED - B
BLUE - C
YELLOW - A
HOLD SAFETY
UNTIL ENGINE RUNS

UNITY QUICK START
1. Extract this ZIP.
2. Assets > Import Package > Custom Package: PS1_Wooden_Sign.unitypackage.
3. Import everything, then Tools > VA Grind > Create Wooden Sign Prefab.
4. Drag Assets/WoodenSignPS1/Prefabs/PS1_Wooden_Sign.prefab into your scene.

Alternatively copy Unity/Assets/WoodenSignPS1 into your Assets folder and
run the same menu command. Use only one import method.
The menu creates the material and prefab with a static MeshCollider.
It does not change your existing scene. Keep scale 1 for the supplied size.
The included shader targets Built-in and URP. HDRP needs an HDRP material
using Sign_Pixel_Atlas.png. Point filtering keeps the lettering pixelated.
Use the FBX for Unity; GLB requires a compatible Unity importer.

Open PS1_Wooden_Sign.blend in Blender. Texture is packed into the file.
Preview cameras and lights are excluded from the FBX and GLB exports.
Source/build_sign.py reproduces the asset; set PS1_SIGN_OUTPUT to choose
the output directory before running it in a fresh Blender scene.

VERIFICATION
See Validation.json for FBX re-import and Unity verification results.
