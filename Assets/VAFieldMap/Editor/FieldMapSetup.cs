#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using VALockedCabin;
using VAArcticWorld30;
using VARadioSignal;
using VAFieldMap;

namespace VAFieldMap.Editor
{
    public static class FieldMapSetup
    {
        const string Folder="Assets/VAFieldMap";
        [MenuItem("Tools/VA/Field Map/Install or Rebuild Map")]
        public static void InstallOrRebuild()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Stop Play before rebuilding the map.");
            var world=UnityEngine.Object.FindAnyObjectByType<ArcticWorldRoot>();
            var source=UnityEngine.Object.FindObjectsByType<VAGameplayBridge>().FirstOrDefault(b=>b.movement!=null);
            if(world==null || source==null)throw new InvalidOperationException("Open the mountain gameplay scene first.");
            var terrain=world.transform.Find("Terrain - 225 sections").GetComponentsInChildren<MeshFilter>().Where(m=>m.name=="LOD 1").ToArray();
            var bounds=terrain[0].GetComponent<Renderer>().bounds;foreach(var m in terrain)bounds.Encapsulate(m.GetComponent<Renderer>().bounds);
            var rect=new Rect(bounds.min.x,bounds.min.z,bounds.size.x,bounds.size.z);
            var texture=Bake(world,terrain,rect);
            const string imagePath=Folder+"/Art/ValleySurvey.png";
            System.IO.File.WriteAllBytes(imagePath,texture.EncodeToPNG());UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(imagePath,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(imagePath);importer.textureType=TextureImporterType.Default;importer.sRGBTexture=true;importer.mipmapEnabled=false;importer.filterMode=FilterMode.Point;importer.wrapMode=TextureWrapMode.Clamp;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=1024;importer.SaveAndReimport();
            var map=UnityEngine.Object.FindAnyObjectByType<FieldMapController>();
            if(map==null)
            {
                var root=new GameObject("VA Field Map - M to open");Undo.RegisterCreatedObjectUndo(root,"Add field map");
                var bridge=root.AddComponent<VAGameplayBridge>();bridge.movement=source.movement;bridge.hotbar=source.hotbar;bridge.backpack=source.backpack;bridge.health=source.health;
                map=root.AddComponent<FieldMapController>();map.gameplay=bridge;
            }
            Undo.RecordObject(map,"Update field map");
            map.terrainMap=AssetDatabase.LoadAssetAtPath<Texture2D>(imagePath);map.worldBounds=rect;
            map.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Resources/Fonts & Materials/vcr_osd_mono/VCR_OSD_MONO_1.001.ttf");
            map.rescueState=UnityEngine.Object.FindAnyObjectByType<RadioPuzzleState>();
            Transform Find(string name)=>GameObject.Find(name)?.transform ?? throw new InvalidOperationException("Missing landmark: "+name);
            map.landmarks=new[]{
                new FieldMapController.Landmark{title="Crash site",target=Find("Crashed_Helicopter_PS1 (1)")},
                new FieldMapController.Landmark{title="Mountain cabin",target=Find("Schneehaus")},
                new FieldMapController.Landmark{title="Cave",target=Find("Puzzle 2 - Lantern Grotto")},
                new FieldMapController.Landmark{title="Generator",target=Find("PS1_Generator")},
                new FieldMapController.Landmark{title="Radio / Helipad",target=Find("PS1_Cellular_Station")}};
            EditorUtility.SetDirty(map);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(map.gameObject.scene);EditorSceneManager.SaveScene(map.gameObject.scene);
            Debug.Log("Field map installed: M opens/closes, Escape closes. Five live landmarks, actual terrain and paths.");
        }

        static Texture2D Bake(ArcticWorldRoot world,MeshFilter[] terrain,Rect bounds)
        {
            const int n=1024;var height=new float[n*n];var road=new bool[n*n];var water=new bool[n*n];
            Array.Fill(height,float.NaN);
            Vector3 Pixel(Vector3 v)=>new Vector3((v.x-bounds.xMin)/bounds.width*(n-1),v.y,(v.z-bounds.yMin)/bounds.height*(n-1));
            void Raster(MeshFilter filter,int kind)
            {
                var verts=filter.sharedMesh.vertices.Select(v=>Pixel(filter.transform.TransformPoint(v))).ToArray();var tri=filter.sharedMesh.triangles;
                for(int i=0;i<tri.Length;i+=3)
                {
                    var a=verts[tri[i]];var b=verts[tri[i+1]];var c=verts[tri[i+2]];
                    float den=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Mathf.Abs(den)<.00001f)continue;
                    int x0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x,b.x,c.x)),0,n-1),x1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x,b.x,c.x)),0,n-1);
                    int z0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.z,b.z,c.z)),0,n-1),z1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.z,b.z,c.z)),0,n-1);
                    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                    {
                        float u=((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/den;
                        float v=((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/den;float w=1-u-v;
                        if(u<-.001f||v<-.001f||w<-.001f)continue;
                        int index=z*n+x;if(kind==1)road[index]=true;else if(kind==2)water[index]=true;else height[index]=u*a.y+v*b.y+w*c.y;
                    }
                }
            }
            foreach(var m in terrain)Raster(m,0);
            foreach(var m in world.transform.Find("Soil Paths - drawn route").GetComponentsInChildren<MeshFilter>())Raster(m,1);
            foreach(var m in world.transform.Find("Water - visual only").GetComponentsInChildren<MeshFilter>())Raster(m,2);
            var pixels=new Color32[n*n];
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                int i=z*n+x;float h=float.IsNaN(height[i])?world.transform.position.y:height[i];
                float east=height[z*n+Mathf.Min(n-1,x+1)],north=height[Mathf.Min(n-1,z+1)*n+x];
                if(float.IsNaN(east))east=h;if(float.IsNaN(north))north=h;
                float shade=Mathf.Clamp01(.5f+(h-world.transform.position.y)*.025f+(h-east)*.3f+(h-north)*.2f);
                Color c=Color.Lerp(new Color32(28,47,58,255),new Color32(73,99,111,255),shade);
                if(Mathf.FloorToInt(h/2)!=Mathf.FloorToInt(east/2)||Mathf.FloorToInt(h/2)!=Mathf.FloorToInt(north/2))c=Color.Lerp(c,new Color32(116,145,154,255),.5f);
                if(water[i])c=new Color32(29,65,82,255);
                bool trail=road[i];
                // Keep narrow paths legible at a 530px displayed size (two texture pixels per screen pixel).
                if(!trail && x>0 && x<n-1 && z>0 && z<n-1)trail=road[i-1]||road[i+1]||road[i-n]||road[i+n];
                if(trail)c=new Color32(224,182,104,255);
                pixels[i]=c;
            }
            var texture=new Texture2D(n,n,TextureFormat.RGBA32,false);texture.SetPixels32(pixels);texture.Apply();return texture;
        }
    }
}
#endif
