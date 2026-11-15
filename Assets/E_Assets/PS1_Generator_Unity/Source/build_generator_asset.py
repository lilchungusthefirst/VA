import bpy, math, random, json, os
import numpy as np
from pathlib import Path
from mathutils import Vector
OUT=Path(os.environ.get('PS1_GENERATOR_OUTPUT',bpy.path.abspath('//PS1_Generator')))
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene;sc.unit_settings.system='METRIC'
random.seed(71);rng=np.random.default_rng(71)
# Sixteen hand-painted pixel tiles, shared by every export.
colors=[(.39,.105,.065),(.68,.44,.08),(.13,.135,.14),(.24,.235,.23),(.49,.50,.56),(.44,.43,.40),(.80,.75,.64),(.025,.027,.032),(.13,.33,.13),(.60,.095,.035),(.32,.19,.105),(.58,.39,.12),(.18,.18,.20),(.44,.13,.075),(.82,.83,.86),(.32,.32,.35)]
atlas=np.ones((512,512,4),np.float32)
for k,col in enumerate(colors):
    noise=np.repeat(np.repeat(rng.normal(0,.027,(64,64)),2,0),2,1)
    tile=np.clip(np.array(col)[None,None,:]+noise[:,:,None],0,1)
    for j in range(290):
        x,y=random.randrange(126),random.randrange(126);w,h=random.randrange(2,9),random.randrange(2,7)
        tint=np.array(col)*random.uniform(.46,1.35)
        if k in [0,1,3,11,13] and j%3==0:tint=np.array([.25,.18,.13])*random.uniform(.65,1.3)
        if k in [4,14]:tint=np.array(random.choice([(.57,.58,.65),(.83,.82,.81),(.69,.68,.71)]))
        tile[y:y+h,x:x+w]=np.clip(tint,0,1)
    yy,xx=divmod(k,4);atlas[yy*128:(yy+1)*128,xx*128:(xx+1)*128,:3]=tile
# Dedicated gauge tile: warm face with crisp ticks and needle.
tile=atlas[128:256,256:384,:3];tile[:]=(.78,.73,.62)
def line2(a,b,col,width=1):
    for t in np.linspace(0,1,int(max(abs(b[0]-a[0]),abs(b[1]-a[1])))+1):
        x,y=np.round(np.array(a)*(1-t)+np.array(b)*t).astype(int)
        tile[max(0,y-width):min(128,y+width+1),max(0,x-width):min(128,x+width+1)]=col
for t in np.linspace(math.pi*1.15,math.pi*1.85,11):
    line2((64+49*math.cos(t),84+49*math.sin(t)),(64+39*math.cos(t),84+39*math.sin(t)),(.12,.115,.11))
line2((64,86),(39,37),(.13,.12,.11),2);tile[80:93,58:71]=(.15,.13,.11)
for j in range(130):
    x,y=random.randrange(128),random.randrange(128);tile[y:y+2,x:x+2]*=random.uniform(.7,.95)
img=bpy.data.images.new('Generator_Pixel_Atlas',width=512,height=512,alpha=True)
img.pixels.foreach_set(np.flipud(atlas).flatten());img.filepath_raw=str(OUT/'Generator_Pixel_Atlas.png');img.file_format='PNG';img.save();img.pack()
mat=bpy.data.materials.new('PS1_Generator_Atlas');mat.use_nodes=True
p=mat.node_tree.nodes.get('Principled BSDF');p.inputs['Roughness'].default_value=.94
t=mat.node_tree.nodes.new('ShaderNodeTexImage');t.image=img;t.interpolation='Closest';mat.node_tree.links.new(t.outputs['Color'],p.inputs['Base Color'])
groups={'Generator':[],'Electrical_Box':[]};current='Generator'
def finish(ob,k):
    ob.data.materials.append(mat)
    uv=ob.data.uv_layers.active or ob.data.uv_layers.new(name='UVMap')
    for face in ob.data.polygons:
        axes=sorted(range(3),key=lambda i:abs(face.normal[i]))[:2]
        coords=[ob.data.vertices[ob.data.loops[l].vertex_index].co for l in face.loop_indices]
        mins=[min(v[a] for v in coords) for a in axes]; spans=[max(v[a] for v in coords)-mins[i] for i,a in enumerate(axes)]
        for li,v in zip(face.loop_indices,coords):
            u=(v[axes[0]]-mins[0])/max(spans[0],1e-6);vv=(v[axes[1]]-mins[1])/max(spans[1],1e-6)
            uv.data[li].uv=((k%4*128+2+u*min(124,max(4,spans[0]*48)))/512,1-(k//4*128+126-vv*min(124,max(4,spans[1]*48)))/512)
    groups[current].append(ob);return ob
def box(name,loc,size,k=2):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name
    o.scale=size;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);return finish(o,k)
def cyl(name,a,b,r,k=2,n=8,r2=None):
    a,b=Vector(a),Vector(b);d=b-a
    bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=r,radius2=r if r2 is None else r2,depth=d.length,location=(a+b)/2)
    o=bpy.context.object;o.name=name;o.rotation_euler=d.to_track_quat('Z','Y').to_euler();return finish(o,k)
def beam(name,a,b,width,depth,k=0):
    a,b=Vector(a),Vector(b);o=box(name,(a+b)/2,(width,depth,(b-a).length),k);o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o
def polygon(name,pts,y,k):
    me=bpy.data.meshes.new(name);me.from_pydata([(x,y,z) for x,z in pts],[],[tuple(range(len(pts)))]);me.update()
    o=bpy.data.objects.new(name,me);sc.collection.objects.link(o);return finish(o,k)
def snow(name,x,y,z,w,d):
    # Continuous angular snow cap, with a varied thickness and patchy pixel surface.
    nx,ny=max(3,int(w/.14)),max(2,int(d/.14));verts=[]
    for j in range(ny+1):
        for i in range(nx+1):verts.append((x-w/2+w*i/nx,y-d/2+d*j/ny,z+random.uniform(.01,.045)))
    faces=[]
    for j in range(ny):
        for i in range(nx):
            a=j*(nx+1)+i;faces.append((a,a+1,a+nx+2,a+nx+1))
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(name,me);sc.collection.objects.link(o);finish(o,4)
    
    for f in me.polygons:
        for li in f.loop_indices:
            v=me.vertices[me.loops[li].vertex_index].co
            me.uv_layers.active.data[li].uv=((2+(v.x-x+w/2)/w*124)/512,1-(130+(v.y-y+d/2)/d*124)/512)
    solid=o.modifiers.new('Snow thickness','SOLIDIFY');solid.thickness=.025;bpy.context.view_layer.objects.active=o;bpy.ops.object.modifier_apply(modifier=solid.name)
    return o
# Ground footings, steel skid and under-frame diagonal.
for x in [-1.40,1.40]:
    for y in [-.76,.76]:
        box('Concrete_Foot',(x,y,.115),(.43,.39,.23),5);snow('Snow_On_Foot',x,y,.23,.43,.39)
for y in [-.69,.69]:box('Long_Skid',(0,y,.29),(3.02,.15,.16),3)
for x in [-1.34,0,1.34]:box('Crossmember',(x,0,.29),(.13,1.46,.16),3)
beam('Underside_Diagonal',(-1.32,-.65,.31),(1.32,.65,.31),.085,.065,3)
# Bent-corner red square-tube cage.
for x in [-1.35,1.35]:
    for y in [-.68,.68]:
        box('Rust_Red_Upright',(x,y,1.03),(.105,.105,1.37),0)
        beam('Chamfered_Frame_Corner',(x,y,1.71),(x*.85,y,1.96),.105,.105,0)
    box('Upper_End_Frame',(x*.85,0,1.96),(.11,1.46,.11),0)
for y in [-.68,.68]:
    box('Upper_Rail',(0,y,1.96),(2.38,.12,.12),0)
    box('Middle_Rail',(.27,y,.87),(2.18,.09,.11),0)
    box('Middle_Rail_End',(-1.16,y,.87),(.28,.09,.11),0)
    box('Short_Rail_Support',(.18,y,.60),(.09,.09,.48),0)
box('Steel_Roof',(0,0,2.015),(2.48,1.55,.14),0)
snow('Snowy_Roof',0,0,2.091,2.46,1.53)
for i in range(19):
    x=random.uniform(-1.15,1.15)
    box('Snow_Roof_Edge',(x,-.778,2.063),(random.uniform(.03,.085),.015,random.uniform(.035,.10)),4)
# Faceted yellow alternator and recessed open lattice end.
cyl('Yellow_Alternator',(-1.08,0,1.035),(-.23,0,1.035),.44,1,12)
cyl('Alternator_End_Rim',(-1.20,0,1.035),(-1.08,0,1.035),.455,1,8)
cyl('Dark_Fan_Recess',(-1.207,0,1.035),(-1.20,0,1.035),.374,7,8)
for y in [-.24,-.12,0,.12,.24]:
    h=2*math.sqrt(.345**2-y*y);box('Fan_Grille_Vertical',(-1.218,y,1.035),(.022,.025,h),11)
for dz in [-.24,-.12,0,.12,.24]:
    w=2*math.sqrt(.345**2-dz*dz);box('Fan_Grille_Horizontal',(-1.222,0,1.035+dz),(.021,w,.023),11)
for x in [-.95,-.43]:cyl('Alternator_Band',(x-.025,0,1.035),(x+.025,0,1.035),.449,11,12)
for z in [.86,.92,.98,1.04,1.10]:box('Vent_Slits',(-.64,-.429,z),(.28,.01,.018),7)
for x in [-.92,-.34]:
    for y in [-.28,.28]:beam('Alternator_Mount',(x,y,.36),(x,y,.78),.12,.12,3)
box('Alternator_Top_Box',(-.54,0,1.52),(.33,.34,.13),11)
cyl('Shaft_Coupling',(-.24,0,1.035),(.05,0,1.035),.19,3)
# Dark engine block with a thick bed, cylinder fins, head and back pipework.
box('Engine_Bed',(.64,0,.47),(1.17,.87,.16),3)
box('Engine_Crankcase',(.64,0,.72),(1.01,.69,.43),2)
box('Cylinder_Block',(.65,0,1.13),(.98,.62,.51),2)
for z in [.92,1.03,1.14,1.25,1.36]:box('Engine_Cooling_Fin',(.65,0,z),(1.08,.75,.055),3)
for x in [.19,.49,.80,1.08]:
    box('Head_Bolt_Rod',(x,-.401,1.13),(.034,.035,.51),2)
    cyl('Back_Cylinder',(x,.37,.88),(x,.37,1.40),.11,2,8)
    cyl('Injector',(x,.38,1.40),(x,.38,1.51),.046,11,6)
box('Engine_Head',(.64,0,1.48),(1.17,.84,.18),3)
box('Valve_Cover',(.62,0,1.62),(.88,.56,.12),2)
for y in [-.46,.46]:
    cyl('Long_Manifold',(.13,y,1.12),(1.14,y,1.12),.075,3,8)
    for x in [.23,.52,.82,1.08]:cyl('Manifold_Collar',(x-.025,y,1.12),(x+.025,y,1.12),.095,2,8)
cyl('Fuel_Filter',(.38,.43,1.39),(.77,.43,1.39),.095,11,8)
for x in [.28,.82]:cyl('Fuel_Pipe',(x,.40,1.48),(x,.40,1.74),.022,10,6)
# Vertical exhaust exits through the roof with an angular open elbow.
cyl('Exhaust_Riser',(.87,.30,1.66),(.87,.30,2.55),.115,3,8)
cyl('Exhaust_Collar',(.87,.30,2.20),(.87,.30,2.25),.135,2,8)
cyl('Exhaust_Elbow',(.87,.30,2.52),(1.01,.30,2.66),.118,3,8)
cyl('Exhaust_Outlet',(1.00,.30,2.65),(1.23,.30,2.65),.118,3,8)
cyl('Exhaust_Dark_Opening',(1.231,.30,2.65),(1.234,.30,2.65),.091,7,8)
# Front control box, actual 3D instrument rims, pushbuttons and painted bolt.
box('Control_Cabinet',(-.69,-.66,.94),(.72,.33,1.11),3)
snow('Control_Cabinet_Snow',-.69,-.66,1.50,.73,.34)
for x in [-.875,-.515]:
    box('Gauge_Black_Rim',(x,-.84,1.31),(.27,.055,.27),7)
    o=box('Gauge_Face',(x,-.871,1.31),(.218,.006,.211),6)
    # Explicit frontal UV orientation for the gauge face.
    for f in o.data.polygons:
        if f.normal.y<-.5:
            for li in f.loop_indices:
                v=o.data.vertices[o.data.loops[li].vertex_index].co
                o.data.uv_layers.active.data[li].uv=((258+(v.x/.218+.5)*124)/512,1-(130+(.5-v.z/.211)*124)/512)
for x,k in [(-.875,8),(-.515,9)]:
    cyl('Button_Socket',(x,-.839,1.005),(x,-.87,1.005),.079,7,8)
    cyl('Green_Start' if k==8 else 'Red_Stop',(x,-.868,1.005),(x,-.914,1.005),.057,k,6)
def boltmark(x,y,z,s,k=1):
    pts=[(-.08,.19),(.055,.19),(-.015,.035),(.095,.035),(-.07,-.21),(-.015,-.025),(-.11,-.025)]
    return polygon('High_Voltage_Lightning',[(x+a*s,z+b*s) for a,b in reversed(pts)],y,k)
boltmark(-.69,-.831,.72,1)
for x in [-.98,-.39]:
    for z in [.44,1.44]:cyl('Cabinet_Screw',(x,-.831,z),(x,-.842,z),.018,5,6)
for y in [-.741,.741]:
    for x in [-1.35,.18,1.35]:
        for z in [.44,.88]:cyl('Frame_Bolt',(x,y,z),(x,y+(-.018 if y<0 else .018),z),.026,5,6)
# Separate electrical safety box on its own post.
current='Electrical_Box';x=-2.12
box('Electrical_Post',(x,0,.67),(.14,.16,1.34),3)
box('Electrical_Base',(x,0,.045),(.40,.35,.09),5);snow('Electrical_Base_Snow',x,0,.09,.40,.35)
box('Yellow_Electrical_Cabinet',(x,0,1.53),(.55,.34,.62),1)
snow('Electrical_Cabinet_Snow',x,0,1.845,.58,.37)
polygon('Warning_Triangle',[(x-.205,1.30),(x+.205,1.30),(x,1.75)],-.174,7)
polygon('Warning_Triangle_Inset',[(x-.151,1.333),(x+.151,1.333),(x,1.665)],-.176,1)
boltmark(x,-.179,1.49,.57,7)
box('Disconnect_Red_Base',(x+.30,-.02,1.55),(.07,.19,.31),9)
box('Disconnect_Handle',(x+.343,-.025,1.58),(.045,.06,.20),11)
for z in [1.43,1.65]:box('Door_Hinge',(x-.28,-.04,z),(.035,.09,.08),2)
# Join static parts into two independently placeable meshes with ground pivots.
models=[]
for name,parts in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for ob in parts:ob.select_set(True)
    bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();ob=bpy.context.object;ob.name='PS1_'+name
    sc.cursor.location=(0,0,0) if name=='Generator' else (-2.12,0,0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR');bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    mod=ob.modifiers.new('Triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
    ob['style']='PS1 flat shaded / point-filtered pixel atlas';models.append(ob)
bpy.ops.object.select_all(action='DESELECT')
for ob in models:ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(OUT/'PS1_Generator.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_space_transform=True,bake_anim=False,path_mode='COPY',embed_textures=True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'PS1_Generator.glb'),export_format='GLB',use_selection=True)
info={'triangles':sum(len(o.data.polygons) for o in models),'meshes':{o.name:{'triangles':len(o.data.polygons),'dimensions_m':list(o.dimensions)} for o in models},'texture':'512x512','transport':'Blender MCP registered execute_blender_code via local-file addon dispatcher'}
(OUT/'Model_Info.json').write_text(json.dumps(info,indent=2))
# Actual-model previews.
sc.world=bpy.data.worlds.new('Studio');sc.world.color=(.065,.065,.085)
sc.render.engine='CYCLES';sc.cycles.samples=24
sc.render.resolution_x=1100;sc.render.resolution_y=850;sc.render.resolution_percentage=100
sc.view_settings.view_transform='Standard';sc.view_settings.look='None'
def aim(o,p):o.rotation_euler=(Vector(p)-o.location).to_track_quat('-Z','Y').to_euler()
for name,loc,power,size in [('Key',(-3,-4,7),1050,5),('Fill',(4,-1,4),600,4),('Rim',(0,4,6),1000,4)]:
    d=bpy.data.lights.new(name,'AREA');d.energy=power*.48;d.shape='DISK';d.size=size;o=bpy.data.objects.new(name,d);sc.collection.objects.link(o);o.location=loc;aim(o,(0,0,1))
d=bpy.data.cameras.new('Preview');cam=bpy.data.objects.new('Preview',d);sc.collection.objects.link(cam);sc.camera=cam;d.type='ORTHO';d.ortho_scale=5.1
sc.render.image_settings.file_format='PNG'
for name,loc,target in [('FrontLeft',(-4,-6,3.4),(-.35,0,1.3)),('BackRight',(4,6,3.3),(-.35,0,1.3)),('Front',(0,-7,1.35),(-.35,0,1.35))]:
    cam.location=loc;aim(cam,target);sc.render.filepath=str(OUT/('Preview_'+name+'.png'));bpy.ops.render.render(write_still=True)
cam.location=(-4,-6,3.4);aim(cam,(-.35,0,1.3))
bpy.ops.object.select_all(action='DESELECT');models[0].select_set(True);bpy.context.view_layer.objects.active=models[0]
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.shading.type='MATERIAL';area.spaces.active.region_3d.view_distance=6;area.spaces.active.region_3d.view_location=(-.3,0,1.2)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'PS1_Generator.blend'))
print('GENERATOR_COMPLETE',json.dumps(info))


