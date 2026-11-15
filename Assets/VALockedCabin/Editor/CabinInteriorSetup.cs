#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VAHotbar;

namespace VALockedCabin.Editor
{
    /// <summary>Furnishes the installed cabin without replacing its gameplay components.</summary>
    public static class CabinInteriorSetup
    {
        public const string Folder = "Assets/VALockedCabin/InteriorAssets";
        static readonly Dictionary<string, Mesh> boxes = new Dictionary<string, Mesh>();
        static Mesh quad;

        [MenuItem("Tools/VA/Locked Cabin/6 - Furnish Ranger Room")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before decorating.");
            var state = UnityEngine.Object.FindObjectsByType<CabinSharedState>(FindObjectsInactive.Include).Single(s=>s.puzzleId=="mountain-cabin-01");
            var cabin = state.transform.parent;
            if (cabin.Find("PSX Ranger Room") != null) throw new InvalidOperationException("The ranger room is already furnished.");
            CabinInteriorArt.Initialize(Folder);
            Undo.IncrementCurrentGroup(); int group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Furnish PSX ranger room");
            try
            {
                var room = New("PSX Ranger Room",cabin);
                Structure(room);
                var furniture = New("Furniture",room);
                CabinInteriorProps.BuildCot(furniture,"Pine Cot - Forest Blanket",new Vector3(-2.95f,.044f,-1.65f),0,false);
                CabinInteriorProps.BuildCot(furniture,"Pine Cot - Faded Red Blanket",new Vector3(-2.95f,.044f,.55f),0,true);
                CabinInteriorProps.BuildStove(furniture,new Vector3(2.9f,.044f,-2.4f),0);
                CabinInteriorProps.BuildShelf(furniture,new Vector3(0,.044f,-2.76f),0);
                CabinInteriorProps.BuildChair(furniture,new Vector3(2.65f,.044f,.3f),-90);
                CabinInteriorProps.BuildChair(furniture,new Vector3(1.9f,.044f,-.65f),0);
                CabinInteriorProps.BuildCrate(furniture,new Vector3(1.55f,.044f,-2.75f),-5);
                CabinInteriorProps.BuildCrate(furniture,new Vector3(3.22f,.044f,2.15f),0);
                Dress(room,cabin);
                Lighting(room,cabin);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(cabin.gameObject.scene);
                PrefabUtility.SaveAsPrefabAsset(room.gameObject,Folder+"/PSX_Ranger_Room.prefab");
                Undo.CollapseUndoOperations(group); Selection.activeGameObject=room.gameObject;
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }

        static void Structure(Transform room)
        {
            var root=New("Timber Floor And Wall Lining",room);
            // The existing room collision remains authoritative. Thin finish layers sit above it.
            for(int i=0;i<20;i++)
                Box("Weathered floorboard "+(i+1),root,new Vector3(-3.61f+i*.38f,.040f,0),new Vector3(.373f,.008f,6.20f),"pineplanks");
            LinedWall(root,"West",new Vector3(-3.77f,0,0),new Vector3(.025f,1,6.20f));
            LinedWall(root,"East",new Vector3(3.77f,0,0),new Vector3(.025f,1,6.20f));
            LinedWall(root,"Rear",new Vector3(0,0,-3.095f),new Vector3(7.54f,1,.025f));
            LinedWall(root,"Front left",new Vector3(-2.195f,0,3.095f),new Vector3(3.15f,1,.025f));
            LinedWall(root,"Front right",new Vector3(2.195f,0,3.095f),new Vector3(3.15f,1,.025f));
            Box("Door lintel facing",root,new Vector3(0,1.935f,3.09f),new Vector3(1.24f,.30f,.045f),"wood");
            Box("Timber ceiling",root,new Vector3(0,2.075f,0),new Vector3(7.54f,.025f,6.20f),"pineplanks");
            var beams=New("Exposed Beams",room);
            foreach(float z in new[]{-2.95f,-1.0f,1.0f,2.95f})
                Box("Cross beam",beams,new Vector3(0,1.975f,z),new Vector3(7.53f,.16f,.18f),"wood");
            foreach(float x in new[]{-3.66f,3.66f})foreach(float z in new[]{-2.97f,2.97f})
                Box("Corner post",beams,new Vector3(x,1.02f,z),new Vector3(.16f,1.95f,.16f),"wood");
            var rug=New("Woven Alpine Rug",room);rug.localPosition=new Vector3(-.1f,.049f,-.25f);rug.localRotation=Quaternion.Euler(90,0,0);
            Panel("Wool and stitched border",rug,new Vector3(0,0,0),new Vector2(2.25f,2.7f),"rugwool");
            // Loose fringe is low, non-colliding visual detail.
            for(int i=0;i<20;i++)foreach(int edge in new[]{-1,1})
                Box("Rug fringe",room,new Vector3(-1.12f+i*.108f,.050f,-.25f+edge*1.38f),new Vector3(.045f,.003f,.07f),"creamcloth");
        }

        static void LinedWall(Transform root,string name,Vector3 origin,Vector3 size)
        {
            Box(name+" pine wainscot",root,origin+new Vector3(0,.39f,0),new Vector3(size.x,.69f,size.z),"pineplanks");
            Box(name+" aged plaster",root,origin+new Vector3(0,1.397f,0),new Vector3(size.x,1.325f,size.z),"wallplaster");
            Box(name+" chair rail",root,origin+new Vector3(0,.74f,0),new Vector3(size.x+.018f,.055f,size.z+.018f),"wood");
            Box(name+" skirting",root,origin+new Vector3(0,.10f,0),new Vector3(size.x+.02f,.095f,size.z+.02f),"wood");
        }

        static void Dress(Transform room,Transform cabin)
        {
            var details=New("Ranger Belongings",room);
            var map=New("Framed Mountain Route Map",details);map.localPosition=new Vector3(0,1.63f,-3.058f);map.localRotation=Quaternion.Euler(0,180,0);
            Frame(map,1.6f,.60f,"map");
            var poster=New("Ranger Station Notice",details);poster.localPosition=new Vector3(3.735f,1.33f,.55f);poster.localRotation=Quaternion.Euler(0,90,0);
            Frame(poster,.62f,.82f,"poster");
            Window(details,new Vector3(-3.735f,1.35f,-1.6f),-90);
            Window(details,new Vector3(3.735f,1.32f,1.85f),90);

            // Keep the existing collectible lantern on its original supply table.
            CabinInteriorProps.BuildMug(details,new Vector3(1.65f,.48f,.38f),20);
            FinishLanternTable(cabin);
            CeilingLamp(details);
            var bookPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/E_Assets/BookPS1/Prefabs/Book_Closed_PS1.prefab");
            if(bookPrefab!=null)
            {
                var book=(GameObject)PrefabUtility.InstantiatePrefab(bookPrefab);Undo.RegisterCreatedObjectUndo(book,"Add closed field manual");book.name="Closed Field Manual - Decoration";book.transform.SetParent(details,false);
                book.transform.localPosition=new Vector3(2.08f,.49f,.24f);book.transform.localRotation=Quaternion.Euler(90,15,0);book.transform.localScale=Vector3.one*.55f;
                foreach(var collider in book.GetComponentsInChildren<Collider>())Undo.DestroyObjectImmediate(collider);
            }
            // Peg rail and winter boots occupy the front-left corner, outside the door arc.
            var pegs=New("Winter Gear Rack",details);pegs.localPosition=new Vector3(-2.95f,1.1f,3.06f);
            Box("Peg rail",pegs,Vector3.zero,new Vector3(.95f,.13f,.08f),"wood");
            for(int i=0;i<3;i++) Box("Iron coat peg",pegs,new Vector3(-.3f+i*.3f,0,-.10f),new Vector3(.035f,.035f,.18f),"iron");
            Box("Hanging wool scarf",pegs,new Vector3(-.30f,-.24f,-.105f),new Vector3(.14f,.43f,.025f),"blanket_red");
            Box("Hanging leather satchel",pegs,new Vector3(.29f,-.25f,-.105f),new Vector3(.30f,.29f,.12f),"leather");
            Box("Satchel strap",pegs,new Vector3(.29f,-.08f,-.13f),new Vector3(.035f,.20f,.02f),"wood");
            for(int i=0;i<2;i++)
            {
                var boot=New("Snow boot "+(i+1),details);boot.localPosition=new Vector3(-3.17f+i*.25f,.044f,2.73f);boot.localRotation=Quaternion.Euler(0,10-i*16,0);
                Box("Boot sole",boot,new Vector3(0,.025f,-.04f),new Vector3(.17f,.05f,.31f),"iron");
                Box("Leather toe",boot,new Vector3(0,.084f,-.08f),new Vector3(.16f,.11f,.22f),"leather");
                Box("Boot shaft",boot,new Vector3(0,.18f,.055f),new Vector3(.14f,.26f,.13f),"leather");
                Box("Wool collar",boot,new Vector3(0,.315f,.055f),new Vector3(.155f,.035f,.145f),"creamcloth");
            }
            // An inset stone hearth keeps the stove visually grounded.
            Box("Stove hearth",details,new Vector3(2.87f,.056f,-2.35f),new Vector3(1.12f,.024f,1.05f),"iron");
            var logs=New("Split Firewood Stack",details);logs.localPosition=new Vector3(1.97f,.09f,-2.80f);
            for(int row=0;row<3;row++)for(int col=0;col<3-row;col++)
                Box("Split log",logs,new Vector3(col*.16f+row*.075f,row*.13f,0),new Vector3(.145f,.12f,.55f),"wood").localRotation=Quaternion.Euler(0,2*(col-row),5*(col-row));

            AddSupplies(details);
        }

        public static void FinishLanternTable(Transform cabin)
        {
            var table=cabin.Find("Cabin Supply Table");if(table==null)return;
            foreach(var renderer in table.GetComponentsInChildren<Renderer>())
            {
                if(renderer.GetComponentInParent<HotbarPickup>()!=null)continue;
                Undo.RecordObject(renderer,"Match table timber finish");
                renderer.sharedMaterials=Enumerable.Repeat(CabinInteriorArt.Material("wood"),renderer.sharedMaterials.Length).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        public static void CeilingLamp(Transform details)
        {
            if(details.Find("Hanging Ceiling Lantern")!=null)return;
            var source=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/E_Assets/RustyLanternPS1/Prefabs/Rusty_Lantern_PS1.prefab");if(source==null)return;
            var lamp=(GameObject)PrefabUtility.InstantiatePrefab(source);Undo.RegisterCreatedObjectUndo(lamp,"Add hanging cabin lamp");lamp.name="Hanging Ceiling Lantern";lamp.transform.SetParent(details,false);
            lamp.transform.localPosition=new Vector3(.4f,1.67f,.15f);lamp.transform.localScale=Vector3.one*.6f;
            foreach(var collider in lamp.GetComponentsInChildren<Collider>())Undo.DestroyObjectImmediate(collider);
            foreach(var light in lamp.GetComponentsInChildren<Light>()){Undo.RecordObject(light,"Use existing cabin light");light.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(light);}
            Box("Ceiling lamp chain",details,new Vector3(.4f,1.974f,.15f),new Vector3(.018f,.21f,.018f),"iron");
            Box("Ceiling lamp rose",details,new Vector3(.4f,2.058f,.15f),new Vector3(.11f,.025f,.11f),"iron");
        }

        static void Window(Transform root,Vector3 position,float yaw)
        {
            var win=New("Frosted Cabin Window",root);win.localPosition=position;win.localRotation=Quaternion.Euler(0,yaw,0);
            Frame(win,.88f,.65f,"frostedglass");
            Box("Window mullion",win,new Vector3(0,0,-.035f),new Vector3(.045f,.65f,.035f),"wood");
            Box("Window cross rail",win,new Vector3(0,0,-.035f),new Vector3(.88f,.04f,.035f),"wood");
            Box("Window sill",win,new Vector3(0,-.35f,-.075f),new Vector3(1.02f,.065f,.17f),"wood");
        }

        static void Frame(Transform parent,float width,float height,string art)
        {
            Box("Frame back",parent,Vector3.zero,new Vector3(width+.10f,height+.10f,.035f),"wood");
            Panel("Pixel artwork",parent,new Vector3(0,0,-.021f),new Vector2(width,height),art);
            Box("Top frame",parent,new Vector3(0,height*.5f+.023f,-.035f),new Vector3(width+.10f,.045f,.035f),"wood");
            Box("Bottom frame",parent,new Vector3(0,-height*.5f-.023f,-.035f),new Vector3(width+.10f,.045f,.035f),"wood");
            Box("Left frame",parent,new Vector3(-width*.5f-.023f,0,-.035f),new Vector3(.045f,height,.035f),"wood");
            Box("Right frame",parent,new Vector3(width*.5f+.023f,0,-.035f),new Vector3(.045f,height,.035f),"wood");
        }

        static void AddSupplies(Transform parent)
        {
            // These exact existing Item assets are recognised by the current health system.
            var use=UnityEngine.Object.FindAnyObjectByType<VAHealth.HealthConsumables>();
            if(use==null)return;
            Supply(parent,"Water Bottle - Cabin Supply","Assets/E_Assets/WaterBottlePS1/Prefabs/Water_Bottle_PS1.prefab",use.waterBottleItem,new Vector3(-.37f,1.2765f,-2.65f),1.25f);
            Supply(parent,"Protein Bar - Cabin Supply","Assets/E_Assets/ProteinBarPS1/Prefabs/Protein_Bar_PS1.prefab",use.proteinBarItem,new Vector3(.22f,1.294f,-2.59f),1.5f);
        }
        static void Supply(Transform parent,string name,string path,item_behaviour item,Vector3 position,float scale)
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(source==null||item==null)return;
            var go=(GameObject)PrefabUtility.InstantiatePrefab(source);Undo.RegisterCreatedObjectUndo(go,"Add cabin supply");go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=Vector3.one*scale;
            var pickup=go.GetComponent<HotbarPickup>();if(pickup==null)pickup=Undo.AddComponent<HotbarPickup>(go);pickup.item=item;
        }

        static void Lighting(Transform room,Transform cabin)
        {
            var existing=cabin.Find("Warm cabin interior");
            if(existing!=null)
            {
                var light=existing.GetComponent<Light>();Undo.RecordObject(light,"Tune cabin ambient lamp");light.intensity=.80f;light.range=6;light.color=new Color(1,.76f,.49f);
                Undo.RecordObject(existing,"Position cabin light");existing.localPosition=new Vector3(.4f,1.76f,.15f);
            }
            var glow=New("Stove Ember Glow",room);glow.localPosition=new Vector3(2.9f,.40f,-2.02f);
            var lamp=glow.gameObject.AddComponent<Light>();lamp.type=LightType.Point;lamp.color=new Color(1,.30f,.075f);lamp.intensity=.42f;lamp.range=2.4f;lamp.shadows=LightShadows.None;
        }

        static Transform New(string name,Transform parent)
        {
            var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Furnish ranger room");go.transform.SetParent(parent,false);return go.transform;
        }
        static Transform Box(string name,Transform parent,Vector3 position,Vector3 size,string material)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);Undo.RegisterCreatedObjectUndo(go,"Furnish ranger room");go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            string key=size.ToString("F4");
            if(!boxes.TryGetValue(key,out var mesh) || mesh==null)
            {
                mesh=UnityEngine.Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);mesh.name="Tiled box "+key;
                var verts=mesh.vertices;var normals=mesh.normals;var uv=new Vector2[verts.Length];
                for(int i=0;i<verts.Length;i++)
                {
                    Vector3 p=Vector3.Scale(verts[i]+Vector3.one*.5f,size),n=normals[i];
                    uv[i]=Mathf.Abs(n.x)>.5f?new Vector2(p.z,p.y):Mathf.Abs(n.y)>.5f?new Vector2(p.x,p.z):new Vector2(p.x,p.y);
                }
                mesh.uv=uv;AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Folder+"/Room detail mesh.asset"));boxes[key]=mesh;
            }
            go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<Renderer>().sharedMaterial=CabinInteriorArt.Material(material);return go.transform;
        }
        static void Panel(string name,Transform parent,Vector3 position,Vector2 size,string material)
        {
            if(quad==null)
            {
                quad=new Mesh{name="Interior print quad"};quad.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0)};
                quad.triangles=new[]{0,2,1,1,2,3};quad.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};quad.RecalculateNormals();quad.RecalculateBounds();
                AssetDatabase.CreateAsset(quad,AssetDatabase.GenerateUniqueAssetPath(Folder+"/Interior print quad.asset"));
            }
            var obj=New(name,parent);obj.localPosition=position;obj.localScale=new Vector3(size.x,size.y,1);obj.gameObject.AddComponent<MeshFilter>().sharedMesh=quad;obj.gameObject.AddComponent<MeshRenderer>().sharedMaterial=CabinInteriorArt.Material(material);
        }
    }
}
#endif
