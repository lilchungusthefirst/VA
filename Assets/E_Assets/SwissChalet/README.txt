SWISS ALPINE CHALET

Created and checked in Blender; FBX imported and validated in Unity 6000.5.10f1.

USE
Import SwissChalet_Unity.unitypackage, then drag Assets/SwissChalet/SwissChalet_Static.prefab into a scene. SwissChalet.prefab is the visual-only alternative. Root position/rotation are zero and scale is one. One Unity unit equals one metre; up is +Y and the front faces +Z. Place the root on the terrain surface.

ASSET
13,610 triangles across 3 meshes; 29,069 imported Unity vertices after splits for hard normals and UVs. Overall bounds: 10.34942 m wide, 8.576 m tall, 9.14375 m deep. Ground pivot is Y=0. One shared opaque material and one 256x256 albedo atlas. Body, snow, and ice are separate editable objects. Geometry has no detected degenerate triangles, invalid normals, or face-normal disagreements.

MATERIAL
The prefab uses a Unity Standard material with the atlas explicitly assigned. For a URP or HDRP project, convert the material with that project's material converter, or assign the atlas to its Lit shader Base Map with a white base colour. Snow and ice are opaque palette colours. The raw FBX also locates the supplied atlas PNG when kept together.

COLLISION
The static prefab uses 12 simple BoxColliders for the enclosed main house, four entry steps, balcony floor, two support posts, two footings, and two pitched roof surfaces. It has no Rigidbody. The doors are fixed and no interior is modeled. Snow, icicles and balcony balusters are decorative; roof collisions follow the solid roof beneath the snow. Add rail collision or a project-specific collision layer if players can access the balcony.

EDITING
Use SwissChalet.blend for full source editing. Keep SwissChalet.fbx and SwissChalet_Albedo.png together for raw asset import. Mesh and texture read/write are disabled in the delivered Unity importer settings after validation. Palette UVs are not unique lightmap UVs. Enable Generate Lightmap UVs in the FBX Model importer to create UV2 when using baked lighting.

VALIDATION
Import, dimensions, material links, mesh topology checks and prefab collision raycasts passed in Unity. No Unity screenshot or rendered appearance comparison was performed; front and rear beauty previews were rendered in Blender.
