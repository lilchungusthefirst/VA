using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace VAArcticWorld30.Editor
{
    public static partial class ArcticWorldSetup
    {
        [Serializable] sealed class ForestSource { public ForestModelSource[] models=null; public ForestMaterialSource[] materials=null; }
        [Serializable] sealed class ForestModelSource { public string name=""; public float height=0, radius=0, colliderRadius=0, colliderHeight=0, colliderCenterX=0, colliderCenterZ=0; public ForestPartSource[] parts=null; }
        [Serializable] sealed class ForestPartSource { public float[] positions=null,normals=null,uv=null; public int[] triangles=null; public int material=0; }
        [Serializable] sealed class ForestMaterialSource { public string name="",texture="",wrapU="Repeat",wrapV="Repeat"; public float[] color=null; public bool doubleSided=false; }
        const string ForestName="Forest";

        [MenuItem(Menu+"Enlarge Trees (Keep Map Size)",false,5)]
        public static void EnlargeTreesKeepMapSize()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
            {Debug.LogWarning("Stop Play mode before changing the forest tree size.");return;}
            ArcticForest forest=null;
            GameObject selected=Selection.activeGameObject;
            if(selected!=null&&!EditorUtility.IsPersistent(selected))
            {
                forest=selected.GetComponentInParent<ArcticForest>();
                if(forest==null)forest=selected.GetComponentInChildren<ArcticForest>(true);
                if(forest==null)
                {
                    ArcticWorldRoot selectedWorld=selected.GetComponentInParent<ArcticWorldRoot>();
                    if(selectedWorld!=null)forest=selectedWorld.GetComponentInChildren<ArcticForest>(true);
                }
            }
            if(forest==null)
            {
                ArcticWorldRoot world=FindHillsWorld();
                if(world!=null)forest=world.GetComponentInChildren<ArcticForest>(true);
            }
            if(forest==null)
            {Debug.LogWarning("Select the existing Forest or its map first. Use Add Forest To Current World if no forest is present.");return;}
            Undo.RecordObject(forest,"Enlarge forest trees");
            forest.treeSizeMultiplier=3f;
            forest.RefreshTreeSizes();
            RecordResizeObject(forest);
            EditorSceneManager.MarkSceneDirty(forest.gameObject.scene);
            Selection.activeGameObject=forest.gameObject;
            SceneView.RepaintAll();
            Debug.Log("Tree Size Multiplier is now 3. The map size, tree positions, paths, lakes, bushes and rocks remain unchanged. Save the scene. Running this command again keeps the same tree size.",forest);
        }

        [MenuItem(Menu+"Add Forest To Current World",false,3)]
        public static void AddForestToCurrentWorld()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogWarning("Stop Play mode before adding the forest.");return;}
            ArcticWorldRoot world=FindHillsWorld();
            if(world==null){Debug.LogError("Enable your rolling-hills map, then choose Add Forest To Current World.");return;}
            ArcticForest existing=world.GetComponentInChildren<ArcticForest>(true);
            if(existing!=null){Selection.activeGameObject=existing.gameObject;Debug.Log("The forest is already present. Selected it so you can adjust visibility distances or collision targets.",existing);return;}
            string package=PackageFolder(), sourceFolder=package+"/Forest";
            string modelPath=sourceFolder+"/Models/forest_models.json", placementPath=sourceFolder+"/forest_instances.bytes";
            if(!File.Exists(modelPath)||!File.Exists(placementPath))throw new FileNotFoundException("Copy the complete updated VA_ArcticWorld30 folder, including Forest.");
            ForestSource source=JsonUtility.FromJson<ForestSource>(File.ReadAllText(modelPath));
            if(source==null||source.models==null||source.models.Length!=4||source.materials==null||source.materials.Length==0)throw new InvalidDataException("Invalid forest model data.");
            byte[] placementBytes=File.ReadAllBytes(placementPath);
            if(placementBytes.Length<12||System.Text.Encoding.ASCII.GetString(placementBytes,0,8)!="VAFRST01"||placementBytes.LongLength!=12L+BitConverter.ToInt32(placementBytes,8)*21L)throw new InvalidDataException("Incomplete forest placements.");
            Shader shader=AssetDatabase.LoadAssetAtPath<Shader>(package+"/Shaders/ArcticForestPixel.shader");
            if(shader==null)throw new InvalidDataException("Wait for Unity to import ArcticForestPixel.shader before adding the forest.");
            byte[][] pixels=new byte[source.materials.Length][];int[] widths=new int[pixels.Length],heights=new int[pixels.Length];
            for(int i=0;i<pixels.Length;i++)
            {
                string relative=source.materials[i].texture.Replace('\\','/');
                if(relative.StartsWith("/")||relative.Contains("..")||relative.Contains(":"))throw new InvalidDataException("Invalid forest texture path.");
                pixels[i]=ReadTexture(sourceFolder+"/"+relative,out widths[i],out heights[i]);
            }
            EnsureFolder(package+"/GeneratedForest");
            string folder=AssetDatabase.GenerateUniqueAssetPath(package+"/GeneratedForest/Forest_"+DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            EnsureFolder(folder);GameObject forestObject=null;bool success=false;
            try
            {
                // A serialized scene reference retains runtime-only variants without changing global settings.
                // Keep All remains the documented safeguard against the independent instancing stripper.
                var variants=new ShaderVariantCollection{name="Forest instancing variants"};
                foreach(PassType pass in new[]{PassType.Normal,PassType.ScriptableRenderPipelineDefaultUnlit})
                {
                    try{variants.Add(new ShaderVariantCollection.ShaderVariant(shader,pass,"INSTANCING_ON"));}
                    catch(ArgumentException){/* Only pass types implemented by this shader are applicable. */}
                }
                AssetDatabase.CreateAsset(variants,folder+"/ForestInstancing.shadervariants");
                Material[] materials=new Material[pixels.Length];
                for(int i=0;i<pixels.Length;i++)
                {
                    Texture2D texture=new Texture2D(widths[i],heights[i],TextureFormat.RGBA32,true,false){name=source.materials[i].name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat,anisoLevel=0};
                    texture.wrapModeU=source.materials[i].wrapU=="Clamp"?TextureWrapMode.Clamp:source.materials[i].wrapU=="Mirror"?TextureWrapMode.Mirror:TextureWrapMode.Repeat;
                    texture.wrapModeV=source.materials[i].wrapV=="Clamp"?TextureWrapMode.Clamp:source.materials[i].wrapV=="Mirror"?TextureWrapMode.Mirror:TextureWrapMode.Repeat;
                    texture.SetPixelData(pixels[i],0);texture.Apply(true,false);AssetDatabase.CreateAsset(texture,folder+"/Texture_"+i+".asset");
                    Material material=new Material(shader){name=source.materials[i].name,mainTexture=texture,enableInstancing=true};
                    float[] c=source.materials[i].color;
                    material.SetColor("_Tint",c!=null&&c.Length==4?new Color(c[0],c[1],c[2],c[3]):Color.white);
                    material.SetFloat("_Cull",source.materials[i].doubleSided?0:2);
                    AssetDatabase.CreateAsset(material,folder+"/Material_"+i+".mat");materials[i]=material;
                }
                var models=new ArcticForest.Model[source.models.Length];
                for(int m=0;m<models.Length;m++)
                {
                    if(EditorUtility.DisplayCancelableProgressBar("Preparing snowy forest","Importing "+source.models[m].name,(float)m/models.Length))throw new OperationCanceledException();
                    ForestModelSource model=source.models[m];
                    if(model.parts==null||model.parts.Length==0||model.height<=0||model.radius<=0)throw new InvalidDataException("Invalid forest model dimensions.");
                    var parts=new ArcticForest.Part[model.parts.Length];
                    for(int partIndex=0;partIndex<parts.Length;partIndex++)
                    {
                        ForestPartSource part=model.parts[partIndex];
                        if(part.positions==null||part.positions.Length%3!=0||part.normals==null||part.normals.Length!=part.positions.Length||part.uv==null||part.uv.Length!=part.positions.Length/3*2||part.triangles==null||part.triangles.Length%3!=0||part.material<0||part.material>=materials.Length)throw new InvalidDataException("Invalid forest mesh arrays.");
                        int count=part.positions.Length/3;Vector3[] vertices=new Vector3[count],normals=new Vector3[count];Vector2[] uv=new Vector2[count];
                        for(int k=0;k<count;k++)
                        {
                            vertices[k]=new Vector3(part.positions[k*3],part.positions[k*3+1],part.positions[k*3+2]);
                            normals[k]=new Vector3(part.normals[k*3],part.normals[k*3+1],part.normals[k*3+2]).normalized;
                            uv[k]=new Vector2(part.uv[k*2],part.uv[k*2+1]);
                            if(float.IsNaN(vertices[k].sqrMagnitude)||float.IsInfinity(vertices[k].sqrMagnitude)||normals[k].sqrMagnitude<.5f)throw new InvalidDataException("Invalid forest vertex.");
                        }
                        foreach(int index in part.triangles)if(index<0||index>=count)throw new InvalidDataException("Invalid forest mesh triangle index.");
                        Mesh mesh=new Mesh{name=model.name+"_"+partIndex,indexFormat=count>65535?IndexFormat.UInt32:IndexFormat.UInt16,vertices=vertices,normals=normals,uv=uv,triangles=part.triangles};
                        mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,folder+"/Model_"+m+"_"+partIndex+".asset");
                        parts[partIndex]=new ArcticForest.Part{mesh=mesh,material=materials[part.material]};
                    }
                    models[m]=new ArcticForest.Model{name=model.name,height=model.height,radius=model.radius,colliderRadius=model.colliderRadius>0?model.colliderRadius:.25f,colliderHeight=model.colliderHeight>0?model.colliderHeight:model.height*.55f,colliderCenterX=model.colliderCenterX,colliderCenterZ=model.colliderCenterZ,parts=parts};
                }
                AssetDatabase.ImportAsset(placementPath,ImportAssetOptions.ForceSynchronousImport);
                TextAsset placements=AssetDatabase.LoadAssetAtPath<TextAsset>(placementPath);
                if(placements==null)throw new InvalidDataException("Unity did not import forest_instances.bytes. Check the first import error.");
                forestObject=new GameObject(ForestName);forestObject.transform.SetParent(world.transform,false);
                ArcticForest forest=forestObject.AddComponent<ArcticForest>();forest.models=models;forest.placements=placements;forest.shaderVariants=variants;
                SetNewForestDistances(forest,world);forest.Initialize();
                if(forest.InstanceCount!=BitConverter.ToInt32(placementBytes,8))throw new InvalidDataException("Forest placement validation did not complete.");
                EditorUtility.SetDirty(forest);AssetDatabase.SaveAssets();Undo.RegisterCreatedObjectUndo(forestObject,"Add snowy forest");
                Selection.activeGameObject=forestObject;EditorSceneManager.MarkSceneDirty(world.gameObject.scene);success=true;
                FrameForestSample(world,placementBytes);
                if(!ForestInstancingKept())Debug.LogWarning(ForestBuildAdvice,forestObject);
                if(variants.variantCount==0)Debug.LogWarning("The forest shader variant collection has no supported pass. Set Graphics > Shader Stripping > Instancing Variants to Keep All before making a player build.",forestObject);
                Debug.Log("Added "+forest.InstanceCount.ToString("N0")+" forest instances across the map. Forest is a separate child; terrain and soil paths are unchanged. Save the scene. Assign both player roots under Collision Targets for co-op.",forestObject);
            }
            catch(OperationCanceledException){Debug.LogWarning("Forest creation cancelled; incomplete forest assets were removed.");}
            finally{EditorUtility.ClearProgressBar();if(!success){if(forestObject!=null)Object.DestroyImmediate(forestObject);AssetDatabase.DeleteAsset(folder);}}
        }

        internal const string ForestBuildAdvice="Before making a player build, set Edit > Project Settings > Graphics > Shader Stripping > Instancing Variants to Keep All. This forest uses script-driven GPU instancing. Its referenced shader variant collection is included, but Keep All avoids Unity stripping instanced rendering in the build. No project settings were changed.";
        internal static bool ForestInstancingKept()
        {
            Object[] assets=AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if(assets.Length==0)return false;
            using(var settings=new SerializedObject(assets[0]))
            {
                SerializedProperty property=settings.FindProperty("m_InstancingVariants");
                // Unity GraphicsSettings: StripUnused=0, StripAll=1, KeepAll=2.
                return property!=null&&property.intValue==2;
            }
        }

        [MenuItem(Menu+"View Forest Sample",false,4)]
        public static void ViewForestSample()
        {
            ArcticWorldRoot world=FindHillsWorld();
            if(world==null){Debug.LogWarning("Enable the rolling-hills world first.");return;}
            ArcticForest forest=world.GetComponentInChildren<ArcticForest>();
            if(forest==null||forest.placements==null){Debug.LogWarning("Add and enable the Forest first.");return;}
            FrameForestSample(world,forest.placements.bytes);
        }
        static void FrameForestSample(ArcticWorldRoot world,byte[] data)
        {
            float best=float.MaxValue;Vector3 point=world.playerStart;
            using(var stream=new MemoryStream(data,false))using(var reader=new BinaryReader(stream))
            {
                reader.ReadBytes(8);int count=reader.ReadInt32();
                for(int i=0;i<count;i++)
                {
                    int model=reader.ReadByte();Vector3 p=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());reader.ReadSingle();reader.ReadSingle();
                    if(model>1)continue;float distance=(p-world.playerStart).sqrMagnitude;
                    if(distance<best){best=distance;point=p;}
                }
            }
            if(best==float.MaxValue)return;
            SceneView view=SceneView.lastActiveSceneView;
            if(view==null)view=EditorWindow.GetWindow<SceneView>();
            view.LookAt(world.transform.TransformPoint(point+Vector3.up*3f),Quaternion.Euler(12f,45f,0f),45f*UniformWorldScale(world.transform),false,true);
            view.Repaint();
        }
    }

    [CustomEditor(typeof(ArcticForest))]
    sealed class ArcticForestInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if(!ArcticWorldSetup.ForestInstancingKept())
            {
                EditorGUILayout.HelpBox(ArcticWorldSetup.ForestBuildAdvice,MessageType.Warning);
                if(GUILayout.Button("Open Graphics Settings"))SettingsService.OpenProjectSettings("Project/Graphics");
            }
        }
    }
}
