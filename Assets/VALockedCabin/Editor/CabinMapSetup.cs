#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using VAHotbar;
using VAInventoryDragDrop;
using VAHealth;

namespace VALockedCabin.Editor
{
    /// <summary>One-time scene installation for the inspected mountain map; source prefabs stay intact.</summary>
    public static class CabinMapSetup
    {
        public const string Folder = "Assets/VALockedCabin/MapAssets";
        const string BookPath = "Assets/E_Assets/BookPS1/Prefabs/Book_Open_PS1.prefab";
        const string TablePath = "Assets/E_Assets/WoodenTablePS1/Prefabs/Wooden_Table_PS1.prefab";

        [MenuItem("Tools/VA/Locked Cabin/4 - Install In Mountain Map")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            if (UnityEngine.Object.FindObjectsByType<CabinSharedState>(FindObjectsInactive.Include).Any(s=>s.puzzleId=="mountain-cabin-01"))
                throw new InvalidOperationException("The mountain cabin is already installed. Nothing changed.");
            var player=UnityEngine.Object.FindObjectsByType<mvmt>(FindObjectsInactive.Exclude).Single();
            var cabin=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t=>t.name=="Schneehaus" && t.position.z < -10000).OrderBy(t=>Vector3.Distance(t.position,player.transform.position)).First();
            var hotbar=UnityEngine.Object.FindObjectsByType<HotbarController>(FindObjectsInactive.Include).Single(h=>h.playerRoot==player.transform);
            var pack=UnityEngine.Object.FindObjectsByType<BackpackDragDrop>(FindObjectsInactive.Include).Single(p=>p.hotbar==hotbar);
            var health=player.GetComponent<PlayerHealth>();
            if(health==null || AssetDatabase.LoadAssetAtPath<GameObject>(BookPath)==null || AssetDatabase.LoadAssetAtPath<GameObject>(TablePath)==null)
                throw new InvalidOperationException("Required player/book/table assets are missing.");
            var shell=cabin.GetComponentsInChildren<MeshFilter>().Single(m=>m.name.StartsWith("01"));
            if(shell.sharedMesh.subMeshCount!=1) throw new InvalidOperationException("Cabin geometry changed; inspect before installing.");
            if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/VALockedCabin","MapAssets");
            int group=Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Install mountain cabin puzzle");
            try
            {
                InstallDoor(cabin,shell);
                CabinSetup.Connect(player,hotbar,pack,health);
                InstallBook(player.transform);
                AddInterior(cabin);
                EditorSceneManager.MarkSceneDirty(cabin.gameObject.scene);
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(group);
                Selection.activeGameObject=cabin.gameObject;
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }

        static void InstallDoor(Transform cabin,MeshFilter shell)
        {
            Mesh original=shell.sharedMesh; var verts=original.vertices; var all=original.triangles;
            var kept=new List<int>(); var leaf=new List<int>(); int baseCount=0,recessCount=0;
            for(int i=0;i<all.Length;i+=3)
            {
                var a=verts[all[i]];var b=verts[all[i+1]];var c=verts[all[i+2]];
                Func<Vector3,bool> isBase=v=>Mathf.Abs(Mathf.Abs(v.x)-4.0128f)<.002f &&
                    (Mathf.Abs(v.y)<.002f||Mathf.Abs(v.y-2.106f)<.002f) && Mathf.Abs(Mathf.Abs(v.z)-3.3376f)<.002f;
                Func<Vector3,bool> isRecess=v=>Mathf.Abs(Mathf.Abs(v.x)-.6555f)<.0005f &&
                    (Mathf.Abs(v.y-.0135f)<.0005f||Mathf.Abs(v.y-1.8045f)<.0005f) &&
                    (Mathf.Abs(v.z-3.2984f)<.0005f||Mathf.Abs(v.z-3.4664f)<.0005f);
                Func<Vector3,bool> isLeaf=v=>Mathf.Abs(v.x)<=.662f&&v.y>=.070f&&v.y<=1.712f&&v.z>=3.426f&&v.z<=3.742f;
                if(isBase(a)&&isBase(b)&&isBase(c)) {baseCount++;continue;}
                if(isRecess(a)&&isRecess(b)&&isRecess(c)) {recessCount++;continue;}
                var list=isLeaf(a)&&isLeaf(b)&&isLeaf(c)?leaf:kept;
                list.Add(all[i]);list.Add(all[i+1]);list.Add(all[i+2]);
            }
            if(baseCount!=12 || recessCount!=12 || leaf.Count/3!=168)
                throw new InvalidOperationException($"Cabin topology unexpected: base {baseCount}, recess {recessCount}, leaf {leaf.Count/3}. No scene edit applied.");
            var shellCopy=UnityEngine.Object.Instantiate(original);shellCopy.name="Cabin exterior without fixed door";shellCopy.triangles=kept.ToArray();shellCopy.RecalculateBounds();
            SaveNew(shellCopy,"CabinExterior.asset");
            Undo.RecordObject(shell,"Open cabin entrance");shell.sharedMesh=shellCopy;
            var collider=shell.GetComponent<MeshCollider>();Undo.RecordObject(collider,"Open cabin collision");collider.sharedMesh=shellCopy;
            PrefabUtility.RecordPrefabInstancePropertyModifications(shell);PrefabUtility.RecordPrefabInstancePropertyModifications(collider);

            var root=New("VA Cabin Puzzle",cabin);var state=root.AddComponent<CabinSharedState>();state.puzzleId="mountain-cabin-01";
            var view=root.AddComponent<CabinDoorView>();view.state=state;view.openEulerOffset=new Vector3(0,105,0);view.duration=1.2f;
            var hinge=New("DoorHinge",root.transform).transform;hinge.localPosition=new Vector3(-.65208f,0,3.5056f);
            var body=hinge.gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;view.hinge=hinge;
            Mesh doorMesh=Compact(original,leaf,hinge.localPosition);doorMesh.name="Original cabin door and hardware";SaveNew(doorMesh,"CabinDoorLeaf.asset");
            var door=New("Original Timber Door",hinge);door.AddComponent<MeshFilter>().sharedMesh=doorMesh;
            door.AddComponent<MeshRenderer>().sharedMaterial=shell.GetComponent<Renderer>().sharedMaterial;
            var box=door.AddComponent<BoxCollider>();box.center=new Vector3(.65208f,.891f,0);box.size=new Vector3(1.30416f,1.638f,.1568f);
            var interact=door.AddComponent<CabinInteractable>();interact.state=state;
            var audio=root.AddComponent<AudioSource>();audio.playOnAwake=false;audio.spatialBlend=1;audio.maxDistance=15;
            view.unlockAudio=audio;view.unlockClip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/VALockedCabin/Audio/LockOpen.wav");
            var lockGO=Primitive("Four Digit Field Lock",hinge,new Vector3(1.00f,1.05f,.26f),new Vector3(.24f,.27f,.10f),Plain("Lock iron",new Color(.16f,.18f,.21f)));
            var lockInteraction=lockGO.AddComponent<CabinInteractable>();lockInteraction.state=state;

            // Six thin closed boxes provide both inward and outward faces. Original window/trim meshes remain.
            Material stone=shell.GetComponent<Renderer>().sharedMaterial;
            var room=New("Hollow Ground Floor",root.transform).transform;
            StoneBox("West wall",room,new Vector3(-3.9028f,1.053f,0),new Vector3(.22f,2.106f,6.6752f),stone);
            StoneBox("East wall",room,new Vector3(3.9028f,1.053f,0),new Vector3(.22f,2.106f,6.6752f),stone);
            StoneBox("Rear wall",room,new Vector3(0,1.053f,-3.2276f),new Vector3(7.5856f,2.106f,.22f),stone);
            StoneBox("Front left",room,new Vector3(-2.3164f,1.053f,3.2276f),new Vector3(3.3928f,2.106f,.22f),stone);
            StoneBox("Front right",room,new Vector3(2.3164f,1.053f,3.2276f),new Vector3(3.3928f,2.106f,.22f),stone);
            StoneBox("Door header",room,new Vector3(0,1.935f,3.2276f),new Vector3(1.24f,.342f,.22f),stone);
            StoneBox("Floor",room,new Vector3(0,.006f,0),new Vector3(7.5856f,.06f,6.4552f),stone);
            // Entry slopes bridge the original stone threshold without altering the movement controller.
            Ramp("Outer threshold slope",room,3.84f,4.5f,.153f,-.025f,stone);
            Ramp("Inner threshold slope",room,2.65f,3.42f,.036f,.153f,stone);
        }

        static void InstallBook(Transform player)
        {
            var station=New("Ranger Journal - Crash Site",null).transform;
            Vector3 location=player.position+new Vector3(-4,0,3);
            location.y=GroundY(location,player.position.y);
            station.position=location;station.rotation=Quaternion.Euler(0,25,0);
            var table=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TablePath));
            Undo.RegisterCreatedObjectUndo(table,"Add journal table");table.name="Imported Wooden Table";table.transform.SetParent(station,false);table.transform.localScale=Vector3.one*.5f;
            var book=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BookPath));
            Undo.RegisterCreatedObjectUndo(book,"Place imported book");book.name="Ranger's Open Book - 4173";book.transform.SetParent(station,false);
            const float scale=1f;book.transform.localScale=Vector3.one*scale;
            book.transform.localPosition=new Vector3(0,.435f+.0712f*scale,-.13f);book.transform.localRotation=Quaternion.Euler(90,0,0);
            Page(book.transform,-1,"CABIN LOG","FIRST PAIR","41","KEEP THIS\nBOOK DRY");
            Page(book.transform,1,"FIELD LOCK","SECOND PAIR","73","READ LEFT\nTHEN RIGHT");
            var point=New("Read View Point",book.transform).transform;point.localPosition=new Vector3(0,.13f,-.64f);point.localRotation=Quaternion.identity;
            var bookView=book.AddComponent<CabinBookView>();bookView.readViewPoint=point;bookView.fieldOfView=38;
            var clue=book.AddComponent<CabinInteractable>();clue.kind=CabinInteractable.InteractionKind.Clue;clue.book=bookView;
            clue.title="RANGER'S CABIN LOG";clue.prompt="[ F ] READ THE RANGER'S BOOK";clue.clueText="";
            PrefabUtility.RecordPrefabInstancePropertyModifications(book.transform);
        }

        static void Page(Transform book,int side,string title,string subtitle,string digits,string note)
        {
            string pageName=side<0?"Left Journal Page":"Right Journal Page";
            var texture=new Texture2D(160,218,TextureFormat.RGBA32,false){name=pageName,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[160*218];var random=new System.Random(4173+side);
            for(int i=0;i<pixels.Length;i++){int n=random.Next(-5,6);pixels[i]=new Color32((byte)(202+n),(byte)(186+n),(byte)(141+n),255);}
            texture.SetPixels32(pixels);
            Print(texture,title,82,2);Print(texture,subtitle,51,2);Print(texture,digits,9,5);Print(texture,note,-55,2);Print(texture,side<0?"- 12 -":"- 13 -",-94,1);
            texture.Apply();SaveNew(texture,pageName+".asset");
            var material=new Material(Shader.Find("Universal Render Pipeline/Unlit")){name=pageName};material.mainTexture=texture;material.color=Color.white;SaveNew(material,pageName+".mat");
            // Printing follows the curved existing paper surface. Only broad geometry reaches
            // the GPU; the pixel lettering stays stable even at this map's 18km coordinates.
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
            const int columns=16;
            for(int row=0;row<2;row++)for(int col=0;col<=columns;col++)
            {
                float x=side<0?Mathf.Lerp(-.180f,-.018f,col/(float)columns):Mathf.Lerp(.018f,.180f,col/(float)columns);
                float t=(Mathf.Abs(x)-.004f)/.189f;
                vertices.Add(new Vector3(x,row==0?.021f:.239f,.042f*t-.009f*Mathf.Sin(Mathf.PI*t)-.0015f));
                uv.Add(new Vector2(col/(float)columns,row));
            }
            for(int col=0;col<columns;col++){int a=col,b=col+1,c=col+columns+1,d=c+1;indices.AddRange(new[]{a,c,b,b,c,d});}
            var mesh=new Mesh{name=pageName};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();SaveNew(mesh,pageName+" Mesh.asset");
            var page=New(side<0?"Ink on Left Page - 41":"Ink on Right Page - 73",book);page.AddComponent<MeshFilter>().sharedMesh=mesh;page.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        static void Print(Texture2D texture,string text,int centreY,int unit)
        {
            string[] lines=text.Split('\n');int total=lines.Length*7*unit+(lines.Length-1)*3*unit;
            int top=109+centreY+total/2;
            for(int row=0;row<lines.Length;row++)
            {
                int left=(160-(lines[row].Length*6-1)*unit)/2;
                for(int letter=0;letter<lines[row].Length;letter++)for(int gy=0;gy<7;gy++)for(int gx=0;gx<5;gx++)
                {
                    if(!CabinPixelText.GlyphPixel(lines[row][letter],gx,gy))continue;
                    for(int dy=0;dy<unit;dy++)for(int dx=0;dx<unit;dx++)
                    {
                        int x=left+(letter*6+gx)*unit+dx,y=top-row*10*unit-gy*unit-dy-1;
                        if(x>=0&&x<160&&y>=0&&y<218)texture.SetPixel(x,y,new Color32(48,31,19,255));
                    }
                }
            }
        }
        public static void FinishPrintedPages()
        {
            var book=UnityEngine.Object.FindAnyObjectByType<CabinBookView>();
            foreach(var canvas in book.GetComponentsInChildren<Canvas>())Undo.DestroyObjectImmediate(canvas.gameObject);
            Page(book.transform,-1,"CABIN LOG","FIRST PAIR","41","KEEP THIS\nBOOK DRY");
            Page(book.transform,1,"FIELD LOCK","SECOND PAIR","73","READ LEFT\nTHEN RIGHT");
            EditorSceneManager.MarkSceneDirty(book.gameObject.scene);AssetDatabase.SaveAssets();
        }
        static void AddInterior(Transform cabin)
        {
            var table=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TablePath));
            Undo.RegisterCreatedObjectUndo(table,"Furnish cabin");table.name="Cabin Supply Table";table.transform.SetParent(cabin,false);table.transform.localPosition=new Vector3(1.9f,.036f,.3f);
            var lanternPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/E_Assets/RustyLanternPS1/Prefabs/Rusty_Lantern_PS1.prefab");
            if(lanternPrefab!=null)
            {
                var lantern=(GameObject)PrefabUtility.InstantiatePrefab(lanternPrefab);Undo.RegisterCreatedObjectUndo(lantern,"Place cabin lantern");
                lantern.name="Cabin Lantern";lantern.transform.SetParent(table.transform,false);lantern.transform.localPosition=new Vector3(0,.88f,0);
            }
            var lamp=New("Warm cabin interior",cabin);lamp.transform.localPosition=new Vector3(0,1.65f,0);
            var light=lamp.AddComponent<Light>();light.type=LightType.Point;light.color=new Color(1,.68f,.32f);light.intensity=2;light.range=7;light.shadows=LightShadows.None;
        }
        static float GroundY(Vector3 position,float fallback)
        {
            var hits=Physics.RaycastAll(position+Vector3.up*30,Vector3.down,80,~0,QueryTriggerInteraction.Ignore);
            foreach(var hit in hits.OrderBy(h=>h.distance)) if(hit.collider is TerrainCollider) return hit.point.y+.01f;
            return hits.Length>0?hits.OrderBy(h=>h.distance).First().point.y+.01f:fallback-.44f;
        }
        static GameObject New(string name,Transform parent)
        {
            var go=new GameObject(name);Undo.RegisterCreatedObjectUndo(go,"Install cabin puzzle");go.transform.SetParent(parent,false);return go;
        }
        static GameObject Primitive(string name,Transform parent,Vector3 pos,Vector3 scale,Material mat)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);Undo.RegisterCreatedObjectUndo(go,"Install cabin puzzle");go.name=name;go.transform.SetParent(parent,false);
            go.transform.localPosition=pos;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;return go;
        }
        static Material Plain(string name,Color color)
        {
            string path=Folder+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(mat!=null)return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));mat.color=color;AssetDatabase.CreateAsset(mat,path);return mat;
        }
        static void StoneBox(string name,Transform parent,Vector3 position,Vector3 size,Material material)
        {
            var go=Primitive(name,parent,position,size,material);Mesh mesh=UnityEngine.Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            mesh.name=name;var uv=mesh.uv;for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(.005f+uv[i].x*.49f,.255f+uv[i].y*.24f);
            mesh.uv=uv;mesh.colors=Enumerable.Repeat(Color.white,mesh.vertexCount).ToArray();SaveNew(mesh,name+".asset");go.GetComponent<MeshFilter>().sharedMesh=mesh;
        }
        static void Ramp(string name,Transform parent,float z0,float z1,float y0,float y1,Material material)
        {
            var go=New(name,parent);var mesh=new Mesh{name=name};
            mesh.vertices=new[]{new Vector3(-.61f,y0,z0),new Vector3(.61f,y0,z0),new Vector3(-.61f,y1,z1),new Vector3(.61f,y1,z1)};
            mesh.triangles=new[]{0,2,1,1,2,3};mesh.uv=new[]{new Vector2(.02f,.28f),new Vector2(.48f,.28f),new Vector2(.02f,.48f),new Vector2(.48f,.48f)};
            mesh.colors=Enumerable.Repeat(Color.white,4).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();SaveNew(mesh,name+".asset");
            go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=material;go.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
        static Mesh Compact(Mesh original,List<int> indices,Vector3 offset)
        {
            var map=new Dictionary<int,int>();var verts=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var colors=new List<Color>();var tri=new List<int>();
            var v=original.vertices;var n=original.normals;var u=original.uv;var c=original.colors;
            foreach(int old in indices)
            {
                if(!map.TryGetValue(old,out int id)) {id=verts.Count;map[old]=id;verts.Add(v[old]-offset);normals.Add(n[old]);uv.Add(u[old]);colors.Add(c.Length>old?c[old]:Color.white);}
                tri.Add(id);
            }
            var mesh=new Mesh();mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(tri,0);mesh.RecalculateBounds();return mesh;
        }
        static void SaveNew(UnityEngine.Object asset,string file)
        {
            string path=Folder+"/"+file;
            if(AssetDatabase.LoadMainAssetAtPath(path)!=null) throw new InvalidOperationException("Map asset already exists: "+path+". No overwrite permitted.");
            AssetDatabase.CreateAsset(asset,path);
        }
    }
}
#endif
