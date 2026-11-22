# PS1 Smelling Salts

An editable, fully 3D recreation of the supplied reference: a faceted grey bottle, indigo ribbed cap, weathered label, red cross, red stripes and rear barcode. Modelled through Blender MCP. Geometry and texture were reconstructed from the reference image; this is not the original source asset.

## Import into Unity

1. Unzip this download.
2. In Unity, choose **Assets > Import Package > Custom Package** and select **PS1_Smelling_Salts.unitypackage**. Import all files.
3. Choose **Tools > VA Grind > Create Smelling Salts Prefab**.
4. Drag the generated **Assets/SmellingSaltsPS1/Prefabs/PS1_Smelling_Salts.prefab** into your scene.

Alternatively, copy the supplied **Unity/Assets/SmellingSaltsPS1** folder into your project's **Assets** folder, then run the same setup menu. Use only one import method.

The setup menu creates a prefab with a box collider, assigned material, point-filtered texture, and separate **Bottle_Body** and **Screw_Cap** meshes. The cap's pivot is at its bottom centre, ready for a twist/lift animation. The prefab is a model asset; it has no pickup, healing, revival or multiplayer scripts attached.

If you need to rebuild the prefab/material assignments, use **Tools > VA Grind > Create Smelling Salts Prefab**. This only updates assets inside the SmellingSaltsPS1 folder.

## Dimensions and style

- Height: 0.144 metres (14.4 cm).
- Width/depth: 0.080 metres (8 cm).
- 200 triangles across two closed mesh objects.
- One 256 x 256 PNG atlas, flat normals, no smoothing or metallic surfaces.
- Texture Filter Mode: Point; Compression: None; Mip Maps: Off.
- Prefab origin: bottle base; upright on Unity's Y axis.
- Custom faceted shader includes Built-in and URP variants. It uses fixed stylized shading rather than scene lighting.

For a physics prop, add a Rigidbody to the prefab root. For your inventory, use your existing pickup component and item definition. No existing VA Grind scripts need to be replaced.

## Files

- **Blender/PS1_Smelling_Salts.blend** — editable Blender source with packed texture.
- **Blender/PS1_Smelling_Salts.glb** — portable model with embedded texture.
- **Unity/Assets/SmellingSaltsPS1/Models/PS1_Smelling_Salts.fbx** — Unity-ready mesh.
- **PS1_Smelling_Salts.unitypackage** — complete Unity import package.
- **Previews** — renders of the actual Blender model.
- **Source** — Blender construction script and validation reports.

The .blend file was saved by Blender 5.3.0. You do not need Blender installed to use the FBX or Unity package.

## Validation

The FBX and GLB were re-imported into Blender and checked for two meshes, 200 triangles, correct scale, valid UVs, materials and finite geometry. Both source meshes were checked for closed surfaces and outward-facing normals. The Blender file contains its packed texture.

The setup script was compiled against the installed Unity 6000.5.10f1 editor assemblies. An isolated Unity editor run was attempted but stalled while connecting to its licensing service. In-editor shader rendering and prefab creation could therefore not be verified here; the setup menu creates and validates the prefab when you run it. This asset has not been installed into your active game scene. The included shader targets Built-in and URP; HDRP needs an equivalent material using the included atlas.
