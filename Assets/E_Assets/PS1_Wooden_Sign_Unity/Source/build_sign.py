import bpy, math, random, json, os
import numpy as np
from pathlib import Path
from mathutils import Vector
OUT=Path(os.environ.get('PS1_SIGN_OUTPUT',bpy.path.abspath('//PS1_Wooden_Sign')))
OUT.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene;scene.unit_settings.system='METRIC'
random.seed(83);rng=np.random.default_rng(83)
# Deliberately coarse, painted pixel atlas; letters are part of the wood texture.
a=np.ones((512,512,4),dtype=np.float32)
def wood(w,h,vertical=False):
    q=np.repeat(np.repeat(rng.normal(0,.041,(math.ceil(h/3),math.ceil(w/5))),3,0),5,1)[:h,:w]
    grain=np.repeat(rng.normal(0,.023,(h,math.ceil(w/24))),24,1)[:,:w]
    arr=np.clip(np.array([.30,.205,.115])+q[:,:,None]+grain[:,:,None],0,1)
    for i in range(180):
        x=random.randrange(w);y=random.randrange(h);ln=random.randrange(3,32)
        arr[y:y+random.choice([1,1,2]),x:x+ln]*=random.uniform(.55,.85)
    if vertical: arr=np.transpose(arr,(1,0,2))
    return arr
a[:192,:256,:3]=wood(256,192)
a[:192,256:,:3]=wood(256,192)
a[208:464,:64,:3]=wood(256,64,True)
a[208:272,80:144,:3]=np.clip(np.array([.72,.73,.79])+np.repeat(np.repeat(rng.normal(0,.065,(16,16)),4,0),4,1)[:,:,None],0,1)
a[208:240,160:192,:3]=np.clip(np.array([.33,.34,.35])+np.repeat(np.repeat(rng.normal(0,.085,(8,8)),4,0),4,1)[:,:,None],0,1)
# One bitmap font, with the wording transcribed exactly from the reference.
font={
'A':['01110','10001','10001','11111','10001','10001','10001'],
'B':['11110','10001','10001','11110','10001','10001','11110'],
'C':['01111','10000','10000','10000','10000','10000','01111'],
'D':['11110','10001','10001','10001','10001','10001','11110'],
'E':['11111','10000','10000','11110','10000','10000','11111'],
'F':['11111','10000','10000','11110','10000','10000','10000'],
'G':['01111','10000','10000','10111','10001','10001','01110'],
'H':['10001','10001','10001','11111','10001','10001','10001'],
'I':['111','010','010','010','010','010','111'],
'L':['10000','10000','10000','10000','10000','10000','11111'],
'N':['10001','11001','11001','10101','10011','10011','10001'],
'O':['01110','10001','10001','10001','10001','10001','01110'],
'R':['11110','10001','10001','11110','10100','10010','10001'],
'S':['01111','10000','10000','01110','00001','00001','11110'],
'T':['11111','00100','00100','00100','00100','00100','00100'],
'U':['10001','10001','10001','10001','10001','10001','01110'],
'V':['10001','10001','10001','10001','10001','01010','00100'],
'W':['10001','10001','10001','10101','10101','10101','01010'],
'Y':['10001','10001','01010','00100','00100','00100','00100'],
'-':['00000','00000','00000','11111','00000','00000','00000'],
' ':['000']*7}
LINES=['RANGER SERVICE','RED - B','BLUE - C','YELLOW - A','HOLD SAFETY','UNTIL ENGINE RUNS']
for line,y in zip(LINES,[27,51,72,98,116,147]):
    width=sum((len(font[c][0])+1)*2 for c in line)-2;x=(256-width)//2
    for c in line:
        for j,row in enumerate(font[c]):
            for i,p in enumerate(row):
                if p=='1':
                    shade=random.uniform(.87,.98)
                    a[y+j*2:y+j*2+2,x+i*2:x+i*2+2,:3]=np.array([.86,.825,.72])*shade
        x+=(len(font[c][0])+1)*2
# Subtle edge wear and seams; no seam crosses the main glyph strokes.
for y in [44,86,131,189]:
    a[y:y+2,:256,:3]*=.53
    a[y:y+2,256:,:3]*=.53
img=bpy.data.images.new('Sign_Pixel_Atlas',width=512,height=512,alpha=True)
img.pixels.foreach_set(np.flipud(a).flatten());img.filepath_raw=str(OUT/'Sign_Pixel_Atlas.png');img.file_format='PNG';img.save();img.pack()
mat=bpy.data.materials.new('PS1_Weathered_Wood');mat.use_nodes=True
p=mat.node_tree.nodes.get('Principled BSDF');p.inputs['Roughness'].default_value=1
t=mat.node_tree.nodes.new('ShaderNodeTexImage');t.image=img;t.interpolation='Closest';mat.node_tree.links.new(t.outputs['Color'],p.inputs['Base Color'])
parts=[]
def uvpx(x,y):return (x/512,1-y/512)
def mesh(name,verts,faces,kind='wood'):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update()
    ob=bpy.data.objects.new(name,me);scene.collection.objects.link(ob);parts.append(ob);me.materials.append(mat)
    uv=me.uv_layers.new(name='UVMap')
    for face in me.polygons:
        for l in face.loop_indices:
            v=me.vertices[me.loops[l].vertex_index].co
            if kind=='board':
                # Front is -Y; back gets its own unlettered atlas tile.
                x=(v.x/1.8+.5)*256; y=(1.66-v.z)/1.28*192
                if face.normal.y>.5:x=256+(1-(v.x/1.8+.5))*256
                elif abs(face.normal.y)<.5:x=256+((v.x+1)*110)%250
            elif kind=='post':x=2+((v.x+v.y+.3)*155)%59;y=210+(v.z/1.7)*250
            elif kind=='snow':x=82+(v.x+1)*25;y=210+(v.y+.2)*130
            else:x=164+((v.x+v.z)*70)%23;y=211+((v.y+v.z)*50)%25
            uv.data[l].uv=uvpx(x,y)
    return ob
def prism(name,outline,y0,y1,kind):
    n=len(outline);verts=[(x,y,z) for y in [y0,y1] for x,z in outline]
    faces=[tuple(range(n)),tuple(reversed(range(n,n*2)))]+[(i,(i+n),(i+1)%n+n,(i+1)%n) for i in range(n)]
    return mesh(name,verts,faces,kind)
def box(name,c,d,kind):
    x,y,z=c;w,h=d[0]/2,d[2]/2
    return prism(name,[(x-w,z-h),(x+w,z-h),(x+w,z+h),(x-w,z+h)],y-d[1]/2,y+d[1]/2,kind)
# Irregular solid four-plank silhouette, 1.8 m wide with a short exposed post.
for j,(lo,hi) in enumerate([(0.38,.78),(.791,1.075),(1.087,1.363),(1.375,1.66)]):
    left=-.88+random.uniform(-.025,.025);right=.88+random.uniform(-.025,.025)
    poly=[(left+.04,lo),(right-.03,lo+.008),(right,lo+.07),(right-.018,lo+.14),(right+.018,lo+.23),(right-.015,hi-.05),(right-.06,hi),(left+.03,hi-.008),(left-.012,hi-.07),(left+.025,hi-.14),(left-.02,lo+.09)]
    prism('Weathered_Plank_'+str(j+1),poly,-.065,.045,'board')
box('Rear_Support_Post',(0,.108,.835),(.21,.16,1.67),'post')
# Eight-sided, slightly domed bolt heads, four at the front and two on the back.
def bolt(name,x,y,z,direction):
    verts=[]
    for yy,r in [(y,.038),(y+direction*.012,.041),(y+direction*.026,.026)]:
        for k in range(8):
            th=math.tau*k/8;verts.append((x+r*math.cos(th),yy,z+r*math.sin(th)))
    faces=[tuple(reversed(range(8))),tuple(range(16,24))]
    for ring in range(2):
        for k in range(8):faces.append((ring*8+k,ring*8+(k+1)%8,(ring+1)*8+(k+1)%8,(ring+1)*8+k))
    return mesh(name,verts,faces,'metal')
for x in [-.72,.72]:
    for z in [.47,1.55]:bolt('Front_Iron_Bolt',x,-.068,z,-1)
for z in [.65,1.44]:bolt('Rear_Iron_Bolt',0,.19,z,1)
# Uneven thin snow, low rectangular patches with angular sides.
for i in range(21):
    x=-.83+i*.081
    if i in [5,6,13]:continue
    h=random.choice([.008,.012,.016,.021]);width=random.uniform(.083,.104)
    box('Snow_Dusting', (x,-.012,1.659+h/2),(width,.123,h),'snow')
box('Snow_Post_Top',(0,.108,1.676),(.215,.17,.016),'snow')
# Join and triangulate to one lightweight, UV-mapped game mesh.
bpy.ops.object.select_all(action='DESELECT')
for ob in parts:ob.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();sign=bpy.context.object;sign.name='PS1_Wooden_Ranger_Sign'
scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
mod=sign.modifiers.new('Game_Triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
sign['lettering']='\n'.join(LINES);sign['asset_style']='PS1 pixel-textured flat-shaded';sign['front_direction']='-Y in Blender'
triangles=len(sign.data.polygons)
bpy.ops.export_scene.fbx(filepath=str(OUT/'PS1_Wooden_Sign.fbx'),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_space_transform=True,add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'PS1_Wooden_Sign.glb'),export_format='GLB',use_selection=True)
scene.world=bpy.data.worlds.new('Studio');scene.world.color=(.055,.055,.07)
scene.render.engine='CYCLES';scene.cycles.samples=24
scene.render.resolution_x=960;scene.render.resolution_y=960;scene.render.resolution_percentage=100
scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=0;scene.view_settings.gamma=1
def aim(ob,point):ob.rotation_euler=(Vector(point)-ob.location).to_track_quat('-Z','Y').to_euler()
for name,loc,power,size in [('Key',(-3,-4,5),450,4),('Fill',(3,-2,2),160,3),('Rim',(1,3,4),300,3)]:
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size
    ob=bpy.data.objects.new(name,data);scene.collection.objects.link(ob);ob.location=loc;aim(ob,(0,0,.8))
data=bpy.data.cameras.new('Asset_Preview');cam=bpy.data.objects.new('Asset_Preview',data);scene.collection.objects.link(cam);scene.camera=cam;data.type='ORTHO';data.ortho_scale=2.28
scene.render.image_settings.file_format='PNG'
for name,loc in [('Front',(0,-5,.88)),('ThreeQuarter',(2.6,-5,2.15)),('Back',(-2.6,5,2.1))]:
    cam.location=loc;aim(cam,(0,0,.86));scene.render.filepath=str(OUT/('Preview_'+name+'.png'));bpy.ops.render.render(write_still=True)
cam.location=(2.6,-5,2.15);aim(cam,(0,0,.86))
bpy.ops.object.select_all(action='DESELECT');sign.select_set(True);bpy.context.view_layer.objects.active=sign
for scr in bpy.data.screens:
    for area in scr.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.shading.type='MATERIAL';area.spaces.active.region_3d.view_distance=3;area.spaces.active.region_3d.view_location=(0,0,.85)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'PS1_Wooden_Sign.blend'))
(OUT/'Model_Info.json').write_text(json.dumps({'triangles':triangles,'mesh_objects':1,'texture':[512,512],'dimensions_m':list(sign.dimensions),'lettering':LINES},indent=2))
print('SIGN_COMPLETE',triangles,list(sign.dimensions))

