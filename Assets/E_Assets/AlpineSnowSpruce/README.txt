ALPINE SNOW SPRUCE

Import Alpine_Snow_Spruce.unitypackage using Assets > Import Package > Custom Package.
For a Universal Render Pipeline project, drag Assets/AlpineSnowSpruce/Prefabs/Alpine_Snow_Spruce_URP.prefab into your scene.
For a Built-in Render Pipeline project, use Alpine_Snow_Spruce_BuiltIn.prefab.
Both prefabs already contain their material, texture assignment, shadows, a trunk CapsuleCollider, and an autoplaying wind Animator.
Keep the prefab scale at (1,1,1). Its pivot is at ground level, and one Unity unit equals one meter.

VERIFIED IN UNITY 6000.5.10f1
Visual triangles: 8910; mesh objects: 3; shared material per prefab: 1.
World dimensions X/Y/Z: (4.112, 7.430, 3.835) meters.
Checks passed: model import, scale/orientation, base pivot, normals, UVs, texture assignment, root transforms, prefab references, trunk collider raycast, skin weights, sampled wind motion, loop closure and default Animator playback.
URP shader: Universal Render Pipeline/Lit. Built-in shader: Standard.

WIND
Wind_Sway is a gentle 12.0 second looping Generic animation on four bones. It starts automatically in Play mode.
The trunk base and collider remain fixed. Foliage, branches and snow move together. Root motion is disabled.
Measured maximum crown movement from the starting pose: 15.4 cm.
To stop wind, disable the Animator component on the Visuals child. Animator speed controls playback speed; the supplied clip contains the wind strength.
The skinned bounds include sway padding; animation updates can be culled when the tree is offscreen.

COLLISION
The prefab uses a simple 3.2 m tall, 0.27 m radius trunk CapsuleCollider. Foliage remains non-colliding for player movement.
An optional separate collision FBX is supplied in Models for custom collider workflows; it is not rendered by the prefab.

MATERIAL
The single opaque material uses the 64 x 8 Spruce_Albedo.png palette texture with point filtering and no mipmaps. No Blender procedural nodes are required.
No custom runtime scripts or project setting changes are included. HDRP requires a material conversion and was not tested.

SOURCE
The editable Blender source and standalone FBX files are supplied separately. The package contains only Assets/AlpineSnowSpruce.
