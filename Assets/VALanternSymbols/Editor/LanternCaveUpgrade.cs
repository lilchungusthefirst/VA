#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using VALockedCabin;
using VAArcticWorld30;

namespace VALanternSymbols.Editor
{
    public static class LanternCaveUpgrade
    {
        public const string Marker = "Cave Layout V2";
        [MenuItem("Tools/VA/Lantern Symbols/4 - Snow Cave And Separated Glyphs")]
        public static void UpgradeExisting()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before changing the cave.");
            var state = UnityEngine.Object.FindObjectsByType<LanternPuzzleState>(FindObjectsInactive.Include)
                .Single(s => s.puzzleId == "lantern-cave-01");
            Transform root = state.transform;
            if (root.Find(Marker) != null) throw new InvalidOperationException("This cave already has the new layout. Edit its children instead of applying it again.");
            var glyphs = root.GetComponentsInChildren<LanternRevealTarget>(true).OrderBy(g => g.name).ToArray();
            var switches = root.GetComponentsInChildren<StoneSwitch>(true);
            var cache = root.Find("Hidden Ranger Cache");
            if (glyphs.Length != 4 || switches.Length != 4 || cache == null) throw new InvalidOperationException("Expected the four existing glyphs/switches and original reward compartment.");
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Refine lantern snow cave");
            try
            {
                var stone = AssetDatabase.LoadAssetAtPath<Material>(LanternPuzzleSetup.Folder + "/Cave Dark.mat");
                if (stone == null) throw new InvalidOperationException("Existing cave material is missing.");
                var physics = Child("Cave Walls And Floor", root);
                Box("Solid Cave Foundation", physics, new Vector3(0,-.6f,9), new Vector3(8.7f,1.2f,18.5f), stone, true);
                Box("Left Wall Collision", physics, new Vector3(-4.35f,1.9f,9), new Vector3(.3f,3.8f,18.5f), stone, false);
                Box("Right Wall Collision", physics, new Vector3(4.35f,1.9f,9), new Vector3(.3f,3.8f,18.5f), stone, false);
                Box("Ceiling Collision", physics, new Vector3(0,3.9f,9), new Vector3(8.7f,.3f,18.5f), stone, false);
                // Cache opening retains its exact 1.8m width and original moving door/item components.
                Box("Rear Wall Left", physics, new Vector3(-1.575f,1.9f,17.1f), new Vector3(5.25f,3.8f,.4f), stone, true);
                Box("Rear Wall Right", physics, new Vector3(3.525f,1.9f,17.1f), new Vector3(1.35f,3.8f,.4f), stone, true);
                Box("Cache Lintel", physics, new Vector3(1.95f,2.65f,17.1f), new Vector3(1.8f,2.3f,.4f), stone, true);
                Box("Cache Rear Wall", physics, new Vector3(1.95f,1.9f,18), new Vector3(2.3f,3.8f,.2f), stone, true);
                Box("Cache Left Return", physics, new Vector3(.9f,1.9f,17.55f), new Vector3(.2f,3.8f,1.1f), stone, true);
                Box("Cache Right Return", physics, new Vector3(3f,1.9f,17.55f), new Vector3(.2f,3.8f,1.1f), stone, true);
                Box("Cache Roof", physics, new Vector3(1.95f,3.9f,17.55f), new Vector3(2.3f,.3f,1.3f), stone, true);
                BuildRamp(root, physics, stone);
                foreach (string old in new[] { "Rock Shell And Colliders", "Faceted Snow Rock Dressing", "Cave Instructions" })
                { var t = root.Find(old); if (t != null) Undo.DestroyObjectImmediate(t.gameObject); }

                // Numbered glyphs face inward from separate walls in the reading chamber.
                Vector3[] positions = { new Vector3(-3.75f,1.0f,3.0f), new Vector3(3.75f,1.35f,4.7f),
                    new Vector3(-3.75f,1.5f,6.0f), new Vector3(3.75f,.9f,3.0f) };
                float[] yaws = { -90,90,-90,90 };
                for (int i=0;i<4;i++)
                {
                    Undo.RecordObject(glyphs[i].transform,"Separate numbered glyphs");
                    glyphs[i].transform.localPosition=positions[i]; glyphs[i].transform.localRotation=Quaternion.Euler(0,yaws[i],0);
                }
                Undo.RecordObject(glyphs[0].transform.parent.gameObject,"Name reading area");
                glyphs[0].transform.parent.name="Scattered Numbered Glyphs";
                Undo.RecordObject(cache,"Move reward cache deeper into cave"); cache.localPosition=new Vector3(0,0,9);
                // A compact control panel is immediately left of the stone door. Its physical order
                // differs from the numbered clues, while symbol IDs and the saved sequence are unchanged.
                int[] panelOrder={2,0,3,1};
                for(int i=0;i<4;i++)
                {
                    var button=switches.Single(s=>s.symbolIndex==panelOrder[i]);
                    Undo.RecordObject(button.transform,"Place switch beside cache door");
                    button.transform.localPosition=new Vector3(-1.12f+(i%2)*.95f,i<2?1.5f:.62f,16.62f);
                    button.transform.localRotation=Quaternion.identity;
                }
                var panel = Box("Door Control Backing",physics,new Vector3(-.645f,1.06f,16.77f),new Vector3(2.05f,2.0f,.18f),stone,true);
                // An interrupted rock wall separates the two work areas; keep a wide path at right.
                Box("Reading Chamber Rock Divider",physics,new Vector3(-1.6f,1.8f,8.9f),new Vector3(5.15f,3.6f,.65f),stone,true);
                LanternCaveArt.Build(root);
                var granite=AssetDatabase.LoadAssetAtPath<Material>(LanternCaveArt.Folder+"/Granite_Main.mat");
                if(granite!=null)
                {
                    foreach(var renderer in physics.GetComponentsInChildren<MeshRenderer>())if(renderer.name!="Snow Fringe")renderer.sharedMaterial=granite;
                    physics.Find("Solid Cave Foundation").GetComponent<Renderer>().enabled=false;
                    BuildFloor(physics,granite);
                }
                AddWayfinding(root);
                UpdateClearing(root);
                foreach(var hud in UnityEngine.Object.FindObjectsByType<LanternPuzzleHUD>(FindObjectsInactive.Include))
                {
                    if(hud.puzzle!=state)continue;
                    Undo.RecordObject(hud,"Add reward icons");hud.showDistance=25;
                    LanternRewardIconSetup.AssignTo(hud);EditorUtility.SetDirty(hud);
                }
                Child(Marker,root);
                ValidateLayout(state);
                SavePrefab(root);
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
                Undo.CollapseUndoOperations(group);Selection.activeGameObject=root.gameObject;
            }
            catch { Undo.RevertAllDownToGroup(group);throw; }
        }

        public static float ValidateLayout(LanternPuzzleState state)
        {
            float closest=float.MaxValue;
            foreach(var glyph in state.GetComponentsInChildren<LanternRevealTarget>(true))
            foreach(var button in state.GetComponentsInChildren<StoneSwitch>(true))
                closest=Mathf.Min(closest,Vector3.Distance(glyph.samplePoint.position,button.transform.position));
            var actor=UnityEngine.Object.FindObjectsByType<CabinInteractor>().FirstOrDefault();
            var lamp=actor!=null?actor.GetComponent<LanternController>():null;
            float range=lamp!=null&&lamp.beam!=null?lamp.beam.spot.range:7;
            float interact=actor!=null?actor.interactionDistance:2.5f;
            // Account for the switch face/edge being nearer than the pivot, and round-off.
            if(closest<=range+interact+.6f)throw new InvalidOperationException("Glyphs must lie beyond simultaneous lantern-and-switch reach.");
            return closest;
        }

        static void UpdateClearing(Transform root)
        {
            foreach(var forest in UnityEngine.Object.FindObjectsByType<ArcticForest>())
            {
                if(forest.gameObject.scene!=root.gameObject.scene)continue;
                Undo.RecordObject(forest,"Expand cave forest clearing");
                var boxes=(forest.clearings??Array.Empty<ArcticForest.Clearing>()).ToList();
                var box=boxes.FirstOrDefault(b=>b!=null&&b.anchor==root);
                if(box==null){box=new ArcticForest.Clearing{anchor=root};boxes.Add(box);}
                box.center=new Vector3(0,2.2f,9);box.size=new Vector3(16,9,29);
                forest.clearings=boxes.ToArray();forest.RefreshClearings();EditorUtility.SetDirty(forest);
                PrefabUtility.RecordPrefabInstancePropertyModifications(forest);
            }
        }
        static void AddWayfinding(Transform root)
        {
            var ink=AssetDatabase.LoadAssetAtPath<Material>(LanternPuzzleSetup.Folder+"/Worn Chalk.mat");
            // Small physical lettering, no extra modal or input component.
            Text(root,"Door Instruction","MATCH THE NUMBERED GLYPHS",new Vector3(-.7f,2.28f,16.6f),.015f,ink);
            Text(root,"Reading Area Hint","FOUR MARKS\nONE SEQUENCE",new Vector3(-1.7f,1.15f,8.2f),.021f,ink);
        }
        static void BuildFloor(Transform parent,Material material)
        {
            Vector3[] v={new Vector3(-4.3f,.004f,-.25f),new Vector3(-4.3f,.004f,18.25f),new Vector3(4.3f,.004f,18.25f),new Vector3(4.3f,.004f,-.25f)};
            var mesh=new Mesh{name="Cave Stone Floor"};mesh.vertices=v;mesh.triangles=new[]{0,1,2,0,2,3};mesh.uv=v.Select(p=>new Vector2(p.x*.45f,p.z*.45f)).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,LanternCaveArt.Folder+"/CaveStoneFloor.asset");
            var floor=Child("Rough Stone Walking Surface",parent);floor.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;floor.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        static void Text(Transform parent,string name,string text,Vector3 position,float unit,Material ink)
        {
            var lines=text.Split('\n');int width=lines.Max(l=>l.Length)*6-1,height=lines.Length*10-3;
            var vertices=new List<Vector3>();var tris=new List<int>();
            for(int row=0;row<lines.Length;row++)for(int c=0;c<lines[row].Length;c++)for(int y=0;y<7;y++)for(int x=0;x<5;x++)
            {
                if(!CabinPixelText.GlyphPixel(lines[row][c],x,y))continue;
                float px=(c*6+x-(lines[row].Length*6-1)*.5f)*unit,py=(height*.5f-row*10-y)*unit;int n=vertices.Count;
                vertices.Add(new Vector3(px,py-unit,0));vertices.Add(new Vector3(px+unit,py-unit,0));vertices.Add(new Vector3(px+unit,py,0));vertices.Add(new Vector3(px,py,0));
                tris.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
            }
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
            string path="Assets/VALanternSymbols/ArtV2/"+name+".asset";AssetDatabase.CreateAsset(mesh,path);
            var obj=Child(name,parent);obj.localPosition=position;obj.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial=ink;
        }
        static void BuildRamp(Transform root,Transform parent,Material stone)
        {
            // The centre remains a smooth walkable ramp. Only its outer silhouette meanders.
            float[] zs={-4.5f,-3.7f,-2.8f,-1.9f,-1f,-.3f,.2f};
            float[] left={-1.12f,-1.58f,-1.86f,-1.75f,-2.08f,-2.04f,-2.1f};
            float[] right={1.04f,1.36f,1.7f,1.96f,1.85f,2.08f,2.1f};
            float[] frontJitter={.18f,-.13f,.04f,-.19f,.14f};
            const int columns=5;var vertices=new List<Vector3>();var triangles=new List<int>();
            float TerrainY(float x,float z)
            {
                var ray=root.TransformPoint(new Vector3(x,8,z));
                var hit=Physics.RaycastAll(ray,Vector3.down,20,~0,QueryTriggerInteraction.Ignore)
                    .Where(h=>!h.transform.IsChildOf(root)).OrderBy(h=>h.distance).FirstOrDefault();
                return hit.collider!=null?root.InverseTransformPoint(hit.point).y:-.25f;
            }
            for(int row=0;row<zs.Length;row++)for(int col=0;col<columns;col++)
            {
                float x=Mathf.Lerp(left[row],right[row],col/(float)(columns-1));
                float z=zs[row]+(row==0?frontJitter[col]:0);
                float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-3.4f,-.25f,z));
                float y=Mathf.Lerp(TerrainY(x,z)+.018f,.015f,blend);
                vertices.Add(new Vector3(x,y,z));
            }
            for(int z=0;z<zs.Length-1;z++)for(int x=0;x<columns-1;x++)
            {int n=z*columns+x;triangles.AddRange(new[]{n,n+columns,n+1,n+1,n+columns,n+columns+1});}
            var mesh=new Mesh{name="EntranceRamp"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.uv=vertices.Select(v=>new Vector2(v.x*.3f,v.z*.3f)).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
            if(!AssetDatabase.IsValidFolder("Assets/VALanternSymbols/ArtV2"))AssetDatabase.CreateFolder("Assets/VALanternSymbols","ArtV2");
            Mesh StoreMesh(Mesh generated,string path)
            {
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(existing==null){AssetDatabase.CreateAsset(generated,path);return generated;}
                Undo.RecordObject(existing,"Refine cave entrance outline");
                existing.Clear();existing.name=System.IO.Path.GetFileNameWithoutExtension(path);existing.indexFormat=generated.indexFormat;existing.vertices=generated.vertices;
                existing.normals=generated.normals;existing.uv=generated.uv;existing.subMeshCount=generated.subMeshCount;
                for(int i=0;i<generated.subMeshCount;i++)existing.SetTriangles(generated.GetTriangles(i),i,false);
                existing.bounds=generated.bounds;existing.UploadMeshData(false);
                UnityEngine.Object.DestroyImmediate(generated);EditorUtility.SetDirty(existing);return existing;
            }
            mesh=StoreMesh(mesh,"Assets/VALanternSymbols/ArtV2/EntranceRamp.asset");
            var ramp=Child("Terrain Fitted Entrance",parent);ramp.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;ramp.gameObject.AddComponent<MeshRenderer>().sharedMaterial=stone;ramp.gameObject.AddComponent<MeshCollider>().sharedMesh=mesh;

            // The irregular terrain-fitted stone perimeter needs no detached snow ribbons.
        }

        public static void RefreshExistingEntrance(Transform root)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play before refreshing the cave entrance.");
            if(root==null)throw new ArgumentNullException(nameof(root));
            var physics=root.Find("Cave Walls And Floor");
            if(physics==null)throw new InvalidOperationException("The V2 cave floor was not found.");
            var previous=physics.Find("Terrain Fitted Entrance");
            var stone=LanternCaveArt.RockMaterial;
            if(stone==null)throw new InvalidOperationException("Build the natural cave art before refreshing the entrance.");
            if(previous!=null)Undo.DestroyObjectImmediate(previous.gameObject);
            BuildRamp(root,physics,stone);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }
        static Transform Child(string name,Transform parent)
        {var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,name);go.transform.SetParent(parent,false);return go.transform;}
        static GameObject Box(string name,Transform parent,Vector3 position,Vector3 scale,Material material,bool visible)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;Undo.RegisterCreatedObjectUndo(go,name);
            go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;
            go.GetComponent<Renderer>().sharedMaterial=material;go.GetComponent<Renderer>().enabled=visible;return go;
        }
        public static void SavePrefab(Transform root)
        {
            Vector3 position=root.position;Quaternion rotation=root.rotation;
            try{root.SetPositionAndRotation(Vector3.zero,Quaternion.identity);PrefabUtility.SaveAsPrefabAsset(root.gameObject,LanternPuzzleSetup.Folder+"/Puzzle2_LanternCave.prefab");}
            finally{root.SetPositionAndRotation(position,rotation);}
        }
    }
}
#endif
