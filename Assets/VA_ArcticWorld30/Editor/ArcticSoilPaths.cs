using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace VAArcticWorld30.Editor
{
    public static partial class ArcticWorldSetup
    {
        [Serializable] sealed class SoilMeshData { public float[] vertices = null; public int[] triangles = null; }
        const string PathsName = "Soil Paths - drawn route";

        [MenuItem(Menu + "Apply Soil Paths To Current World", false, 2)]
        public static void ApplySoilPathsToCurrentWorld()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
            ArcticWorldRoot world = FindHillsWorld();
            if (world == null) { Debug.LogError("Build or enable the rolling-hills world first."); return; }
            ApplySoilPaths(world);
        }
        static void ApplySoilPaths(ArcticWorldRoot world)
        {
            if (world == null) return;
            string package = PackageFolder();
            if (world.transform.Find(PathsName) == null)
            {
                EnsureFolder(package + "/GeneratedPaths");
                string folder = AssetDatabase.GenerateUniqueAssetPath(package + "/GeneratedPaths/Paths_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                EnsureFolder(folder);
                try { BuildSoilPaths(world.transform, package, folder); }
                catch { AssetDatabase.DeleteAsset(folder); throw; }
                Undo.RegisterCreatedObjectUndo(world.transform.Find(PathsName).gameObject, "Add soil paths");
            }
            WorldInfo info = JsonUtility.FromJson<WorldInfo>(File.ReadAllText(package + "/Data/world_info.json"));
            Undo.RecordObject(world, "Update pathway player start");
            world.playerStart = new Vector3(info.player_start.position[0], info.player_start.position[1], info.player_start.position[2]);
            Transform marker = world.transform.Find("Player Start - position marker");
            if (marker != null) { Undo.RecordObject(marker, "Move start marker"); marker.localPosition = world.playerStart; }
            EditorUtility.SetDirty(world); if(PrefabUtility.IsPartOfPrefabInstance(world)) PrefabUtility.RecordPrefabInstancePropertyModifications(world);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
            Selection.activeGameObject = world.gameObject;
            Debug.Log("Soil paths added. Select your player and use Move Selected Player To Start for the red-marker starting point.");
        }
        static void BuildSoilPaths(Transform parent, string package, string folder)
        {
            SoilMeshData source = JsonUtility.FromJson<SoilMeshData>(File.ReadAllText(package + "/Data/soil_paths.json"));
            if (source == null || source.vertices == null || source.vertices.Length % 3 != 0 || source.triangles == null || source.triangles.Length % 3 != 0) throw new InvalidDataException("Incomplete soil path data. Copy the entire updated folder.");
            int count = source.vertices.Length / 3;
            Vector3[] vertices = new Vector3[count]; Vector2[] uv = new Vector2[count]; Color32[] colors = new Color32[count];
            for (int i = 0; i < count; i++)
            {
                vertices[i] = new Vector3(source.vertices[i*3], source.vertices[i*3+1], source.vertices[i*3+2]);
                uv[i] = new Vector2(vertices[i].x / 8f, vertices[i].z / 8f);
            }
            for (int i = 0; i < source.triangles.Length; i += 3)
            {
                int a=source.triangles[i], b=source.triangles[i+1], c=source.triangles[i+2];
                if (a<0 || b<0 || c<0 || a>=count || b>=count || c>=count) throw new InvalidDataException("Invalid soil triangle.");
                Vector3 normal=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).normalized;
                Color shade=Color.Lerp(Shadow,Light,Mathf.Clamp01(Vector3.Dot(normal,Sun)*.88f+.20f));
                colors[a]=colors[b]=colors[c]=shade;
            }
            int width,height; byte[] pixels=ReadTexture(package+"/Data/Soil_128.bytes",out width,out height);
            Shader shader=AssetDatabase.LoadAssetAtPath<Shader>(package+"/Shaders/ArcticWorldPixel.shader");
            if (shader==null) throw new InvalidDataException("Missing ArcticWorldPixel shader.");
            Texture2D texture=new Texture2D(width,height,TextureFormat.RGBA32,true,false) { name="Soil_Pixels",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat };
            texture.SetPixelData(pixels,0); texture.Apply(true,false); AssetDatabase.CreateAsset(texture,folder+"/Soil.asset");
            Material material=new Material(shader) { name="Matte Soil Path",mainTexture=texture };
            material.SetVector("_AtlasRect",new Vector4(0,0,1,1)); material.SetFloat("_Brightness",1);
            AssetDatabase.CreateAsset(material,folder+"/Soil.mat");
            Mesh mesh=new Mesh { name="Terrain Conforming Soil Paths",indexFormat=IndexFormat.UInt32,vertices=vertices,uv=uv,colors32=colors,triangles=source.triangles };
            mesh.RecalculateBounds(); AssetDatabase.CreateAsset(mesh,folder+"/SoilPaths.asset");
            RenderObject(parent,PathsName,mesh,new[]{material});
            // Coarse ground LODs can rise through a precisely fitted path.
            // Retain the exact ground mesh only in sections touched by soil.
            var touched=new HashSet<int>();
            foreach(Vector3 p in vertices) touched.Add(Mathf.Clamp((int)((p.x+15000)/2000),0,14)+15*Mathf.Clamp((int)((p.z+15000)/2000),0,14));
            Transform terrain=parent.Find("Terrain - 225 sections");
            foreach(int tile in touched)
            {
                Transform section=terrain.Find("Section_"+(tile%15).ToString("00")+"_"+(tile/15).ToString("00"));
                LODGroup group=section.GetComponent<LODGroup>(); Undo.RecordObject(group,"Keep soil on ground");
                Renderer fine=section.Find("LOD 0").GetComponent<Renderer>();
                for(int level=1;level<3;level++){Renderer coarse=section.Find("LOD "+level).GetComponent<Renderer>();Undo.RecordObject(coarse,"Keep soil on ground");coarse.enabled=false;if(PrefabUtility.IsPartOfPrefabInstance(coarse)) PrefabUtility.RecordPrefabInstancePropertyModifications(coarse);}
                group.SetLODs(new[]{new LOD(.18f,new[]{fine}),new LOD(.06f,new[]{fine}),new LOD(.001f,new[]{fine})});
                EditorUtility.SetDirty(group);if(PrefabUtility.IsPartOfPrefabInstance(group)) PrefabUtility.RecordPrefabInstancePropertyModifications(group);
            }
            // Ground colliders remain authoritative; paths are a surface coating.
        }
    }
}

