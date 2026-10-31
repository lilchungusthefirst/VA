ANTIQUE BOOK - PLAYSTATION 1 STYLE

Created as real 3D meshes in Blender 5.2 through Blender MCP.
Closed book: 256 triangles. Open book: 316 triangles.
One shared 256 x 256 PNG atlas, sampled from the supplied reference.
Flat shading, nearest-neighbor texture filtering, unlit reference colors.
Two static models; this asset does not include a page-turn or opening animation.

UNITY QUICK START
1. Import Book_PS1.unitypackage using Assets > Import Package > Custom Package.
2. Drag Book_Closed_PS1 or Book_Open_PS1 from Assets/BookPS1/Prefabs into your scene.
Prefabs include native Unity meshes, the configured material and convex colliders.
Separate FBX exports are included for alternate import workflows.
The supplied shader supports Built-in and URP. In HDRP, create an HDRP Unlit
material using Book_PS1_Atlas.png as its color map and assign it to the mesh.
Keep texture filtering on Point, compression off, mipmaps off, and size 256.
These settings are already configured in the Unity package.

BLENDER AND OTHER TOOLS
Book_PS1.blend contains both editable models with packed texture and preview camera.
The Blender scene arranges the models side by side for inspection.
Each separate FBX and GLB is centered at its own ground-level origin.
The GLB files include their texture and unlit material.
All visible book surfaces are fully modeled and UV mapped.
The component shells are closed, with no zero-area triangles.

SCALE AND FIDELITY
Assumed physical height: 26 cm. No measurements are supplied in the reference.
Closed dimensions: 21.2 x 7.4 x 26 cm (width x depth x height).
The artwork is sampled directly from the reference; depth and hidden construction
are reconstructed. This is a close recreation, not a guaranteed identical source mesh.
The reference shows static closed/open views; both are included as separate assets.
