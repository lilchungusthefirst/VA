#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using Newtonsoft.Json;
namespace VAEditorTools {
public sealed class CampUpgrade : EditorWindow {
 const string Output=@"C:\Users\Efeak\Documents\ChatGPT\VA Grind\outputs\CampUpgrade_20261126";
 string status="Inspect the current camp.";
 static Transform[] All => SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<Transform>(true)).ToArray();
 static Transform Camp => All.Single(t=>t.name=="02 - Abandoned Survey Camp");
 static object V(Vector3 v)=>new{x=v.x,y=v.y,z=v.z};
 static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
 static void Write(string f,object o){Directory.CreateDirectory(Output);File.WriteAllText(Path.Combine(Output,f),JsonConvert.SerializeObject(o,Formatting.Indented));}
 [MenuItem("VA Game/Camp Upgrade")] public static void Open(){GetWindow<CampUpgrade>("Camp Upgrade").Show();}
 void OnGUI(){GUILayout.Label("Survey camp — scale and collision",EditorStyles.boldLabel);using(new EditorGUI.DisabledScope(Application.isPlaying)){if(GUILayout.Button("Inspect camp",GUILayout.Height(36)))Run(Inspect);if(GUILayout.Button("Build improved camp",GUILayout.Height(36)))Run(Build);if(GUILayout.Button("Verify collisions and scale",GUILayout.Height(36)))Run(Verify);}if(GUILayout.Button("Render camp previews",GUILayout.Height(36)))Run(Preview);using(new EditorGUI.DisabledScope(!Application.isPlaying)){if(GUILayout.Button("Visit camp in Play Mode",GUILayout.Height(36)))Run(Visit);if(GUILayout.Button("Run Play Mode collision test",GUILayout.Height(36)))Run(Verify);}EditorGUILayout.SelectableLabel(status,EditorStyles.wordWrappedLabel,GUILayout.MinHeight(210));}
 void Run(Action a){try{a();}catch(Exception e){status=e.ToString();Write("error.json",new{error=status});Debug.LogException(e);}}
 void Inspect(){var c=Camp;Write("inspection.json",new{scene=SceneManager.GetActiveScene().path,dirty=SceneManager.GetActiveScene().isDirty,camp=V(c.position),rotation=V(c.eulerAngles),
 objects=c.GetComponentsInChildren<Transform>(true).Select(t=>new{path=PathOf(t),active=t.gameObject.activeSelf,position=V(t.position),local=V(t.localPosition),rotation=V(t.localEulerAngles),scale=V(t.localScale),components=t.GetComponents<Component>().Where(x=>x!=null).Select(x=>new{type=x.GetType().FullName,data=(x is MonoBehaviour||x is Collider)?EditorJsonUtility.ToJson(x):null}),renderers=t.GetComponents<Renderer>().Select(r=>new{center=V(r.bounds.center),size=V(r.bounds.size),materials=r.sharedMaterials.Select(m=>m==null?null:AssetDatabase.GetAssetPath(m))}),mesh=t.GetComponent<MeshFilter>()==null||t.GetComponent<MeshFilter>().sharedMesh==null?null:AssetDatabase.GetAssetPath(t.GetComponent<MeshFilter>().sharedMesh)}),
 nearby=All.Where(t=>Vector3.Distance(t.position,c.position)<15&& !t.IsChildOf(c)).Select(t=>new{path=PathOf(t),pos=V(t.position),components=t.GetComponents<Component>().Where(x=>x!=null).Select(x=>x.GetType().FullName)}),
 players=All.Where(t=>t.GetComponent<CharacterController>()!=null).Select(t=>new{path=PathOf(t),pos=V(t.position),scale=V(t.lossyScale),controller=EditorJsonUtility.ToJson(t.GetComponent<CharacterController>()),components=t.GetComponents<Component>().Where(x=>x!=null).Select(x=>new{type=x.GetType().FullName,data=EditorJsonUtility.ToJson(x)})})});
 Selection.activeGameObject=c.gameObject;if(SceneView.lastActiveSceneView!=null)SceneView.lastActiveSceneView.LookAt(c.position,Quaternion.Euler(30,35,0),12f,false,true);status="Camp inspected. Report saved.";}
 const string AssetRoot="Assets/VA_CampUpgrade";
 static Transform Improved => Camp.Find("Camp Improvements");
 static Material Mat(string n)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/VARouteDiscoveries/Art/"+n+".mat");
 static mvmt Player => UnityEngine.Object.FindAnyObjectByType<mvmt>();
 static float Unit => Player.GetComponent<CapsuleCollider>().height*Player.transform.lossyScale.y/1.8f;
 static Transform Group(string name,Transform parent,Vector3 pos){var g=new GameObject(name);Undo.RegisterCreatedObjectUndo(g,"Build survey camp");g.transform.SetParent(parent,false);g.transform.localPosition=pos;return g.transform;}
 static GameObject Box(string name,Transform parent,Vector3 pos,Vector3 size,Material mat,bool solid=true){var g=GameObject.CreatePrimitive(PrimitiveType.Cube);Undo.RegisterCreatedObjectUndo(g,"Build survey camp");g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=mat;if(!solid)UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());return g;}
 static GameObject Rod(string name,Transform parent,Vector3 a,Vector3 b,float diameter,Material mat,bool solid=true){var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Undo.RegisterCreatedObjectUndo(g,"Build survey camp");g.name=name;g.transform.SetParent(parent,false);g.transform.localPosition=(a+b)*.5f;g.transform.localRotation=Quaternion.FromToRotation(Vector3.up,b-a);g.transform.localScale=new Vector3(diameter,Vector3.Distance(a,b)*.5f,diameter);g.GetComponent<Renderer>().sharedMaterial=mat;if(!solid)UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());return g;}
 static float Ground(Vector3 point){var hits=Physics.RaycastAll(new Vector3(point.x,Camp.position.y+5,point.z),Vector3.down,14,~0,QueryTriggerInteraction.Ignore).Where(h=>h.collider.name=="Ground collision"&&h.normal.y>.6f).OrderBy(h=>h.distance).ToArray();if(hits.Length==0)throw new Exception("No terrain under camp at "+point);return hits[0].point.y;}
 static Transform GroundGroup(string name,Vector2 xz){var p=Improved.TransformPoint(new Vector3(xz.x,0,xz.y));p.y=Ground(p);var t=Group(name,Improved,Vector3.zero);t.position=p;return t;}
 static GameObject MeshObject(string name,Transform parent,Vector3[] verts,int[] triangles,Material material,bool solid=true){var mesh=new Mesh{name=name};mesh.vertices=verts;mesh.triangles=triangles;mesh.uv=verts.Select(v=>new Vector2(v.x,v.y+v.z)).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();string path=AssetRoot+"/Meshes/"+name.Replace(" ","_")+".asset";AssetDatabase.CreateAsset(mesh,path);var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));Undo.RegisterCreatedObjectUndo(go,"Build camp mesh");go.transform.SetParent(parent,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=material;if(solid){var mc=go.AddComponent<MeshCollider>();mc.sharedMesh=mesh;mc.convex=true;}return go;}
 static GameObject Panel(string name,Transform parent,Vector2[] polygon,float z,Material mat){int n=polygon.Length;var vs=new Vector3[n*2];for(int i=0;i<n;i++){vs[i]=new Vector3(polygon[i].x,polygon[i].y,z-.05f);vs[i+n]=new Vector3(polygon[i].x,polygon[i].y,z+.05f);}var tris=new List<int>();for(int i=1;i<n-1;i++){tris.AddRange(new[]{0,i+1,i,n,n+i,n+i+1});}for(int i=0;i<n;i++){int j=(i+1)%n;tris.AddRange(new[]{i,j,j+n,i,j+n,i+n});}return MeshObject(name,parent,vs,tris.ToArray(),mat);}
 void Build(){
  if(Application.isPlaying||SceneManager.GetActiveScene().path!="Assets/_Recovery/0 (1).unity")throw new Exception("Open the mountain scene in Edit Mode.");
  if(Improved!=null)throw new Exception("Camp already improved. Use Verify.");
  var player=Player;if(player==null)throw new Exception("Player missing.");
  float u=Unit;if(u<.2f||u>2f)throw new Exception("Unexpected character dimensions.");
  var camp=Camp;var moment=camp.GetComponentInChildren<VARouteDiscoveries.TrailMoment>(true);if(moment==null)throw new Exception("Camp radio event missing.");
  var salt=All.Single(t=>t.name=="Smelling Salts - Survey Camp");
  if(!EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),AssetRoot+"/Before_CampUpgrade.unity",true))throw new Exception("Scene backup failed.");
  Directory.CreateDirectory(AssetRoot+"/Meshes");AssetDatabase.Refresh();
  Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Improve survey camp");
  try {
   var before=camp.GetComponentsInChildren<Transform>(true).Where(t=>t.parent==camp).ToArray();
   foreach(var t in before)if(t!=moment.transform&&t.name!="Footprints Into The Forest"){Undo.RecordObject(t.gameObject,"Replace camp props");t.gameObject.SetActive(false);}
   var root=Group("Camp Improvements",camp,Vector3.zero);root.localScale=Vector3.one*u;
   var canvas=Mat("Faded Rescue Canvas");var wood=Mat("Weathered Tent Poles");var charcoal=Mat("Cold Charcoal");var snow=Mat("Wind Packed Snow");var metal=Mat("Oxidised Steel");var fabric=Mat("Abandoned Bedroll");
   var tent=GroundGroup("Expedition Tent",new Vector2(0,2.5f));
   float max=0;foreach(float x in new[]{-1.7f,1.7f})foreach(float z in new[]{-2.2f,2.2f})max=Mathf.Max(max,Ground(tent.TransformPoint(new Vector3(x,0,z))));tent.position=new Vector3(tent.position.x,max+.025f*u,tent.position.z);
   Box("Tent Floor",tent,new Vector3(0,0,0),new Vector3(3.4f,.12f,4.4f),charcoal);
   Box("Tent Left Wall",tent,new Vector3(-1.7f,.85f,0),new Vector3(.12f,1.7f,4.4f),canvas);
   Box("Tent Right Wall",tent,new Vector3(1.7f,.85f,0),new Vector3(.12f,1.7f,4.4f),canvas);
   float angle=Mathf.Atan2(1f,1.7f)*Mathf.Rad2Deg;float roofWidth=Mathf.Sqrt(1.7f*1.7f+1);
   var left=Box("Tent Left Roof",tent,new Vector3(-.85f,2.2f,0),new Vector3(roofWidth,.1f,4.55f),canvas);left.transform.localRotation=Quaternion.Euler(0,0,angle);
   var right=Box("Tent Right Roof",tent,new Vector3(.85f,2.2f,0),new Vector3(roofWidth,.1f,4.55f),canvas);right.transform.localRotation=Quaternion.Euler(0,0,-angle);
   Panel("Tent Rear Canvas",tent,new[]{new Vector2(-1.7f,0),new Vector2(1.7f,0),new Vector2(1.7f,1.7f),new Vector2(0,2.7f),new Vector2(-1.7f,1.7f)},2.2f,canvas);
   Panel("Tent Front Left",tent,new[]{new Vector2(-1.7f,0),new Vector2(-.725f,0),new Vector2(-.725f,2.2735f),new Vector2(-1.7f,1.7f)},-2.2f,canvas);
   Panel("Tent Front Right",tent,new[]{new Vector2(.725f,0),new Vector2(1.7f,0),new Vector2(1.7f,1.7f),new Vector2(.725f,2.2735f)},-2.2f,canvas);
   Panel("Tent Door Lintel",tent,new[]{new Vector2(-.725f,2.15f),new Vector2(.725f,2.15f),new Vector2(.725f,2.2735f),new Vector2(0,2.7f),new Vector2(-.725f,2.2735f)},-2.2f,canvas);
   Rod("Left Entrance Pole",tent,new Vector3(-.77f,0,-2.26f),new Vector3(-.77f,2.18f,-2.26f),.07f,metal);
   Rod("Right Entrance Pole",tent,new Vector3(.77f,0,-2.26f),new Vector3(.77f,2.18f,-2.26f),.07f,metal);
   Rod("Tent Ridge",tent,new Vector3(0,2.74f,-2.35f),new Vector3(0,2.74f,2.35f),.08f,wood);
   var sn1=Box("Roof Snow Left",tent,new Vector3(-.52f,2.45f,.28f),new Vector3(1.2f,.055f,3.9f),snow,false);sn1.transform.localRotation=left.transform.localRotation;
   var sn2=Box("Roof Snow Right",tent,new Vector3(.52f,2.45f,.18f),new Vector3(1.2f,.055f,4.05f),snow,false);sn2.transform.localRotation=right.transform.localRotation;
   float frontY=(Ground(tent.TransformPoint(new Vector3(0,0,-3.3f)))-tent.position.y)/u+.02f;
   var rampVerts=new[]{new Vector3(-.71f,frontY-.1f,-3.3f),new Vector3(.71f,frontY-.1f,-3.3f),new Vector3(.71f,-.1f,-2.1f),new Vector3(-.71f,-.1f,-2.1f),new Vector3(-.71f,frontY,-3.3f),new Vector3(.71f,frontY,-3.3f),new Vector3(.71f,.06f,-2.1f),new Vector3(-.71f,.06f,-2.1f)};
   MeshObject("Tent Entrance Ramp",tent,rampVerts,new[]{0,2,1,0,3,2,4,5,6,4,6,7,0,1,5,0,5,4,1,2,6,1,6,5,2,3,7,2,7,6,3,0,4,3,4,7},charcoal);
   for(int side=-1;side<=1;side+=2)for(int end=-1;end<=1;end+=2){var a=new Vector3(side*1.65f,1.6f,end*1.7f);var b=new Vector3(side*2.25f,0,end*2.1f);b.y=(Ground(tent.TransformPoint(b))-tent.position.y)/u+.08f;Rod("Tent Guy "+side+" "+end,tent,a,b,.025f,metal);Rod("Tent Stake "+side+" "+end,tent,b-Vector3.up*.14f,b+Vector3.up*.12f,.055f,wood);}
   for(int i=0;i<2;i++){float x=i==0?-.95f:.95f;Box("Sleeping Bag "+i,tent,new Vector3(x,.15f,.6f),new Vector3(.68f,.18f,1.95f),fabric);Rod("Rolled Blanket "+i,tent,new Vector3(x-.3f,.29f,1.45f),new Vector3(x+.3f,.29f,1.45f),.26f,fabric);for(int j=0;j<3;j++)Box("Bedroll Stitch "+i+" "+j,tent,new Vector3(x,.245f,.1f+j*.5f),new Vector3(.62f,.012f,.025f),wood,false);}
   var table=GroundGroup("Survey Table",new Vector2(-3.05f,-.45f));
   Box("Survey Table Top",table,new Vector3(0,.82f,0),new Vector3(1.8f,.1f,.95f),wood);
   for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Box("Table Leg "+x+" "+z,table,new Vector3(x*.72f,.4f,z*.34f),new Vector3(.12f,.8f,.12f),wood);
   Box("Table Brace",table,new Vector3(0,.3f,0),new Vector3(1.5f,.11f,.1f),wood);
   // Move the original detailed radio as one assembly; keep the event and audio references.
   var radio=Group("Survey Radio",table,new Vector3(.13f,.87f,0));
   foreach(var old in before.Where(t=>t.name=="Weathered Portable Receiver"||t.name.StartsWith("Receiver ")||t.name=="Bent Receiver Aerial")){var clone=UnityEngine.Object.Instantiate(old.gameObject);Undo.RegisterCreatedObjectUndo(clone,"Reuse camp radio");clone.name=old.name;clone.SetActive(true);clone.transform.SetParent(radio,false);clone.transform.localPosition=old.localPosition-new Vector3(-2.1f,.5f,-1.65f);clone.transform.localRotation=old.localRotation;clone.transform.localScale=old.localScale;}
   Box("Radio Solid Body",radio,new Vector3(0,.17f,0),new Vector3(.6f,.34f,.22f),fabric).GetComponent<Renderer>().enabled=false;
   var lantern=UnityEngine.Object.Instantiate(before.Single(t=>t.name=="Unlit Camp Lantern").gameObject);Undo.RegisterCreatedObjectUndo(lantern,"Reuse lantern");lantern.name="Camp Lantern";lantern.SetActive(true);lantern.transform.SetParent(table,false);lantern.transform.localScale=Vector3.one;FitHeight(lantern,.37f);SetBottom(lantern,new Vector3(-.61f,.88f,.08f),table);AddMeshColliders(lantern);foreach(var light in lantern.GetComponentsInChildren<Light>(true)){light.enabled=true;light.intensity=.55f;light.range=1.8f*u;light.shadows=LightShadows.None;}
   Box("Survey Map",table,new Vector3(.12f,.878f,-.28f),new Vector3(.5f,.012f,.24f),snow,false);
   for(int i=0;i<3;i++)Box("Map Route "+i,table,new Vector3(-.03f+i*.12f,.886f,-.28f),new Vector3(.06f,.004f,.12f),charcoal,false);
   var crate=GroundGroup("Supply Crates",new Vector2(3.2f,.1f));
   Box("Supply Crate",crate,new Vector3(0,.32f,0),new Vector3(1.1f,.64f,.8f),wood);
   for(int i=-1;i<=1;i+=2){Box("Crate Strap "+i,crate,new Vector3(i*.36f,.326f,0),new Vector3(.07f,.66f,.82f),metal);}
   Box("Crate Lid",crate,new Vector3(0,.66f,0),new Vector3(1.16f,.06f,.86f),wood);
   Box("Medical Mark Vertical",crate,new Vector3(0,.32f,-.407f),new Vector3(.065f,.22f,.014f),snow,false);Box("Medical Mark Horizontal",crate,new Vector3(0,.32f,-.409f),new Vector3(.22f,.065f,.014f),snow,false);
   Undo.RecordObject(salt,"Position camp supply pickup");salt.position=crate.TransformPoint(new Vector3(0,.7f,0));PrefabUtility.RecordPrefabInstancePropertyModifications(salt);
   var fire=GroundGroup("Cold Campfire",new Vector2(1.75f,-2.7f));
   var ash=GameObject.CreatePrimitive(PrimitiveType.Cylinder);Undo.RegisterCreatedObjectUndo(ash,"Campfire ash");ash.name="Campfire Ash";ash.transform.SetParent(fire,false);ash.transform.localScale=new Vector3(1.45f,.02f,1.45f);ash.transform.localPosition=Vector3.up*.01f;ash.GetComponent<Renderer>().sharedMaterial=charcoal;
   var stoneSource=before.First(t=>t.name.StartsWith("Fire Ring Stone"));
   for(int i=0;i<10;i++){float a=i*Mathf.PI/5;var rock=UnityEngine.Object.Instantiate(stoneSource.gameObject);Undo.RegisterCreatedObjectUndo(rock,"Fire ring stone");rock.name="Fire Ring Rock "+i;rock.SetActive(true);rock.transform.SetParent(fire,false);rock.transform.localRotation=Quaternion.Euler(0,i*37,0);rock.transform.localScale=Vector3.one;FitHeight(rock,.25f);var local=new Vector3(Mathf.Cos(a)*.74f,0,Mathf.Sin(a)*.74f);local.y=(Ground(fire.TransformPoint(local))-fire.position.y)/u;SetBottom(rock,local,fire);AddMeshColliders(rock);}
   for(int i=0;i<3;i++)Rod("Charred Firewood "+i,fire,new Vector3(-.4f,.13f,-.25f+i*.22f),new Vector3(.4f,.17f,-.08f+i*.12f),.12f,charcoal);
   var bench=GroundGroup("Camp Bench",new Vector2(1.75f,-4.35f));Box("Bench Seat",bench,new Vector3(0,.46f,0),new Vector3(2.15f,.12f,.48f),wood);for(int i=-1;i<=1;i+=2)Box("Bench Support "+i,bench,new Vector3(i*.76f,.21f,0),new Vector3(.22f,.42f,.45f),wood);
   var stool=GroundGroup("Field Stool",new Vector2(-3.05f,-1.7f));Box("Stool Seat",stool,new Vector3(0,.44f,0),new Vector3(.54f,.1f,.52f),fabric);for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)Rod("Stool Leg "+x+" "+z,stool,new Vector3(x*.2f,0,z*.18f),new Vector3(x*.2f,.4f,z*.18f),.055f,metal);
   var woodpile=GroundGroup("Spare Firewood",new Vector2(3.5f,-3.7f));for(int i=0;i<4;i++)Rod("Stored Log "+i,woodpile,new Vector3(-.45f,.13f+(i/2)*.2f,-.18f+(i%2)*.3f),new Vector3(.45f,.13f+(i/2)*.2f,-.18f+(i%2)*.3f),.22f,wood);
   Undo.RecordObject(moment.transform,"Move camp radio audio");moment.transform.position=radio.TransformPoint(new Vector3(0,.17f,0));Undo.RecordObject(moment,"Preserve camp radio audio");if(moment.sound==null)moment.sound=moment.GetComponent<AudioSource>();EditorUtility.SetDirty(moment);
   Physics.SyncTransforms();Verify();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());Undo.CollapseUndoOperations(undo);status="Camp rebuilt and saved.\n"+status;
  }catch{Undo.RevertAllDownToGroup(undo);throw;}
 }
 static void FitHeight(GameObject go,float height){var rs=go.GetComponentsInChildren<Renderer>();if(rs.Length==0)return;var b=rs[0].bounds;foreach(var r in rs.Skip(1))b.Encapsulate(r.bounds);go.transform.localScale*=height*Unit/b.size.y;}
 static void SetBottom(GameObject go,Vector3 local,Transform parent){go.transform.localPosition=local;var rs=go.GetComponentsInChildren<Renderer>();float bottom=rs.Min(r=>r.bounds.min.y);go.transform.position+=Vector3.up*(parent.TransformPoint(local).y-bottom);}
 static void AddMeshColliders(GameObject go){foreach(var mf in go.GetComponentsInChildren<MeshFilter>()){if(mf.sharedMesh==null||mf.GetComponent<Collider>()!=null)continue;var mc=mf.gameObject.AddComponent<MeshCollider>();mc.sharedMesh=mf.sharedMesh;mc.convex=true;}}
 void Verify(){
  var root=Improved;if(root==null)throw new Exception("Build the camp first.");Physics.SyncTransforms();var player=Player.GetComponent<CapsuleCollider>();float h=player.height*Player.transform.lossyScale.y;float radius=player.radius*Mathf.Max(Player.transform.lossyScale.x,Player.transform.lossyScale.z);float u=root.lossyScale.x;var tent=root.Find("Expedition Tent");
  if(1.45f*u<radius*2+.15f||2.09f*u<h+.06f)throw new Exception("Tent entrance too small for player.");
  var cols=root.GetComponentsInChildren<Collider>();if(cols.Any(c=>!c.enabled||c.isTrigger))throw new Exception("Camp solid colliders must be enabled, non-trigger.");
  var moment=Camp.GetComponentInChildren<VARouteDiscoveries.TrailMoment>();if(moment==null||moment.momentId!="camp-radio"||moment.sound==null||moment.sound.clip==null)throw new Exception("Camp radio event/audio was not preserved.");
  var checks=new List<object>();
  // Use a separate physics scene with exact copies of the camp colliders and the player's actual capsule.
  var test=default(Scene);var physics=default(PhysicsScene);
  try{
   Rigidbody rb=null;
   if(Application.isPlaying){test=SceneManager.CreateScene("CampCollisionVerification",new CreateSceneParameters(LocalPhysicsMode.Physics3D));physics=test.GetPhysicsScene();
   foreach(var c in cols){var go=new GameObject(c.name);SceneManager.MoveGameObjectToScene(go,test);go.transform.SetPositionAndRotation(c.transform.position,c.transform.rotation);go.transform.localScale=c.transform.lossyScale;ComponentUtilityCopy(c,go);}
   var actor=new GameObject("Player-size collision probe");SceneManager.MoveGameObjectToScene(actor,test);var cap=actor.AddComponent<CapsuleCollider>();cap.height=h;cap.radius=radius;rb=actor.AddComponent<Rigidbody>();rb.useGravity=false;rb.constraints=RigidbodyConstraints.FreezeRotation;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;}
   Action<string,Vector3,Vector3,bool> check=(name,start,end,blocked)=>{Vector3 direction=(end-start).normalized;float length=Vector3.Distance(start,end);float moved=length;if(Application.isPlaying){rb.position=start;rb.rotation=Quaternion.identity;rb.linearVelocity=Vector3.zero;physics.Simulate(.02f);for(int i=0;i<80;i++){rb.linearVelocity=direction*(length/.8f);physics.Simulate(.01f);}moved=Vector3.Dot(rb.position-start,direction);}else{float segment=h*.5f-radius;var hits=Physics.CapsuleCastAll(start+Vector3.up*segment,start-Vector3.up*segment,radius,direction,length,~0,QueryTriggerInteraction.Ignore).Where(x=>x.collider.transform.IsChildOf(root)).OrderBy(x=>x.distance).ToArray();if(hits.Length>0)moved=hits[0].distance;}bool pass=blocked?moved<length*.8f:moved>length*.9f;checks.Add(new{name,passed=pass,blocked,expectedTravel=length,actualTravel=moved});if(!pass){Write("failed-checks.json",checks);throw new Exception("Collision check failed: "+name+" ("+moved+" / "+length+")");}};
   float mid=.075f*u+h*.5f;
   check("Tent entrance is walkable",tent.TransformPoint(new Vector3(0,0,-2.85f))+Vector3.up*mid,tent.TransformPoint(new Vector3(0,0,-.7f))+Vector3.up*mid,false);
   check("Left tent wall blocks",tent.TransformPoint(new Vector3(-2.8f,0,0))+Vector3.up*mid,tent.TransformPoint(new Vector3(0,0,0))+Vector3.up*mid,true);
   check("Right tent wall blocks",tent.TransformPoint(new Vector3(2.8f,0,0))+Vector3.up*mid,tent.TransformPoint(new Vector3(0,0,0))+Vector3.up*mid,true);
   check("Rear tent wall blocks",tent.TransformPoint(new Vector3(0,0,3.5f))+Vector3.up*mid,tent.TransformPoint(new Vector3(0,0,1))+Vector3.up*mid,true);
   foreach(string n in new[]{"Supply Crates","Survey Table","Camp Bench","Field Stool"}){var t=root.Find(n);check(n+" blocks",t.TransformPoint(new Vector3(0,0,-1.5f))+Vector3.up*(h*.5f+.015f),t.TransformPoint(new Vector3(0,0,.6f))+Vector3.up*(h*.5f+.015f),true);}
  }finally{if(test.IsValid())SceneManager.UnloadSceneAsync(test);}
  Write(Application.isPlaying?"play-verification.json":"verification.json",new{scene=SceneManager.GetActiveScene().path,playerHeight=h,playerDiameter=radius*2,campUnit=u,tentHeight=2.7f*u,doorWidth=1.45f*u,doorHeight=2.09f*u,tableHeight=.87f*u,benchHeight=.52f*u,solidColliders=cols.Length,radioPreserved=moment.momentId,radioClip=moment.sound.clip.name,checks});status="Verified "+checks.Count+" physics checks.\nPlayer height: "+h.ToString("F3")+"; tent height: "+(2.7f*u).ToString("F3")+".\nRadio event preserved; "+cols.Length+" solid colliders.";
 }
 static void ComponentUtilityCopy(Collider source,GameObject target){UnityEditorInternal.ComponentUtility.CopyComponent(source);UnityEditorInternal.ComponentUtility.PasteComponentAsNew(target);}
 void Preview(){var root=Improved!=null?Improved:Camp;float u=Improved!=null?Improved.lossyScale.x:.7f;var go=new GameObject("Temporary camp preview camera",typeof(Camera));var camera=go.GetComponent<Camera>();camera.fieldOfView=60;camera.nearClipPlane=.03f;camera.farClipPlane=180;camera.clearFlags=CameraClearFlags.Skybox;var rt=new RenderTexture(1280,800,24);var old=RenderTexture.active;try{var target=Camp.position+Vector3.up*u;go.transform.position=Camp.TransformPoint(new Vector3(7*u,7*u,-10*u));go.transform.LookAt(target);camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;var image=new Texture2D(1280,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,"camp-overview.png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);if(Improved!=null){go.transform.position=Camp.TransformPoint(new Vector3(0,1.65f*u,-5.8f*u));go.transform.LookAt(Improved.Find("Expedition Tent").position+Vector3.up*.7f*u);camera.Render();RenderTexture.active=rt;image=new Texture2D(1280,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,"camp-player-view.png"),image.EncodeToPNG());UnityEngine.Object.DestroyImmediate(image);}}finally{RenderTexture.active=old;camera.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);}Selection.activeGameObject=Camp.gameObject;status+="\nPreview images saved.";}
 void Visit(){var p=Player;var point=Camp.TransformPoint(new Vector3(0,0,-5.8f*Unit));point.y=Ground(point)+p.GetComponent<CapsuleCollider>().bounds.extents.y+.04f;p.RestoreNetworkPose(point,Camp.eulerAngles.y,0);p.GetComponent<VAHealth.PlayerHealth>().ResetFallTracking();Physics.SyncTransforms();Write("play-visit.json",new{position=V(p.transform.position),camp=V(Camp.position),height=p.GetComponent<CapsuleCollider>().bounds.size.y});status="Player moved to camp for Play Mode inspection. Exit Play Mode restores player position.";}
}}
#endif
