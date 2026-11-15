#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace VALanternSymbols.Editor
{
    /// <summary>Editable original low-poly cave art. All coordinates are local to the existing cave.</summary>
    public static class LanternCaveArt
    {
        public const string Folder = "Assets/VALanternSymbols/ArtV2";
        public const string RootName = "Natural Snow Cave Art";
        private static Material[] rock;
        private static Material[] snow;
        private static Material iron, coal, copper, orange, yellow, whiteFire;
        public static Material RockMaterial => AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Granite_Main.mat");
        public static Material DarkRockMaterial => AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Granite_Shadow_Facet.mat");
        public static Material SnowMaterial => AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Snow_Pale_Lavender.mat");

        public static Transform Build(Transform caveRoot)
        {
            if (caveRoot == null) throw new ArgumentNullException(nameof(caveRoot));
            if (Application.isPlaying) throw new InvalidOperationException("Build cave art outside Play mode.");
            if (caveRoot.Find(RootName) != null) throw new InvalidOperationException("Natural Snow Cave Art already exists. Remove that art root explicitly before rebuilding it.");
            EnsureFolder(Folder);
            PrepareMaterials();
            var root = Child(RootName, caveRoot);
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Create natural snowy cave art");
            var outside = Child("Exterior Rocky Mound", root);
            var shelves = Child("Stepped Snow Shelves", root);
            var arch = Child("Irregular Arch And Throat", root);
            var inside = Child("Interior Rock Lining", root);
            BuildMound(outside, shelves, arch);
            BuildOutcrops(outside, shelves);
            BuildInterior(inside, arch);
            BuildDivider(inside);
            BuildBraziers(Child("Iron Tripod Braziers", root));
            AssetDatabase.SaveAssets();
            return root;
        }

        private static void PrepareMaterials()
        {
            var rockTexture = Texture("Cold Granite Pixel Atlas", false);
            var snowTexture = Texture("Wind Packed Snow Pixel Atlas", true);
            rock = new[] {
                Lit("Granite Main",rockTexture,new Color(.72f,.69f,.66f)),
                Lit("Granite Warm Facet",rockTexture,new Color(.79f,.72f,.67f)),
                Lit("Granite Slate Facet",rockTexture,new Color(.63f,.65f,.69f)),
                Lit("Granite Shadow Facet",rockTexture,new Color(.57f,.55f,.55f)),
                Lit("Granite Pale Facet",rockTexture,new Color(.81f,.79f,.76f)) };
            snow = new[] {
                Lit("Snow Pale Lavender",snowTexture,new Color(.88f,.9f,1f)),
                Lit("Snow Blue Shadow",snowTexture,new Color(.72f,.77f,.9f)),
                Lit("Snow White Edge",snowTexture,new Color(.97f,.98f,1f)) };
            PrepareFireMaterials();
        }

        private static void PrepareFireMaterials()
        {
            iron = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Forged_Iron.mat");
            if (iron == null) iron = Lit("Forged Iron",Texture("Cold Granite Pixel Atlas",false),new Color(.16f,.145f,.13f));
            copper = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Oxidized_Bowl_Rim.mat");
            if (copper == null) copper = Lit("Oxidized Bowl Rim",Texture("Cold Granite Pixel Atlas",false),new Color(.32f,.23f,.15f));
            coal = Unlit("Coal Ember",new Color(.68f,.13f,.025f));
            orange = Unlit("Flame Orange",new Color(1f,.43f,.035f));
            yellow = Unlit("Flame Gold",new Color(1f,.82f,.13f));
            whiteFire = Unlit("Flame Core",new Color(1f,.98f,.69f));
        }

        public static void RefreshExistingBraziers(Transform caveRoot)
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play before refreshing cave braziers.");
            if (caveRoot == null) throw new ArgumentNullException(nameof(caveRoot));
            var art = caveRoot.Find(RootName);
            if (art == null) throw new InvalidOperationException("Build the natural cave art before refreshing its braziers.");
            EnsureFolder(Folder);PrepareFireMaterials();
            var previous = art.Find("Iron Tripod Braziers");
            if (previous != null) Undo.DestroyObjectImmediate(previous.gameObject);
            var braziers = Child("Iron Tripod Braziers",art);
            Undo.RegisterCreatedObjectUndo(braziers.gameObject,"Polish cave fire");
            BuildBraziers(braziers);AssetDatabase.SaveAssets();
        }

        // Both cross-sections are ordered from the left foot over the crown to the right foot.
        private static Vector3[] Mouth(float z)
        {
            return new[] {
                new Vector3(-2.22f,-.04f,z),new Vector3(-2.23f,1.05f,z+.07f),new Vector3(-2.17f,2.12f,z-.03f),
                new Vector3(-1.91f,2.88f,z+.09f),new Vector3(-1.4f,3.4f,z-.04f),new Vector3(-.7f,3.66f,z+.04f),
                new Vector3(.02f,3.74f,z-.08f),new Vector3(.76f,3.61f,z+.02f),new Vector3(1.43f,3.34f,z-.03f),
                new Vector3(1.94f,2.84f,z+.06f),new Vector3(2.19f,2.05f,z-.02f),new Vector3(2.25f,1f,z+.04f),new Vector3(2.22f,-.04f,z) };
        }

        private static Vector3[] Outer(float z,float width,float height,int seed)
        {
            // Broad shoulders keep the rectangular collision roof completely inside this silhouette.
            float[] xs = {-1,-.99f,-.91f,-.8f,-.62f,-.34f,0,.33f,.62f,.81f,.93f,.99f,1};
            float[] ys = {-.18f,.13f,.37f,.67f,.82f,.96f,1,.97f,.85f,.68f,.39f,.13f,-.18f};
            var random = new System.Random(seed); var points = new Vector3[xs.Length];
            for(int i=0;i<points.Length;i++)
            {
                float jitter = i==0||i==points.Length-1?0:((float)random.NextDouble()-.5f)*.19f;
                points[i]=new Vector3(xs[i]*width, i==0||i==points.Length-1?-1.1f:ys[i]*height+jitter,
                    z + (i==0||i==points.Length-1?0:((float)random.NextDouble()-.5f)*.42f));
            }
            return points;
        }

        private static void BuildMound(Transform outside,Transform shelves,Transform arch)
        {
            var face = new Sculpt(); var body = new Sculpt(); var cap = new Sculpt();
            var mouth=Mouth(-.43f); var front=Outer(.75f,6.65f,6.6f,423);
            Vector3[][] band = new Vector3[4][]; band[0]=mouth; band[3]=front;
            for(int r=1;r<3;r++)
            {
                band[r]=new Vector3[mouth.Length];
                for(int i=0;i<mouth.Length;i++)
                {
                    float t=r/3f;var p=Vector3.Lerp(mouth[i],front[i],t);
                    p.z-=.15f + Hash(i,r)*.22f;
                    if(i>0&&i<mouth.Length-1)p.y+=(Hash(i+15,r)-.5f)*.15f;
                    band[r][i]=p;
                }
            }
            for(int r=0;r<3;r++)for(int i=0;i<mouth.Length-1;i++)
            {
                int material=(i+r*3)%5;
                face.Quad(band[r][i],band[r+1][i],band[r+1][i+1],band[r][i+1],Vector3.back,material);
            }
            MeshObject("Thick Hollow Rock Arch",arch,face,rock,true);

            var rings=new List<Vector3[]> {front,Outer(3.6f,6.75f,6.5f,424),Outer(7.4f,6.6f,6.35f,425),
                Outer(11.2f,6.5f,6.1f,426),Outer(15.2f,6.65f,6.35f,427),Outer(18.4f,6.4f,5.95f,428),Outer(21.1f,4.7f,3.9f,429)};
            for(int r=0;r<rings.Count-1;r++)for(int i=0;i<front.Length-1;i++)
            {
                var a=rings[r][i];var b=rings[r+1][i];var c=rings[r+1][i+1];var d=rings[r][i+1];
                var average=(a+b+c+d)*.25f;var normal=new Vector3(average.x,Mathf.Max(.2f,average.y-1),0);
                body.Quad(a,b,c,d,normal,(i+r*2)%5);
                if(i>=3&&i<=8)
                {
                    var lift=Vector3.up*.055f;
                    cap.Quad(a+lift,b+lift,c+lift,d+lift,Vector3.up,(i+r)%3);
                }
            }
            var last=rings[rings.Count-1];var rear=new Vector3(0,.5f,22.1f);
            for(int i=0;i<last.Length-1;i++)body.Tri(last[i],rear,last[i+1],Vector3.forward,i%5);
            body.Tri(last[0],last[last.Length-1],rear,Vector3.forward,3);
            MeshObject("Continuous Mound Shell",outside,body,rock,true);
            MeshObject("Long Snow Crown",shelves,cap,snow,false);

            // Thick irregular snow lip wraps the outer crown of the facade.
            var cornice=new Sculpt();
            for(int i=2;i<10;i++)
            {
                Vector3 a=front[i],b=front[i+1];
                Vector3 ia=Vector3.Lerp(mouth[i],a,.84f),ib=Vector3.Lerp(mouth[i+1],b,.84f);
                ia.y=a.y-.2f-Hash(i,42)*.28f;ib.y=b.y-.2f-Hash(i+1,42)*.28f;
                ia.z-=.075f;ib.z-=.075f;
                cornice.Quad(a+Vector3.up*.075f,ia,ib,b+Vector3.up*.075f,Vector3.back,i%3);
                cornice.Quad(a+Vector3.up*.075f,b+Vector3.up*.075f,b+Vector3.forward*.8f+Vector3.up*.05f,a+Vector3.forward*.8f+Vector3.up*.05f,Vector3.up,0);
            }
            MeshObject("Irregular Front Snow Cornice",shelves,cornice,snow,false);
        }

        private static void BuildOutcrops(Transform outside,Transform shelves)
        {
            // Unequal stepped buttresses, not a row of duplicated boulders.
            Column("Left Tall Shoulder",new Vector3(-3.95f,-1.1f,.5f),new Vector2(1.55f,1.5f),5.65f,7,39,outside,shelves);
            Column("Left Middle Shelf",new Vector3(-5.15f,-1.1f,-.1f),new Vector2(1.3f,1.65f),4.05f,7,41,outside,shelves);
            Column("Left Low Outcrop",new Vector3(-5.8f,-1.1f,-.65f),new Vector2(.85f,1.35f),2.55f,6,43,outside,shelves);
            Column("Left Mouth Buttress",new Vector3(-2.95f,-1.1f,-.46f),new Vector2(.64f,.84f),2.6f,6,45,outside,shelves);
            Column("Right Tall Shoulder",new Vector3(4.1f,-1.1f,.62f),new Vector2(1.7f,1.55f),5.5f,7,47,outside,shelves);
            Column("Right Broad Shelf",new Vector3(5.3f,-1.1f,-.1f),new Vector2(1.25f,1.65f),3.85f,7,49,outside,shelves);
            Column("Right Low Spur",new Vector3(5.9f,-1.1f,-.67f),new Vector2(.75f,1.3f),2.35f,6,51,outside,shelves);
            Column("Right Mouth Buttress",new Vector3(3.05f,-1.1f,-.32f),new Vector2(.67f,.8f),2.9f,6,53,outside,shelves);
            Column("Crown Stepped Crag",new Vector3(-.35f,3.9f,1.15f),new Vector2(2f,1.45f),2.75f,7,55,outside,shelves);
            // Rear/side shelves break the long silhouette while leaving the chamber free.
            Column("West Flank Shelf",new Vector3(-5.65f,-1.1f,7f),new Vector2(1f,2.1f),4.5f,7,57,outside,shelves);
            Column("East Flank Shelf",new Vector3(5.75f,-1.1f,11.2f),new Vector2(.9f,2.2f),4.7f,7,59,outside,shelves);
            Column("Rear Snow Crag",new Vector3(.6f,3.5f,16.6f),new Vector2(2.45f,2.1f),2.3f,7,61,outside,shelves);
            Column("Left Scattered Entrance Rock",new Vector3(-4.1f,-.8f,-3.3f),new Vector2(.85f,.78f),1.45f,6,63,outside,shelves);
            Column("Right Scattered Entrance Rock",new Vector3(4.65f,-.8f,-2.8f),new Vector2(.93f,.8f),1.65f,7,65,outside,shelves);
        }

        private static void Column(string name,Vector3 origin,Vector2 radius,float height,int sides,int seed,Transform outside,Transform shelves)
        {
            var body=new Sculpt();var topSnow=new Sculpt();var rings=new Vector3[4][];
            float[] levels={0,.45f,.85f,1f};float[] widths={1.05f,1,.95f,.76f};
            for(int r=0;r<rings.Length;r++)
            {
                rings[r]=new Vector3[sides];
                for(int i=0;i<sides;i++)
                {
                    float angle=i*Mathf.PI*2/sides+.18f*seed;
                    float noise=.9f+Hash(i,seed)*.18f;
                    rings[r][i]=origin+new Vector3(Mathf.Cos(angle)*radius.x*widths[r]*noise,
                        height*levels[r]+(r==0?0:(Hash(i+12,seed)-.5f)*.22f),Mathf.Sin(angle)*radius.y*widths[r]*noise);
                }
            }
            for(int r=0;r<3;r++)for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;var normal=(rings[r][i]+rings[r][j])*.5f-origin;normal.y=0;
                body.Quad(rings[r][i],rings[r+1][i],rings[r+1][j],rings[r][j],normal,(i+seed+r)%5);
            }
            var centre=origin+Vector3.up*(height+.025f);
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                body.Tri(rings[3][i],rings[3][j],centre,Vector3.up,4);
                var a=rings[3][i]+Vector3.up*.07f;var b=rings[3][j]+Vector3.up*.07f;
                topSnow.Tri(a,b,centre+Vector3.up*.1f,Vector3.up,i%3);
                var edgeA=Vector3.Lerp(rings[2][i],rings[3][i],.64f)+Vector3.up*.02f;
                var edgeB=Vector3.Lerp(rings[2][j],rings[3][j],.64f)+Vector3.up*.02f;
                Vector3 normal=((a+b)*.5f-origin);normal.y=.3f;
                topSnow.Quad(a,edgeA,edgeB,b,normal,(i+1)%3);
            }
            MeshObject(name,outside,body,rock,false);
            MeshObject(name+" Snow Shelf",shelves,topSnow,snow,false);
        }

        private static Vector3[] ChamberRing(float z,int seed)
        {
            var points=new[] {new Vector3(-4.23f,-.15f,z),new Vector3(-4.2f,.9f,z),new Vector3(-4.21f,2f,z),
                new Vector3(-4.16f,2.9f,z),new Vector3(-3.6f,3.7f,z),new Vector3(-2.1f,4.04f,z),new Vector3(0,4.13f,z),
                new Vector3(2.1f,4.01f,z),new Vector3(3.6f,3.7f,z),new Vector3(4.16f,2.9f,z),new Vector3(4.21f,2f,z),new Vector3(4.2f,.9f,z),new Vector3(4.23f,-.15f,z)};
            for(int i=0;i<points.Length;i++)
            {
                if(i>3&&i<9)points[i].y+=(Hash(i,seed)-.5f)*.14f;
                else if(i>0&&i<points.Length-1)points[i].x+=(Hash(i,seed)-.5f)*.07f;
            }
            return points;
        }

        private static void BuildInterior(Transform inside,Transform arch)
        {
            var throat=new Sculpt();var lining=new Sculpt();var rings=new List<Vector3[]> {Mouth(-.43f),Mouth(.55f),ChamberRing(2.7f,81),ChamberRing(5.3f,82),
                ChamberRing(8.1f,83),ChamberRing(10.9f,84),ChamberRing(13.6f,85),ChamberRing(16.1f,86),ChamberRing(18.5f,87)};
            for(int r=0;r<rings.Count-1;r++)for(int i=0;i<rings[r].Length-1;i++)
            {
                var a=rings[r][i];var b=rings[r][i+1];var c=rings[r+1][i+1];var d=rings[r+1][i];
                var centre=(a+b+c+d)*.25f;var inward=new Vector3(-centre.x,1.6f-centre.y,0);
                var mesh=r<2?throat:lining;
                mesh.Quad(a,b,c,d,inward,(i+r*2)%5);
            }
            MeshObject("Deep Rounded Entrance Throat",arch,throat,rock,true);
            MeshObject("Faceted Chamber Walls And Ceiling",inside,lining,rock,false);

            // Modest ceiling teeth and seams give depth without obstructing headroom or wall glyphs.
            for(int i=0;i<7;i++)
            {
                float x=(i%2==0?-1:1)*(1.9f+Hash(i,93)*1.2f);float z=3.6f+i*2f;
                var point=new Sculpt();float length=.22f+Hash(i,95)*.25f;
                var baseCentre=new Vector3(x,3.91f,z);var tip=baseCentre+new Vector3(.06f,-length,.09f);
                for(int s=0;s<5;s++)
                {
                    float a=s*Mathf.PI*2/5,b=(s+1)*Mathf.PI*2/5;
                    var p=baseCentre+new Vector3(Mathf.Cos(a)*.22f,0,Mathf.Sin(a)*.22f);
                    var q=baseCentre+new Vector3(Mathf.Cos(b)*.22f,0,Mathf.Sin(b)*.22f);
                    point.Tri(p,q,tip,(p+q+tip)/3-baseCentre,(i+s)%5);
                }
                MeshObject("Ceiling Rock Tooth "+(i+1),inside,point,rock,false);
            }
        }

        private static void BuildDivider(Transform parent)
        {
            // Coat the existing collision divider. Its right passage stays clear beyond x=1.25.
            var mesh=new Sculpt();float[] xs={-4.27f,-3.3f,-2.2f,-1.05f,.05f,1.07f};float[] ys={-.08f,1.05f,2.1f,3.85f};
            var front=new Vector3[ys.Length,xs.Length];var back=new Vector3[ys.Length,xs.Length];
            for(int y=0;y<ys.Length;y++)for(int x=0;x<xs.Length;x++)
            {
                float z=8.42f+(Hash(x+2,y+170)-.5f)*.1f;
                front[y,x]=new Vector3(xs[x],ys[y],z);
                back[y,x]=new Vector3(xs[x],ys[y],9.33f+(Hash(x+19,y+51)-.5f)*.08f);
            }
            for(int y=0;y<ys.Length-1;y++)for(int x=0;x<xs.Length-1;x++)
            {
                mesh.Quad(front[y,x],front[y+1,x],front[y+1,x+1],front[y,x+1],Vector3.back,(x+y)%5);
                mesh.Quad(back[y,x],back[y+1,x],back[y+1,x+1],back[y,x+1],Vector3.forward,(x+y+2)%5);
            }
            int end=xs.Length-1;
            for(int y=0;y<ys.Length-1;y++)mesh.Quad(front[y,end],back[y,end],back[y+1,end],front[y+1,end],Vector3.right,(y+1)%5);
            for(int x=0;x<xs.Length-1;x++)mesh.Quad(front[ys.Length-1,x],back[ys.Length-1,x],back[ys.Length-1,x+1],front[ys.Length-1,x+1],Vector3.up,3);
            MeshObject("Natural Rock Divider",parent,mesh,rock,false);
        }

        private static void BuildBraziers(Transform parent)
        {
            for(int side=0;side<2;side++)
            {
                var stand=Child(side==0?"West Iron Brazier":"East Iron Brazier",parent);
                stand.localPosition=new Vector3(side==0?-2.75f:2.75f,0,-1.65f);
                var metal=new Sculpt();var trim=new Sculpt();var embers=new Sculpt();
                for(int leg=0;leg<3;leg++)
                {
                    float a=leg*Mathf.PI*2/3+(side==0?.25f:.6f);
                    var foot=new Vector3(Mathf.Cos(a)*.38f,-.07f,Mathf.Sin(a)*.38f);
                    var upper=new Vector3(Mathf.Cos(a+Mathf.PI)*.21f,1.04f,Mathf.Sin(a+Mathf.PI)*.21f);
                    Rod(metal,foot,upper,.035f,6,0);
                    Rod(metal,new Vector3(Mathf.Cos(a)*.23f,.92f,Mathf.Sin(a)*.23f),new Vector3(Mathf.Cos(a)*.34f,1.24f,Mathf.Sin(a)*.34f),.028f,6,0);
                }
                Frustum(metal,.17f,.36f,.92f,1.14f,8,0,false);
                Frustum(trim,.37f,.37f,1.13f,1.18f,8,0,false);
                Disc(embers,new Vector3(0,1.155f,0),.325f,8,0);
                MeshObject("Crossed Forged Iron Tripod",stand,metal,new[]{iron},false);
                MeshObject("Heavy Bowl Rim",stand,trim,new[]{copper},false);
                MeshObject("Glowing Charcoal",stand,embers,new[]{coal},false);
                var flameRoot=Child("Faceted Flame",stand);flameRoot.localPosition=new Vector3(0,1.16f,0);
                var flame=new Sculpt();
                Flame(flame,Vector3.zero,.24f,.7f,7,0,12+side);
                Flame(flame,new Vector3(-.1f,0,.05f),.1f,.5f,5,1,24+side);
                Flame(flame,new Vector3(.12f,0,-.06f),.085f,.56f,5,1,36+side);
                Flame(flame,new Vector3(0,.01f,-.035f),.13f,.43f,6,2,48+side);
                var fire=MeshObject("Amber Flame Tongues",flameRoot,flame,new[]{orange,yellow,whiteFire},false);
                fire.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;fire.GetComponent<Renderer>().receiveShadows=false;
                var glow=Child("Decorative Fire Light",stand);glow.localPosition=new Vector3(0,1.57f,-.12f);
                var lamp=glow.gameObject.AddComponent<Light>();lamp.type=LightType.Point;lamp.color=new Color(1f,.46f,.12f);
                lamp.intensity=4.2f;lamp.range=7.8f;lamp.shadows=LightShadows.Hard;lamp.shadowStrength=.8f;
                var flicker=stand.gameObject.AddComponent<CaveTorchFlicker>();flicker.flameLight=lamp;flicker.flameVisual=flameRoot;
                flicker.baseIntensity=4.2f;flicker.phase=side==0?1.7f:13.4f;flicker.frequency=side==0?5.3f:4.7f;
            }
        }

        private static void Flame(Sculpt mesh,Vector3 centre,float radius,float height,int sides,int material,int seed)
        {
            var bottom=new Vector3[sides];var core=new Vector3[sides];var middle=new Vector3[sides];
            for(int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2/sides;
                bottom[i]=centre+new Vector3(Mathf.Cos(a)*radius*.7f,0,Mathf.Sin(a)*radius*.7f);
                core[i]=centre+new Vector3(Mathf.Cos(a)*radius,height*(.22f+Hash(i,seed)*.12f),Mathf.Sin(a)*radius);
                middle[i]=centre+new Vector3(Mathf.Cos(a)*radius*.55f+.025f,height*(.56f+Hash(i+4,seed)*.1f),Mathf.Sin(a)*radius*.55f);
            }
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;var normal=(bottom[i]+bottom[j])*.5f-centre;
                // The bright core is on the visible surface; opaque outer shells cannot hide it.
                mesh.Quad(bottom[i],core[i],core[j],bottom[j],normal,material==1?1:2);
                mesh.Quad(core[i],middle[i],middle[j],core[j],normal,1);
                var tip=centre+new Vector3((Hash(i,seed)-.5f)*radius,height*(.78f+Hash(i+3,seed)*.22f),(Hash(i+5,seed)-.5f)*radius);
                mesh.Tri(middle[i],tip,middle[j],normal,0);
            }
        }
        private static void Frustum(Sculpt mesh,float lowRadius,float highRadius,float lowY,float highY,int sides,int material,bool caps)
        {
            for(int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;
                var la=new Vector3(Mathf.Cos(a)*lowRadius,lowY,Mathf.Sin(a)*lowRadius);var lb=new Vector3(Mathf.Cos(b)*lowRadius,lowY,Mathf.Sin(b)*lowRadius);
                var ha=new Vector3(Mathf.Cos(a)*highRadius,highY,Mathf.Sin(a)*highRadius);var hb=new Vector3(Mathf.Cos(b)*highRadius,highY,Mathf.Sin(b)*highRadius);
                mesh.Quad(la,ha,hb,lb,new Vector3(Mathf.Cos((a+b)*.5f),0,Mathf.Sin((a+b)*.5f)),material);
                if(caps){mesh.Tri(la,lb,new Vector3(0,lowY,0),Vector3.down,material);mesh.Tri(ha,hb,new Vector3(0,highY,0),Vector3.up,material);}
            }
        }
        private static void Disc(Sculpt mesh,Vector3 centre,float radius,int sides,int material)
        {for(int i=0;i<sides;i++){float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;mesh.Tri(centre,centre+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius),centre+new Vector3(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius),Vector3.up,material);}}
        private static void Rod(Sculpt mesh,Vector3 start,Vector3 end,float radius,int sides,int material)
        {
            Vector3 axis=(end-start).normalized;Vector3 u=Vector3.Cross(axis,Vector3.forward).normalized;
            if(u.sqrMagnitude<.1f)u=Vector3.Cross(axis,Vector3.right).normalized;Vector3 v=Vector3.Cross(axis,u);
            for(int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2/sides,b=(i+1)*Mathf.PI*2/sides;Vector3 ra=(u*Mathf.Cos(a)+v*Mathf.Sin(a))*radius,rb=(u*Mathf.Cos(b)+v*Mathf.Sin(b))*radius;
                mesh.Quad(start+ra,end+ra,end+rb,start+rb,(ra+rb).normalized,material);
            }
        }

        private sealed class Sculpt
        {
            readonly List<Vector3> vertices=new List<Vector3>();readonly List<Vector3> normals=new List<Vector3>();readonly List<Vector2> uv=new List<Vector2>();
            readonly List<List<int>> triangles=new List<List<int>>();
            public void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 desired,int material)
            {
                Vector3 normal=Vector3.Cross(b-a,c-a).normalized;
                if(Vector3.Dot(normal,desired)<0){var swap=b;b=c;c=swap;normal=-normal;}
                if(normal.sqrMagnitude<.1f)return;
                while(triangles.Count<=material)triangles.Add(new List<int>());
                int n=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);normals.Add(normal);normals.Add(normal);normals.Add(normal);
                uv.Add(Project(a,normal));uv.Add(Project(b,normal));uv.Add(Project(c,normal));triangles[material].Add(n);triangles[material].Add(n+1);triangles[material].Add(n+2);
            }
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 desired,int material)
            {Tri(a,b,c,desired,material);Tri(a,c,d,desired,material);}
            static Vector2 Project(Vector3 p,Vector3 n)
            {
                n=new Vector3(Mathf.Abs(n.x),Mathf.Abs(n.y),Mathf.Abs(n.z));
                if(n.y>=n.x&&n.y>=n.z)return new Vector2(p.x,p.z)*.36f;
                return n.x>n.z?new Vector2(p.z,p.y)*.36f:new Vector2(p.x,p.y)*.36f;
            }
            public Mesh Mesh(string name,int materialCount)
            {
                var mesh=new Mesh{name=name,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.subMeshCount=materialCount;
                for(int i=0;i<materialCount;i++)mesh.SetTriangles(i<triangles.Count?triangles[i]:new List<int>(),i);
                mesh.RecalculateBounds();return mesh;
            }
        }
        private static GameObject MeshObject(string name,Transform parent,Sculpt sculpt,Material[] materials,bool collider)
        {
            var generated=sculpt.Mesh(Safe(name),materials.Length);string path=Folder+"/"+Safe(name)+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh==null){mesh=generated;AssetDatabase.CreateAsset(mesh,path);}else
            {
                // CopySerialized is not a reliable native Mesh-buffer replacement. Keep the
                // asset GUID but explicitly replace every render/submesh buffer before reuse.
                mesh.Clear();mesh.name=Safe(name);mesh.indexFormat=generated.indexFormat;mesh.vertices=generated.vertices;
                mesh.normals=generated.normals;mesh.uv=generated.uv;mesh.subMeshCount=generated.subMeshCount;
                for(int i=0;i<generated.subMeshCount;i++)mesh.SetTriangles(generated.GetTriangles(i),i,false);
                mesh.bounds=generated.bounds;mesh.UploadMeshData(false);
                UnityEngine.Object.DestroyImmediate(generated);EditorUtility.SetDirty(mesh);
            }
            var go=Child(name,parent).gameObject;go.layer=0;go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterials=materials;renderer.shadowCastingMode=ShadowCastingMode.On;renderer.receiveShadows=true;
            if(collider)go.AddComponent<MeshCollider>().sharedMesh=mesh;
            return go;
        }
        private static Transform Child(string name,Transform parent)
        {var result=new GameObject(name).transform;result.SetParent(parent,false);return result;}
        private static float Hash(int a,int b)
        {unchecked{uint n=(uint)(a*374761393+b*668265263);n=(n^(n>>13))*1274126177;return (n&65535)/65535f;}}
        private static string Safe(string name) {return name.Replace(' ','_').Replace('/','_');}
        private static Material Lit(string name,Texture2D texture,Color color)
        {
            string path=Folder+"/"+Safe(name)+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null){var shader=Shader.Find("Universal Render Pipeline/Lit");if(shader==null)shader=Shader.Find("Standard");material=new Material(shader){name=name};AssetDatabase.CreateAsset(material,path);}
            material.color=color;material.mainTexture=texture;
            if(material.HasProperty("_Smoothness"))material.SetFloat("_Smoothness",0);
            if(material.HasProperty("_Glossiness"))material.SetFloat("_Glossiness",0);
            if(material.HasProperty("_Metallic"))material.SetFloat("_Metallic",0);
            EditorUtility.SetDirty(material);return material;
        }
        private static Material Unlit(string name,Color color)
        {
            string path=Folder+"/"+Safe(name)+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(material==null){var shader=Shader.Find("Universal Render Pipeline/Unlit");if(shader==null)shader=Shader.Find("Unlit/Color");material=new Material(shader){name=name};AssetDatabase.CreateAsset(material,path);}
            material.color=color;EditorUtility.SetDirty(material);return material;
        }
        private static Texture2D Texture(string name,bool isSnow)
        {
            string path=Folder+"/"+Safe(name)+".asset";var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(texture!=null)return texture;
            const int size=128;texture=new Texture2D(size,size,TextureFormat.RGBA32,false){name=name,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat,anisoLevel=0};
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float coarse=Hash(x/5,y/5+142),fine=Hash(x/2+51,y/2+92),chip=Hash(x,y+398);
                if(isSnow)
                {
                    float value=.82f+coarse*.1f+fine*.07f;
                    if(chip<.045f)value-=.09f;
                    pixels[y*size+x]=new Color(value*.94f,value*.96f,value,1);
                }
                else
                {
                    float value=.51f+coarse*.18f+fine*.13f;
                    // Sparse darker broken vertical fissures and granular bright chips.
                    int bend=(int)(Hash(y/11,25)*5);
                    if((x+bend)%31<2&&Hash(y/4,x/31)>.25f)value*=.62f;
                    if(chip>.94f)value+=.1f;
                    float warm=(Hash(x/8,y/8+14)-.5f)*.08f;
                    pixels[y*size+x]=new Color(value+warm,value*.965f,value*.94f-warm,1);
                }
            }
            texture.SetPixels32(pixels);texture.Apply(false,false);AssetDatabase.CreateAsset(texture,path);return texture;
        }
        private static void EnsureFolder(string path)
        {string[] parts=path.Split('/');string current=parts[0];for(int i=1;i<parts.Length;i++){string next=current+"/"+parts[i];if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(current,parts[i]);current=next;}}
    }
}
#endif
