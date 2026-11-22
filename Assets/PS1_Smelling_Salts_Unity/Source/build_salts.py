import bpy, math, json, random
import numpy as np
from pathlib import Path
from mathutils import Vector

OUT=Path(bpy.path.abspath('//PS1_Smelling_Salts_Rebuild'))
ASSET=OUT/'Unity/Assets/SmellingSaltsPS1'
for p in [OUT/'Blender',OUT/'Previews',OUT/'Source',ASSET/'Models',ASSET/'Textures']:
    p.mkdir(parents=True,exist_ok=True)

# A new scene is used by the MCP file bridge. No existing user scene is modified.
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
asset_col=bpy.data.collections.new('SMELLING SALTS | Game Asset')
scene.collection.children.link(asset_col)
presentation=bpy.data.collections.new('Presentation | excluded from exports')
scene.collection.children.link(presentation)

# A deliberately small, hand-authored atlas. Randomness is seeded and restricted
# to pixel blocks, with no procedural nodes required by the exported materials.
rng=np.random.default_rng(73)
pix=np.zeros((256,256,4),dtype=np.float32)
pix[:,:,3]=1
def patch(x0,y0,x1,y1,base,amount=7,block=2):
    for y in range(y0,y1,block):
        for x in range(x0,x1,block):
            n=int(rng.integers(-amount,amount+1))
            rgb=np.clip(np.array(base)+n+rng.integers(-2,3,size=3),0,255)/255.
            pix[y:min(y+block,y1),x:min(x+block,x1),:3]=rgb
def rect(x0,y0,x1,y1,color):
    pix[y0:y1,x0:x1,:3]=np.array(color)/255.

patch(0,0,256,256,(124,119,114),7,2)
patch(0,0,256,160,(130,124,119),9,3)
# broad column stains make the side walls read as an old frosted jar.
for x in range(0,256,9):
    pix[13:148,x:x+3,:3]*=.93
patch(0,0,256,11,(142,135,126),7,2)
patch(0,13,256,20,(150,142,132),7,2)
patch(0,145,256,153,(112,110,113),5,2)
patch(0,153,256,160,(91,90,97),4,2)
# Front wrapper reaches across the bevels. The sides retain bare bottle material.
for a,b in [(0,65),(241,256),(111,181)]:
    patch(a,37,b,143,(168,157,143),8,2)
for a,b in [(0,65),(241,256)]:
    patch(a,40,b,44,(132,63,54),5,2)
    patch(a,134,b,138,(132,63,54),5,2)

glyphs={
'S':['01111','11000','11000','01110','00011','00011','11110'],
'M':['11011','11111','11111','11011','11011','11011','11011'],
'E':['11111','11000','11000','11110','11000','11000','11111'],
'L':['11000','11000','11000','11000','11000','11000','11111'],
'I':['111','010','010','010','010','010','111'],
'N':['11001','11101','11101','11011','11011','11001','11001'],
'G':['01111','11000','11000','11011','11001','11001','01111'],
'A':['01110','11011','11011','11111','11011','11011','11011'],
'T':['11111','00100','00100','00100','00100','00100','00100']}
def bitmap_text(text,cx,y,width,height):
    rows=[[] for _ in range(7)]
    for ch in text:
        for r in range(7): rows[r]+=list(glyphs[ch][r])+['0']
    w=len(rows[0])-1
    for yy in range(height):
        for xx in range(width):
            if rows[min(6,yy*7//height)][min(w-1,xx*w//width)]=='1':
                x=(round(cx-width/2)+xx)%256
                tone=(35,32,31) if rng.random()>.1 else (51,46,42)
                rect(x,y+yy,x+1,y+yy+1,tone)

# Front panel occupies u=0..49. Barcode is on the back only.
bitmap_text('SMELLING',25,54,57,19)
bitmap_text('SALTS',25,79,41,21)
patch(21,107,29,130,(145,55,47),4,2)
patch(14,114,36,122,(145,55,47),4,2)
x=144
for w in [2,1,3,1,1,2,3,1,2,1,1]:
    if x+w>=178: break
    patch(x,116,x+w,136,(47,43,40),5,1)
    x+=w+1

# Cap strip: 8 faces, 4 ribs per face. All ribs are baked pixels.
patch(0,164,256,200,(46,41,91),5,2)
for i in range(32):
    x=i*8
    patch(x,169,x+3,195,(31,29,66),3,2)
    patch(x+3,168,x+5,194,(60,54,111),4,2)
patch(0,164,256,168,(70,62,125),5,2)
patch(0,196,256,200,(32,29,64),3,2)
patch(0,201,55,256,(54,48,110),7,3)
for y in range(201,256):
    for x in range(55):
        r=max(abs(x-27)/27,abs(y-228)/27)
        if r>.8: pix[y,x,:3]*=1.16
patch(64,201,119,256,(115,111,112),7,2)
tex=bpy.data.images.new('SmellingSalts_Atlas_256',256,256,alpha=True)
tex.pixels.foreach_set(np.flipud(pix).flatten())
tex.filepath_raw=str(ASSET/'Textures/SmellingSalts_Atlas_256.png')
tex.file_format='PNG'
tex.save()
tex.pack()

mat=bpy.data.materials.new('PS1_SmellingSalts_Atlas')
mat.use_nodes=True
nodes=mat.node_tree.nodes
bs=nodes.get('Principled BSDF')
bs.inputs['Roughness'].default_value=1
bs.inputs['Metallic'].default_value=0
bs.inputs['Specular IOR Level'].default_value=.1
it=nodes.new('ShaderNodeTexImage');it.image=tex;it.interpolation='Closest';it.extension='EXTEND'
mat.node_tree.links.new(it.outputs['Color'],bs.inputs['Base Color'])
mat.node_tree.links.new(it.outputs['Color'],bs.inputs['Emission Color'])
bs.inputs['Emission Strength'].default_value=.12

def uv(x,y): return (x/256,1-y/256)
points=[(-.028,-.04),(.028,-.04),(.04,-.028),(.04,.028),(.028,.04),(-.028,.04),(-.04,.028),(-.04,-.028)]
bound=[0,50,64,114,128,178,192,242,256]
root=bpy.data.objects.new('PS1_Smelling_Salts',None);asset_col.objects.link(root)
root['asset_height_m']=.144
root['style']='PS1 / flat shading / nearest filtered 256px atlas'
root['front_axis']='Blender -Y; Unity +Z after FBX conversion'

def shell(name,rings,kind,pivot=0):
    verts=[];faces=[];coords=[]
    for z,scale in rings:
        verts += [(x*scale,y*scale,z-pivot) for x,y in points]
    for j in range(len(rings)-1):
        for k in range(8):
            faces.append((j*8+k,j*8+(k+1)%8,(j+1)*8+(k+1)%8,(j+1)*8+k))
            if kind=='body':
                y0=160*(1-rings[j][0]/.118)
                y1=160*(1-rings[j+1][0]/.118)
                a,b=bound[k]+.25,bound[k+1]-.25
            else:
                y0=199-(rings[j][0]-.116)/.028*35
                y1=199-(rings[j+1][0]-.116)/.028*35
                a,b=k*32+.25,(k+1)*32-.25
            coords.append([uv(a,y0),uv(b,y0),uv(b,y1),uv(a,y1)])
    faces.append(tuple(reversed(range(8))))
    coords.append([uv(91+x/.04*25,228+y/.04*25) for x,y in reversed(points)])
    faces.append(tuple((len(rings)-1)*8+k for k in range(8)))
    offset=27 if kind=='cap' else 91
    coords.append([uv(offset+x/.04*25,228+y/.04*25) for x,y in points])
    mesh=bpy.data.meshes.new(name+'_Mesh');mesh.from_pydata(verts,[],faces);mesh.update()
    ob=bpy.data.objects.new(name,mesh);asset_col.objects.link(ob)
    ob.parent=root;ob.location.z=pivot
    layer=mesh.uv_layers.new(name='UVMap')
    for poly,faceuv in zip(mesh.polygons,coords):
        poly.use_smooth=False
        for li,co in zip(poly.loop_indices,faceuv):layer.data[li].uv=co
    mesh.materials.append(mat)
    return ob

body=shell('Bottle_Body',[(0,.86),(.003,.96),(.008,1),(.100,1),(.105,.91),(.113,.72),(.116,.62),(.120,.62)],'body')
cap=shell('Screw_Cap',[(.116,.63),(.118,.67),(.139,.67),(.142,.65),(.144,.59)],'cap',.116)
cap['pivot']='Centre of cap base, suitable for lift/twist animation'
# Close the top as a slight inset for a clean octagonal silhouette.
for ob in [body,cap]:
    triang=ob.modifiers.new('Export Triangles','TRIANGULATE')
    bpy.context.view_layer.objects.active=ob
    bpy.ops.object.modifier_apply(modifier=triang.name)

# Export only the actual prop, with base-centred origin and metre-scale units.
bpy.ops.object.select_all(action='DESELECT')
for ob in [root,body,cap]:ob.select_set(True)
bpy.context.view_layer.objects.active=root
bpy.ops.export_scene.fbx(filepath=str(ASSET/'Models/PS1_Smelling_Salts.fbx'),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=False,add_leaf_bones=False,bake_anim=False,path_mode='COPY',embed_textures=True,mesh_smooth_type='FACE',use_mesh_modifiers=True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'Blender/PS1_Smelling_Salts.glb'),export_format='GLB',use_selection=True,export_yup=True,export_materials='EXPORT',export_extras=True)

stats={'height_m':.144,'width_m':.08,'depth_m':.08,'meshes':2,'triangles':sum(len(o.data.polygons) for o in [body,cap]),'texture':'256 x 256, nearest/point','cap_separate':True,'method':'Blender MCP execute_blender_code -> Blender MCP add-on dispatcher'}
(OUT/'Source/model_report.json').write_text(json.dumps(stats,indent=2),encoding='utf8')

# Studio preview: fully 3D copies, kept in their own non-exported collection.
asset_col.hide_render=True
def copy_prop(x,y,zangle,tilt=0):
    parent=bpy.data.objects.new('Preview_Prop',None);presentation.objects.link(parent)
    parent.location=(x,y,0);parent.rotation_euler=(tilt,0,zangle)
    for source in [body,cap]:
        c=source.copy();c.data=source.data;presentation.objects.link(c);c.parent=parent
    return parent
copy_prop(-.152,0,math.radians(-22))
copy_prop(-.051,0,0)
copy_prop(.050,0,math.pi)
copy_prop(.151,0,math.pi/2)

world=bpy.data.worlds.new('Charcoal Studio') if not scene.world else scene.world
scene.world=world;world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.075,.078,.095,1)
world.node_tree.nodes['Background'].inputs[1].default_value=.3

def area(name,location,energy,size):
    ld=bpy.data.lights.new(name,'AREA');ob=bpy.data.objects.new(name,ld);presentation.objects.link(ob)
    ob.location=location;ob.rotation_euler=(Vector((0,0,.07))-ob.location).to_track_quat('-Z','Y').to_euler();ld.energy=energy;ld.shape='DISK';ld.size=size
area('Large soft key',(-.3,-.4,.5),3,.5)
area('Soft fill',(.4,-.2,.22),1,.4)
area('Cap edge light',(0,.3,.38),2,.35)
camd=bpy.data.cameras.new('PresentationCamera');cam=bpy.data.objects.new('PresentationCamera',camd);presentation.objects.link(cam)
cam.location=(0,-.9,.26);target=Vector((0,0,.073))
cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();camd.type='ORTHO';camd.ortho_scale=.468;scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=24
scene.cycles.use_denoising=True
scene.render.resolution_x=1600;scene.render.resolution_y=760;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.render.film_transparent=False
scene.view_settings.view_transform='Standard'
scene.view_settings.look='None';scene.view_settings.exposure=0;scene.view_settings.gamma=1
scene.render.filepath=str(OUT/'Previews/PS1_Smelling_Salts_Turnaround.png')
bpy.ops.render.render(write_still=True)
# The saved editable file opens on the single asset in material preview.
presentation.hide_viewport=True
asset_col.hide_render=False
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);cap.select_set(True)
bpy.context.view_layer.objects.active=body
for screen in bpy.data.screens:
    for a in screen.areas:
        if a.type=='VIEW_3D':
            a.spaces.active.shading.type='MATERIAL'
            a.spaces.active.region_3d.view_distance=.28
            a.spaces.active.region_3d.view_location=(0,0,.072)
            a.spaces.active.region_3d.view_rotation=(Vector((.2,-.5,.19))-Vector((0,0,.072))).to_track_quat('Z','Y')
tex.filepath='//../Unity/Assets/SmellingSaltsPS1/Textures/SmellingSalts_Atlas_256.png'
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Blender/PS1_Smelling_Salts.blend'))
print('SMELLING_SALTS_BUILT',json.dumps(stats))

