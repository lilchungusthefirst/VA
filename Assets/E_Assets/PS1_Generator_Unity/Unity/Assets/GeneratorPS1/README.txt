PS1 SNOWY GENERATOR - VA GRIND

Created in Blender using the installed Blender MCP registered
execute_blender_code tool and addon dispatcher with local-file transport.
No Computer Use automation. Artistic reconstruction of the supplied image;
not an exact 1:1 scan. Preview PNGs render the actual delivered model.

CONTENTS
PS1_Generator.blend: editable model, packed texture, preview cameras/lights.
PS1_Generator.fbx: Unity-oriented export, embedded pixel texture.
PS1_Generator.glb: textured portable 3D asset.
Generator_Pixel_Atlas.png: 512 x 512 nearest-filtered pixel atlas.
Two independent meshes: generator and electrical box, ground-level pivots.
3584 triangles total. Generator approx. 3.23 x 1.91 x 2.77 metres.

UNITY INSTALL
1. Extract this ZIP.
2. Assets > Import Package > Custom Package > PS1_Generator.unitypackage.
3. Import all contents.
4. Run Tools > VA Grind > Create Generator Asset Prefabs.
5. Drag Assets/GeneratorPS1/Prefabs/PS1_Generator_Set.prefab into the scene.
   Individual PS1_Generator and PS1_Electrical_Box prefabs are also created.
Alternatively copy Unity/Assets/GeneratorPS1 into your Assets folder,
then run the same menu. Use one import method.

Material, point texture filtering, static MeshColliders and prefabs are
created by the menu command. Scale 1 uses the supplied metre dimensions.
The included retro faceted shader targets Built-in and URP. HDRP requires
an HDRP material using Generator_Pixel_Atlas.png as the base color texture.
Use FBX for Unity; GLB requires a compatible third-party importer.
Static nonconvex MeshColliders are unsuitable for dynamic rigidbodies.

This is a visual asset. It does not install or modify generator wiring,
power state, interaction controls or any existing puzzle/scene scripts.
The red and green buttons are static mesh details, not animated parts.

VERIFICATION
FBX and GLB re-import checks: mesh counts, triangle counts, valid UVs,
finite vertices, nondegenerate faces and metre dimensions.
Unity editor setup script compiled against installed Unity 6000.5 libraries.
Full Unity prefab/shader runtime validation was unavailable because the
isolated Unity editor could not start in this execution environment.
See Validation.json for the precise results.

Source/build_generator_asset.py reproduces the model in a fresh Blender
scene; set PS1_GENERATOR_OUTPUT to choose a destination.
