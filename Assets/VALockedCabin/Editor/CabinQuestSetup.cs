#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VAHotbar;

namespace VALockedCabin.Editor
{
    /// <summary>Additive upgrade of the inspected mountain-map installation.</summary>
    public static class CabinQuestSetup
    {
        public const string Folder = "Assets/VALockedCabin/QuestAssets";
        const string LanternPath = "Assets/E_Assets/RustyLanternPS1/Prefabs/Rusty_Lantern_PS1.prefab";

        [MenuItem("Tools/VA/Locked Cabin/5 - Four Books And Held Lantern")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            var interactor = UnityEngine.Object.FindAnyObjectByType<CabinInteractor>();
            var books = UnityEngine.Object.FindObjectsByType<CabinBookView>(FindObjectsInactive.Include);
            if (interactor == null || books.Length != 1 || interactor.GetComponent<CabinQuestProgress>() != null)
                throw new InvalidOperationException("This upgrade requires the existing single-book map. It does not duplicate an installed quest.");
            var state = UnityEngine.Object.FindObjectsByType<CabinSharedState>(FindObjectsInactive.Include).Single(s => s.puzzleId == "mountain-cabin-01");
            var lantern = state.transform.parent.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Cabin Lantern");
            if (!CabinStateModel.IsFourDigitCode(state.code)) throw new InvalidOperationException("The cabin code must have four digits.");
            if (AssetDatabase.IsValidFolder(Folder)) throw new InvalidOperationException("Quest assets already exist; use the installed objects instead of reinstalling.");
            AssetDatabase.CreateFolder("Assets/VALockedCabin", "QuestAssets");
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Four books and held lantern");
            try
            {
                var progress = Undo.AddComponent<CabinQuestProgress>(interactor.gameObject); progress.state = state;
                var hud = Undo.AddComponent<CabinQuestHUD>(interactor.gameObject); hud.quests = progress;
                Undo.RecordObject(interactor, "Connect quest checklist"); interactor.quests = progress;
                Transform first = books[0].transform.parent;
                Vector3[] positions = { first.position, Ground(452.6f, -17876.4f), Ground(434.5f, -17862f), Ground(419f, -17853f) };
                string[] sites = { "Crash Site", "Rock Shelter", "Snow Trail", "Fireplace" };
                var stations = new Transform[4]; stations[0] = first;
                // Clone before replacing the first book's original page materials.
                for (int i = 1; i < 4; i++)
                {
                    var clone = UnityEngine.Object.Instantiate(first.gameObject);
                    Undo.RegisterCreatedObjectUndo(clone, "Place ranger book"); stations[i] = clone.transform;
                    clone.transform.position = positions[i]; clone.transform.rotation = Quaternion.Euler(0, 25 + i * 20, 0);
                }
                for (int i = 0; i < 4; i++)
                {
                    Undo.RecordObject(stations[i].gameObject, "Name ranger station");
                    stations[i].name = "Ranger Journal " + (i + 1) + " - " + sites[i];
                    var book = stations[i].GetComponentInChildren<CabinBookView>();
                    Undo.RecordObject(book, "Set clue position"); book.clueIndex = i;
                    book.name = "Ranger Book " + (i + 1) + " - Digit " + state.code[i];
                    var clue = book.GetComponent<CabinInteractable>(); Undo.RecordObject(clue, "Name book interaction");
                    clue.prompt = "[ F ] READ RANGER BOOK " + (i + 1); clue.title = "RANGER BOOK " + (i + 1); clue.clueText = "";
                    var pages = book.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.StartsWith("Ink on")).OrderBy(r => r.name).ToArray();
                    if (pages.Length != 2) throw new InvalidOperationException("The original book pages could not be found.");
                    for (int side = 0; side < 2; side++)
                    {
                        Undo.RecordObject(pages[side], "Print single digit clue");
                        pages[side].sharedMaterial = MakePage(i, side, state.code[i]);
                        pages[side].name = side == 0 ? "Ink - Single Code Digit" : "Ink - Ranger Note";
                    }
                    EditorUtility.SetDirty(book); EditorUtility.SetDirty(clue);
                    PrefabUtility.SaveAsPrefabAsset(stations[i].gameObject, Folder + "/RangerJournal" + (i + 1) + ".prefab");
                }
                InstallLantern(interactor, lantern);
                EditorUtility.SetDirty(progress); EditorUtility.SetDirty(hud); EditorUtility.SetDirty(interactor);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(interactor.gameObject.scene);
                Undo.CollapseUndoOperations(group);
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }

        static Vector3 Ground(float x, float z)
        {
            var hits = Physics.RaycastAll(new Vector3(x, 95, z), Vector3.down, 50, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
            if (hits.Length == 0 || hits[0].normal.y < .85f) throw new InvalidOperationException("Book station needs clear, level ground at " + x + ", " + z);
            return new Vector3(x, hits[0].point.y + .01f, z);
        }

        static Material MakePage(int index, int side, char digit)
        {
            string name = "Book " + (index + 1) + (side == 0 ? " Digit" : " Note");
            var texture = new Texture2D(160, 218, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var rng = new System.Random(4173 + index * 2 + side); var pixels = new Color32[160 * 218];
            for (int i = 0; i < pixels.Length; i++) { int n = rng.Next(-5, 6); pixels[i] = new Color32((byte)(202+n), (byte)(186+n), (byte)(141+n), 255); }
            texture.SetPixels32(pixels);
            string ordinal = new[] { "FIRST", "SECOND", "THIRD", "FOURTH" }[index];
            if (side == 0)
            {
                Print(texture, "LOCK DIGIT", 82, 2); Print(texture, ordinal + " SLOT", 53, 2);
                Print(texture, digit.ToString(), 0, 9); Print(texture, "REMEMBER\nTHIS DIGIT", -65, 2);
            }
            else
            {
                Print(texture, "RANGER LOG", 82, 2); Print(texture, "SNOW TRAIL", 53, 2);
                string[] notes = { "FOLLOW THE\nROCKS TO\nTHE CABIN", "THE TRAIL\nCONTINUES\nNORTHWEST", "FIND THE\nOLD FIRE\nNEAR HOME", "THE CABIN\nIS JUST\nAHEAD" };
                Print(texture, notes[index], 0, 2); Print(texture, "FOUR BOOKS\nONE LOCK", -66, 2);
            }
            texture.Apply(); AssetDatabase.CreateAsset(texture, Folder + "/" + name + ".asset");
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name, mainTexture = texture, color = Color.white };
            AssetDatabase.CreateAsset(material, Folder + "/" + name + ".mat"); return material;
        }

        static void Print(Texture2D texture, string text, int centreY, int unit)
        {
            string[] lines = text.Split('\n'); int total = lines.Length * 7 * unit + (lines.Length - 1) * 3 * unit;
            int top = 109 + centreY + total / 2;
            for (int row=0;row<lines.Length;row++)
            {
                int left = (160 - (lines[row].Length * 6 - 1) * unit) / 2;
                for(int letter=0;letter<lines[row].Length;letter++) for(int gy=0;gy<7;gy++) for(int gx=0;gx<5;gx++)
                {
                    if (!CabinPixelText.GlyphPixel(lines[row][letter],gx,gy)) continue;
                    for(int dy=0;dy<unit;dy++) for(int dx=0;dx<unit;dx++)
                    {
                        int x=left+(letter*6+gx)*unit+dx, y=top-row*10*unit-gy*unit-dy-1;
                        if(x>=0 && x<160 && y>=0 && y<218) texture.SetPixel(x,y,new Color32(48,31,19,255));
                    }
                }
            }
        }

        static void InstallLantern(CabinInteractor interactor, Transform lantern)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(LanternPath);
            var visual = UnityEngine.Object.Instantiate(source); visual.name = "Held Ranger Lantern";
            foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            foreach (var light in visual.GetComponentsInChildren<Light>(true)) { light.range = 4.5f; light.intensity = .65f; light.shadows = LightShadows.None; }
            var heldPrefab = PrefabUtility.SaveAsPrefabAsset(visual, Folder + "/HeldLantern.prefab"); UnityEngine.Object.DestroyImmediate(visual);
            var item = ScriptableObject.CreateInstance<item_behaviour>(); item.itemName = "Ranger Lantern"; item.maxStack = 1; item.handHeld = heldPrefab;
            item.icon = MakeIcon(); AssetDatabase.CreateAsset(item, Folder + "/Ranger Lantern.asset");
            Undo.RecordObject(lantern.parent, "Fit supply table to player"); lantern.parent.localScale = Vector3.one * .5f;
            Undo.RecordObject(lantern, "Fit collectible lantern"); lantern.localScale = Vector3.one * 1.6f;
            var pickup = Undo.AddComponent<HotbarPickup>(lantern.gameObject); pickup.item = item;
            var pickupPrefab = PrefabUtility.SaveAsPrefabAsset(lantern.gameObject, Folder + "/LanternPickup.prefab"); item.iPrefrab = pickupPrefab; EditorUtility.SetDirty(item);
            var anchor = new GameObject("Right Hand Lantern Anchor").transform; Undo.RegisterCreatedObjectUndo(anchor.gameObject,"Add lantern hand anchor");
            anchor.SetParent(interactor.playerCamera.transform, false);
            Vector3 scale = interactor.playerCamera.transform.lossyScale;
            // Camera inherits this game's .437 player scale. Author the visual in metres.
            anchor.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
            anchor.localPosition = new Vector3(.25f / scale.x, -.23f / scale.y, .75f / scale.z);
            var held = Undo.AddComponent<HeldLanternView>(interactor.gameObject);
            held.hotbar = interactor.gameplay.hotbar; held.lanternItem = item; held.heldVisualPrefab = heldPrefab;
            held.handAnchor = anchor; held.playerCamera = interactor.playerCamera; held.health = interactor.gameplay.health;
            held.backpack = interactor.gameplay.backpack; held.cabinInteractor = interactor; held.puzzleBridge = interactor.gameplay;
            held.localScale = Vector3.one * .55f; held.localEulerAngles = new Vector3(0,-15,0);
            // The imported rig uses generic bone names. Raise only the right shoulder;
            // the left arm and all existing movement/climbing scripts keep their pose.
            held.armsVisual = interactor.playerCamera.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Bone_008");
            if (held.armsVisual != null)
                held.heldArmsLocalOffset = held.armsVisual.parent.InverseTransformVector(interactor.playerCamera.transform.TransformDirection(new Vector3(.06f,.17f,0)));
            EditorUtility.SetDirty(held);
            PrefabUtility.RecordPrefabInstancePropertyModifications(lantern.parent); PrefabUtility.RecordPrefabInstancePropertyModifications(lantern);
        }

        static Sprite MakeIcon()
        {
            var texture = new Texture2D(32,32,TextureFormat.RGBA32,false) { name="Lantern Pixel Icon",filterMode=FilterMode.Point };
            texture.SetPixels32(new Color32[32*32]);
            Color32 iron = new Color32(76,64,51,255), edge = new Color32(167,129,72,255), glow = new Color32(250,164,49,255), fire = new Color32(255,237,145,255);
            Action<int,int,int,int,Color32> rect=(x,y,w,h,c)=>{for(int py=y;py<y+h;py++)for(int px=x;px<x+w;px++)texture.SetPixel(px,py,c);};
            rect(11,24,3,5,edge);rect(18,24,3,5,edge);rect(12,28,8,2,edge);
            rect(8,22,16,3,iron);rect(6,3,20,4,iron);rect(8,7,3,15,edge);rect(21,7,3,15,edge);rect(11,7,10,15,glow);
            rect(14,9,5,8,fire);rect(15,17,3,3,fire);rect(6,3,20,1,edge);rect(8,24,16,1,edge);
            texture.Apply(); AssetDatabase.CreateAsset(texture, Folder+"/Lantern Icon.asset");
            var sprite = Sprite.Create(texture,new Rect(0,0,32,32),new Vector2(.5f,.5f),32);sprite.name="Lantern Icon";AssetDatabase.AddObjectToAsset(sprite,texture);return sprite;
        }
    }
}
#endif
