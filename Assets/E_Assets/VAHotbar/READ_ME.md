VA HOTBAR - START HERE

INSTALL THE FILES
1. Close the empty Import Unity Package window with its X button.
2. In Windows, right-click VA_Hotbar_Easy_Install.zip > Extract All > Extract.
3. Open the extracted folder. Find the VAHotbar folder and VAHotbar.meta file.
4. In Unity's Project panel, right-click Assets > Show in Explorer.
5. In the Explorer window, open your project's Assets folder if it is not already open.
6. Copy VAHotbar and VAHotbar.meta into that Assets folder. If Windows asks to replace
   existing VAHotbar files, replace only those files from this ZIP.
7. Return to Unity and let it finish importing and compiling.

You should now see Assets/VAHotbar in Unity. Do not use Import Package for this ZIP.
This folder belongs directly inside Assets, not inside another VAHotbar folder.

WHAT THE THREE UNITY PANELS MEAN
- Hierarchy: objects in your open scene (usually on the left).
- Project: files, pictures, scripts and prefabs (usually at the bottom).
- Inspector: settings of whichever thing you selected (usually on the right).

SHOW THE HOTBAR
1. Make sure Play mode is stopped.
2. In Hierarchy, select your gameplay camera, or the player containing that camera.
3. At the TOP of the Unity window, click Tools > VA > Hotbar >
   1 - Add Hotbar to Scene.
4. Unity creates and selects an object named VA Hotbar in Hierarchy.
5. In Inspector, find Hotbar Controller. Player Camera must show your gameplay
   camera. Player Root must show your player object. If a field is empty, drag
   that object from Hierarchy onto the empty field.
6. Save with Ctrl+S.
7. Press Play. The hotbar is created in the Game tab at runtime.
   It does not need to appear in the Scene tab before Play.
8. Stop Play before making the next setup changes.

ADD YOUR YELLOW FRAME
1. Download your original yellow-frame PNG from the chat and name it Selection.png.
2. In Unity's Project panel, open Assets > VAHotbar > Art.
3. Drag Selection.png from Windows Explorer into that folder in Project.
4. Click VA Hotbar in Hierarchy. Find Hotbar View in Inspector.
5. Drag Selection.png from Project onto the Selection Texture field in Inspector.
6. Leave Selection UV at its defaults for the original, uncropped uploaded PNG.
7. Select Selection.png in Project and run Tools > VA > Hotbar >
   3 - Configure Selected PNG for Pixel UI.
8. Save the scene. Without this PNG, a plain yellow outline is shown for testing.

MAKE ONE ITEM PICKABLE (WATER BOTTLE EXAMPLE)
There are two separate things: the bottle model placed in the scene, and a small
item data asset holding the bottle's name and icon. The pickup component links them.

1. In Project, open Assets/VAHotbar.
2. Right-click empty space inside that folder > Create > NewItem.
3. Name the new asset WaterBottle_Item and select it.
4. In Inspector, set Item Name to Water bottle.
5. For the first test you can leave Icon empty. The name will appear in the slot.
6. Put your 3D bottle in the scene and select the bottle object in Hierarchy.
7. Click Tools > VA > Hotbar > 2 - Make Selected Object Pickable.
8. Find the Hotbar Pickup component in Inspector.
9. Drag WaterBottle_Item from Project onto its Item field.
10. Check the bottle has an enabled 3D Collider covering the bottle, with Is Trigger
    unchecked. The setup command adds a Box Collider if no solid collider exists;
    adjust it with Edit Collider if it does not fit the model.
11. Save the scene with Ctrl+S.
12. Press Play and click inside Game. Walk close to the bottle, aim the center dot
    at it and press F. Then press 1, 2, 3 or 4 to select slots.

ADD AN ICON AFTER THE FIRST TEST
1. Drag a suitable bottle PNG into Project.
2. Select that PNG. In Inspector choose Texture Type > Sprite (2D and UI),
   Sprite Mode > Single, then click Apply.
3. Select WaterBottle_Item and drag that PNG into Icon.
4. Test again. The picture will appear in the hotbar.

IF TOOLS > VA DOES NOT APPEAR
Open Window > General > Console. Wait for compilation to finish.
If red errors remain, copy the FIRST red error or send a screenshot of it.
This code uses the existing item_behaviour.cs in your VA project.

CONTROLS
F: pick up the item at the center of your view, within 3 metres.
1-4: select one of the four slots. Numpad 1-4 works too.
Full hotbar: the next item stays in the world.

Checks already completed: both input variants compile against Unity 6000.5.10f1;
21 storage checks passed. In-editor gameplay verification could not run because
the isolated Editor licensing client did not initialize. ZIP extraction and all
script/image byte hashes were verified. This is a local pickup/selection system;
held models, item use, saves, backpack sharing and co-op synchronization are not included.
