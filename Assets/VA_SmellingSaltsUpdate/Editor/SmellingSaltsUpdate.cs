#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VAHotbar;
using VAMultiplayer;
using Newtonsoft.Json;

namespace VAEditorTools
{
    public sealed class SmellingSaltsUpdate : EditorWindow
    {
        const string Output = @"C:\Users\Efeak\Documents\ChatGPT\VA Grind\outputs\SmellingSalts_20261126";
        const string ItemPath = "Assets/VAMultiplayer/SmellingSalts/SmellingSalts_Item.asset";
        const string PrefabPath = "Assets/VAMultiplayer/SmellingSalts/SmellingSalts_Pickup.prefab";
        const string IconPath = "Assets/VA_SmellingSaltsUpdate/SmellingSalts_Icon.png";
        string status = "Inspect the current scene before applying.";
        Vector2 scroll;
        static Transform[] Transforms => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
        static object V(Vector3 v) => new {x=v.x,y=v.y,z=v.z};
        static string Hierarchy(Transform t) => t.parent == null ? t.name : Hierarchy(t.parent)+"/"+t.name;
        static Transform Named(string name) => Transforms.Single(t => t.name == name && t.gameObject.activeInHierarchy && (t.parent==null||t.parent.name!=name));
        static item_behaviour Item => AssetDatabase.LoadAssetAtPath<item_behaviour>(ItemPath);
        static HotbarPickup[] Salts => Transforms.Select(t=>t.GetComponent<HotbarPickup>()).Where(p=>p!=null&&p.item==Item).ToArray();
        static void Write(string filename,object value) { Directory.CreateDirectory(Output); File.WriteAllText(Path.Combine(Output,filename),JsonConvert.SerializeObject(value,Formatting.Indented)); }
        [MenuItem("VA Game/Smelling Salts Update")]
        public static void Open() { var w=GetWindow<SmellingSaltsUpdate>("Smelling Salts"); w.minSize=new Vector2(480,360); w.Show(); }
        void OnGUI()
        {
            GUILayout.Label("Smelling Salts — map and icon",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Uses the existing pickup prefab and item. Adds a transparent PSX icon and distributes six bottles across the adventure.",MessageType.Info);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if(GUILayout.Button("1. Inspect current placements",GUILayout.Height(34))) Run(Inspect);
                if(GUILayout.Button("2. Apply placements and icon",GUILayout.Height(34))) Run(Apply);
                if(GUILayout.Button("3. Verify saved placements",GUILayout.Height(34))) Run(Verify);
                if(GUILayout.Button("Refine cabin floor placement",GUILayout.Height(34))) Run(RefineCabin);
            }
            using(new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                if(GUILayout.Button("4. Test pickup and hotbar in Play Mode",GUILayout.Height(34))) Run(TestPickup);
            scroll=EditorGUILayout.BeginScrollView(scroll); EditorGUILayout.SelectableLabel(status,EditorStyles.wordWrappedLabel,GUILayout.MinHeight(130)); EditorGUILayout.EndScrollView();
        }
        void Run(Action action) { try { action(); } catch(Exception e) {status=e.ToString();Write("last-error.json",new {error=e.ToString()}); Debug.LogException(e);} Repaint(); }
        void Inspect()
        {
            var all=Transforms;
            Write("inspection.json",new {
                scene=SceneManager.GetActiveScene().path, dirty=SceneManager.GetActiveScene().isDirty,
                icon=Item.icon == null ? null : AssetDatabase.GetAssetPath(Item.icon),
                salts=Salts.Select(p=>new {p.name,pos=V(p.transform.position),id=p.GetComponent<VANetworkPickupId>()?.id}),
                landmarks=all.Where(t=>t.gameObject.activeInHierarchy && (t.name.Contains("Camp")||t.name.Contains("Supply Table")||t.name.Contains("Grotto")||t.name=="PS1_Cellular_Station"||t.name=="PS1_Generator"||t.name=="Wooden_Fire_Lookout_PS1"||t.name=="Station Ground"))
                    .Select(t=>new {path=Hierarchy(t),position=V(t.position),rotation=V(t.eulerAngles),scale=V(t.lossyScale),colliders=t.GetComponentsInChildren<Collider>().Take(30).Select(c=>new {c.name,center=V(c.bounds.center),size=V(c.bounds.size)})})
            });
            status="Inspected "+Salts.Length+" existing bottles. Report saved. Current icon: "+(Item.icon==null?"MISSING":Item.icon.name);
        }
        sealed class Placement { public string name; public HotbarPickup existing; public Vector3 position; public Quaternion rotation; public string support; public Vector3 approach; }
        Placement Ground(string name,HotbarPickup old,Vector3 near,Quaternion facing,Transform supportRoot=null)
        {
            // Search close to the intended landmark, never the entire world or a random terrain point.
            foreach(float radius in new[]{0f,.3f,.6f,1f,1.5f})
            for(int j=0;j<(radius==0?1:12);j++)
            {
                float a=j*Mathf.PI/6; var p=near+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
                var hits=Physics.RaycastAll(p+Vector3.up*.6f,Vector3.down,2f,~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance);
                foreach(var h in hits)
                {
                    if(h.normal.y<.94f || h.collider.GetComponentInParent<HotbarPickup>()!=null || h.collider.GetComponentInParent<CharacterController>()!=null) continue;
                    if(supportRoot!=null&&!h.transform.IsChildOf(supportRoot)) continue;
                    var bottom=h.point+Vector3.up*.008f;
                    var overlaps=Physics.OverlapBox(bottom+Vector3.up*.12f,new Vector3(.075f,.105f,.075f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
                    if(overlaps.Any(c=>c!=h.collider && c.GetComponentInParent<HotbarPickup>()==null)) continue;
                    if(!Approach(bottom+Vector3.up*.13f,null,out var eye)) continue;
                    return new Placement{name=name,existing=old,position=bottom,rotation=facing,support=Hierarchy(h.transform),approach=eye};
                }
            }
            throw new InvalidOperationException("No safe, reachable support found for "+name+" near "+near+". No placements have been applied.");
        }
        static bool Approach(Vector3 target,HotbarPickup pickup,out Vector3 eye)
        {
            foreach(float radius in new[]{1.0f,1.5f,2f}) for(int i=0;i<16;i++)
            {
                float a=i*Mathf.PI/8;var side=target+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);
                var surfaces=Physics.RaycastAll(side+Vector3.up*.25f,Vector3.down,2f,~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance);
                foreach(var floor in surfaces)
                {
                    if(floor.normal.y<.8f||floor.collider.GetComponentInParent<HotbarPickup>()!=null) continue;
                    var feet=floor.point+Vector3.up*.06f;
                    if(Physics.CheckCapsule(feet+Vector3.up*.3f,feet+Vector3.up*1.45f,.28f,~0,QueryTriggerInteraction.Ignore)) continue;
                    eye=feet+Vector3.up*1.55f;
                    var vector=target-eye;
                    if(vector.magnitude>2.9f)continue;
                    var hits=Physics.RaycastAll(eye,vector.normalized,vector.magnitude+.04f,~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance).ToArray();
                    if(pickup==null ? hits.Length==0 : hits.Length>0 && hits[0].collider.GetComponentInParent<HotbarPickup>()==pickup) return true;
                }
            }
            eye=Vector3.zero;return false;
        }
        void Apply()
        {
            if(SceneManager.GetActiveScene().path!="Assets/_Recovery/0 (1).unity")throw new InvalidOperationException("Open the existing mountain map first.");
            if(Salts.Any(p=>p.name=="Smelling Salts - Survey Camp"))throw new InvalidOperationException("This update is already installed. Use Verify.");
            var old=Salts.ToDictionary(p=>p.name);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if(prefab==null||Item==null)throw new InvalidOperationException("Existing salts assets are missing.");
            var table=Named("Cabin Supply Table"); var camp=Named("Folded Camp Supply Crate"); var cave=Named("Puzzle 2 - Lantern Grotto"); var station=Named("PS1_Cellular_Station");
            Physics.SyncTransforms();
            var placements=new [] {
                Ground("Smelling Salts - Crash Site",old["Smelling Salts - Crash 1"],old["Smelling Salts - Crash 1"].transform.position,Quaternion.Euler(0,160,0)),
                Ground("Smelling Salts - Cabin",old["Smelling Salts - Cabin"],old["Smelling Salts - Cabin"].transform.position,table.rotation),
                Ground("Smelling Salts - Survey Camp",old["Smelling Salts - Crash 2"],camp.position+new Vector3(.65f,-.2f,.35f),Quaternion.Euler(0,155,0)),
                Ground("Smelling Salts - Cave Entrance",null,cave.TransformPoint(new Vector3(-2.7f,.05f,-1.8f)),cave.rotation),
                Ground("Smelling Salts - Generator",old["Smelling Salts - Generator"],old["Smelling Salts - Generator"].transform.position,Quaternion.Euler(0,160,0)),
                Ground("Smelling Salts - Radio Station",null,Named("Emergency Radio").position+new Vector3(.8f,-.7f,-.65f),station.rotation)
            };
            // A saved restore point also captures any unsaved changes currently in the user's scene.
            string backup="Assets/VA_SmellingSaltsUpdate/Before_SmellingSalts.unity";
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(backup)==null && !EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),backup,true))throw new IOException("Scene backup failed.");
            Write("before.json",new {scene=SceneManager.GetActiveScene().path,backup,icon=Item.icon==null?null:AssetDatabase.GetAssetPath(Item.icon),salts=old.Values.Select(p=>new{p.name,pos=V(p.transform.position),rot=V(p.transform.eulerAngles),id=p.GetComponent<VANetworkPickupId>()?.id})});
            var importer=(TextureImporter)AssetImporter.GetAtPath(IconPath);
            importer.textureType=TextureImporterType.Sprite; importer.spriteImportMode=SpriteImportMode.Single;
            importer.alphaIsTransparency=true;importer.mipmapEnabled=false;importer.filterMode=FilterMode.Point;
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=256;importer.npotScale=TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            var icon=AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);if(icon==null)throw new InvalidOperationException("Icon sprite import failed.");
            Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Distribute smelling salts and assign icon");
            try {
                Undo.RecordObject(Item,"Assign smelling salts icon");Item.icon=icon;EditorUtility.SetDirty(Item);
                foreach(var p in placements){
                    var go=p.existing!=null?p.existing.gameObject:(GameObject)PrefabUtility.InstantiatePrefab(prefab,SceneManager.GetActiveScene());
                    if(p.existing==null)Undo.RegisterCreatedObjectUndo(go,"Add smelling salts");
                    Undo.RecordObject(go,"Name smelling salts");Undo.RecordObject(go.transform,"Move smelling salts");
                    go.name=p.name;go.transform.SetPositionAndRotation(p.position,p.rotation);
                    var id=go.GetComponent<VANetworkPickupId>()??Undo.AddComponent<VANetworkPickupId>(go);
                    if(string.IsNullOrEmpty(id.id)){Undo.RecordObject(id,"Assign pickup identity");id.id=Guid.NewGuid().ToString("N");}
                    PrefabUtility.RecordPrefabInstancePropertyModifications(go);PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);PrefabUtility.RecordPrefabInstancePropertyModifications(id);
                }
                Physics.SyncTransforms();
                Validate();
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                if(!EditorSceneManager.SaveScene(SceneManager.GetActiveScene()))throw new IOException("Scene save failed.");
                Undo.CollapseUndoOperations(group);
                Write("placements.json",placements.Select(p=>new{p.name,position=V(p.position),p.support,approachEye=V(p.approach)}));
                Verify();status="Applied and saved six placements and the new icon.\n"+status;
            }catch{Undo.RevertAllDownToGroup(group);throw;}
        }
        static void Validate()
        {
            var all=Transforms.Select(t=>t.GetComponent<VANetworkPickupId>()).Where(t=>t!=null).ToArray();
            if(all.Any(x=>string.IsNullOrEmpty(x.id))||all.GroupBy(x=>x.id).Any(g=>g.Count()>1))throw new InvalidOperationException("Network pickup IDs must all be present and unique.");
            foreach(var p in Salts)if(!Approach(p.transform.position+Vector3.up*.13f,p,out _))throw new InvalidOperationException("Pickup is blocked: "+p.name);
        }
        void RefineCabin()
        {
            var bottle=Salts.Single(p=>p.name=="Smelling Salts - Cabin");
            var spot=Ground(bottle.name,bottle,new Vector3(322.1f,69.49495f,-17605.8f),bottle.transform.rotation);
            Undo.RecordObject(bottle.transform,"Place cabin smelling salts at floor level");
            bottle.transform.position=spot.position;
            PrefabUtility.RecordPrefabInstancePropertyModifications(bottle.transform);
            Physics.SyncTransforms();Validate();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Write("cabin-refinement.json",new {position=V(spot.position),spot.support,approachEye=V(spot.approach)});
            Verify();
            Selection.activeGameObject=bottle.gameObject;
            if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.LookAt(spot.position+Vector3.up*.1f,Quaternion.LookRotation(spot.position+Vector3.up*.13f-spot.approach),1.6f,false,true);
        }
        void Verify()
        {
            Physics.SyncTransforms();Validate();var salts=Salts;var icon=Item.icon;
            Write("verification.json",new{scene=SceneManager.GetActiveScene().path,count=salts.Length,icon=icon==null?null:AssetDatabase.GetAssetPath(icon),spriteSize=icon==null?null:V(new Vector3(icon.rect.width,icon.rect.height,0)),allUnique=true,
                pickups=salts.Select(p=>new{p.name,pos=V(p.transform.position),id=p.GetComponent<VANetworkPickupId>().id,reachable=Approach(p.transform.position+Vector3.up*.13f,p,out _)}),
                errors=UnityEditor.Compilation.CompilationPipeline.GetAssemblies().Length==0?"No assemblies":"Compiled"});
            status="Verified "+salts.Length+" reachable pickups. All network IDs are unique.\nIcon: "+(icon==null?"MISSING":icon.name)+"\nScene: "+SceneManager.GetActiveScene().path;
        }
        void TestPickup()
        {
            var hotbar=UnityEngine.Object.FindAnyObjectByType<HotbarController>();
            var p=Salts.FirstOrDefault();
            if(hotbar==null||p==null)throw new InvalidOperationException("Run the mountain scene first.");
            int before=Salts.Length;bool collected=p.TryCollect(hotbar);bool inSlots=Enumerable.Range(0,4).Any(i=>hotbar.Slots.Get(i)==Item);
            Write("runtime-test.json",new{frame=Time.frameCount,collected,inSlots,icon=Item.icon==null?null:Item.icon.name,before,marked=p.IsCollected,active=p.gameObject.activeSelf});
            status="Pickup test: "+collected+"; item in hotbar: "+inSlots+". Exit Play Mode to restore scene pickups.";
        }
    }
}
#endif
