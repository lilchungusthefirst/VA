import bpy, math, random, json, os
import numpy as np
from mathutils import Vector
from pathlib import Path
OUT=Path(os.environ.get('PS1_HELICOPTER_OUTPUT', bpy.path.abspath('//PS1_Rescue_Helicopter')))
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene; scene.unit_settings.system='METRIC'
random.seed(41); rng=np.random.default_rng(41)
colors=[(.55,.105,.095),(.78,.76,.77),(.12,.125,.19),(.36,.34,.40),(.09,.085,.11),(.36,.055,.055),(.60,.58,.63),(.22,.20,.23)]
names=['red','white','glass','metal','black','darkred','brightmetal','seam']
atlas=np.ones((256,256,4),dtype=np.float32)
for i,c in enumerate(colors):
    x=(i%4)*64;y=(i//4)*128
    coarse=np.repeat(np.repeat(rng.uniform(-.055,.055,(32,16)),4,0),4,1)
    fine=rng.uniform(-.022,.022,(128,64))
    tile=np.clip(np.array(c)[None,None,:]+(coarse+fine)[:,:,None],0,1)
    if i in (0,1,3,5,6):
        for _ in range(90):
            xx=random.randrange(62); yy=random.randrange(126)
            tile[yy:yy+random.randrange(1,4),xx:xx+random.randrange(1,4)]*=random.uniform(.45,.8)
    atlas[y:y+128,x:x+64,:3]=tile
img=bpy.data.images.new('Rescue_Pixel_Atlas',width=256,height=256,alpha=True)
img.pixels.foreach_set(atlas.flatten());img.filepath_raw=str(OUT/'Rescue_Pixel_Atlas.png');img.file_format='PNG';img.save();img.pack()
mat=bpy.data.materials.new('PS1_Rescue_Atlas');mat.use_nodes=True
bsdf=mat.node_tree.nodes.get('Principled BSDF');bsdf.inputs['Roughness'].default_value=1
tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=img;tex.interpolation='Closest'
mat.node_tree.links.new(tex.outputs['Color'],bsdf.inputs['Base Color'])
parts=[]
def mesh(name,verts,faces,kind='red',parent=None):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update()
    ob=bpy.data.objects.new(name,me);scene.collection.objects.link(ob);parts.append(ob);me.materials.append(mat)
    uv=me.uv_layers.new(name='UVMap')
    for p in me.polygons:
        k=kind[p.index] if isinstance(kind,list) else kind;i=names.index(k)
        ax=sorted(range(3),key=lambda a:abs(p.normal[a]))[:2]
        coords=[me.vertices[me.loops[l].vertex_index].co for l in p.loop_indices]
        lo=[min(v[a] for v in coords) for a in ax];hi=[max(v[a] for v in coords) for a in ax]
        span=[min(.93,max(.12,(hi[j]-lo[j])*.35)) for j in range(2)]
        start=[random.uniform(.03,.97-s) for s in span]
        for l,v in zip(p.loop_indices,coords):
            q=[start[j]+span[j]*(v[ax[j]]-lo[j])/max(hi[j]-lo[j],.0001) for j in range(2)]
            uv.data[l].uv=((i%4+q[0])/4,(i//4+q[1])/2)
    if parent:ob.parent=parent
    return ob
BF=[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)]
def box(name,c,d,kind='red',parent=None):
    v=[(c[0]+x*d[0]/2,c[1]+y*d[1]/2,c[2]+z*d[2]/2) for x,y,z in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]]
    return mesh(name,v,BF,kind,parent)
def rod(name,a,b,r,kind='metal',sides=8,parent=None,r2=None):
    a=Vector(a);b=Vector(b);axis=(b-a).normalized();u=axis.cross(Vector((0,0,1)))
    if u.length<.01:u=axis.cross(Vector((0,1,0)))
    u.normalize();v=axis.cross(u)
    vv=[tuple(p+(u*math.cos(i*2*math.pi/sides)+v*math.sin(i*2*math.pi/sides))*rr) for p,rr in [(a,r),(b,r if r2 is None else r2)] for i in range(sides)]
    ff=[tuple(reversed(range(sides))),tuple(range(sides,sides*2))]+[(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)]
    return mesh(name,vv,ff,kind,parent)
root=bpy.data.objects.new('PS1_Rescue_Helicopter',None);scene.collection.objects.link(root)
root['Description']='Intact Swiss rescue helicopter reconstructed from supplied PS1 reference';root['Scale']='metres'
def loft(name,sections,kinds):
    vv=[]
    for x,w,bot,shoulder,top in sections:
        vv.extend([(x,-w*.72,top),(x,w*.72,top),(x,w,shoulder),(x,w,1.28),(x,w*.88,bot+.12),(x,w*.6,bot),(x,-w*.6,bot),(x,-w*.88,bot+.12),(x,-w,1.28),(x,-w,shoulder)])
    ff=[tuple(reversed(range(10)))];ks=['red']
    for r in range(len(sections)-1):
        for j in range(10):
            ff.append((r*10+j,r*10+(j+1)%10,(r+1)*10+(j+1)%10,(r+1)*10+j));ks.append('white' if j in [3,4,5,6,7] or (r==2 and j in [0,1,9]) else kinds[r])
    ff.append(tuple(range((len(sections)-1)*10,len(sections)*10)));ks.append('red')
    return mesh(name,vv,ff,ks,root)
loft('Faceted_Fuselage',[(-3.4,.48,.98,1.36,1.43),(-3.12,.81,.83,1.56,1.70),(-1.85,1.02,.78,2.32,2.55),(-.25,1.06,.78,2.35,2.59),(1.05,.91,.90,2.16,2.40),(1.95,.49,1.27,1.65,1.92)],['red','red','red','red','red'])
# Dark cockpit glazing, separated by broad red/white metal frames.
for s in [-1,1]:
    mesh('Windscreen_'+str(s),[(-3.03,s*.055,1.79),(-3.03,s*.54,1.79),(-1.94,s*.685,2.514),(-1.94,s*.055,2.514)],[(0,1,2,3)] if s<0 else [(3,2,1,0)],'glass',root)
    mesh('Pilot_Side_Window_'+str(s),[(-2.94,s*.846,1.67),(-1.82,s*1.034,1.67),(-1.82,s*1.034,2.31),(-2.12,s*.985,2.24)],[(0,1,2,3)] if s>0 else [(3,2,1,0)],'glass',root)
    mesh('Cabin_Window_'+str(s),[(-1.61,s*1.042,1.68),(-.70,s*1.065,1.68),(-.70,s*1.065,2.30),(-1.61,s*1.042,2.30)],[(0,1,2,3)] if s>0 else [(3,2,1,0)],'glass',root)
    mesh('Rear_Narrow_Window_'+str(s),[(-.52,s*1.073,1.69),(-.28,s*1.073,1.69),(-.28,s*1.073,2.25),(-.52,s*1.073,2.25)],[(0,1,2,3)] if s>0 else [(3,2,1,0)],'glass',root)
    # Doors follow the changing cabin side width, seams remain surface-mounted.
    for x in [-1.72,-.61]:
        y=(1.02+(x+1.85)/1.6*.04)*s
        rod('Door_Vertical_Seam',(x,y*1.013,1.05),(x,y*1.013,2.34),.012,'seam',4,root)
    rod('Door_Lower_Seam',(-1.72,s*1.01,1.06),(-.61,s*1.035,1.06),.012,'seam',4,root)
    box('Door_Handle',(-.78,s*1.079,1.55),(.14,.028,.043),'black',root)
    # Cross surface follows rear cabin taper in X; 12-point silhouette, no overlap seams.
    cx=.49;cz=1.73;u=.16
    outline=[(-u,3*u),(u,3*u),(u,u),(3*u,u),(3*u,-u),(u,-u),(u,-3*u),(-u,-3*u),(-u,-u),(-3*u,-u),(-3*u,u),(-u,u)]
    vv=[(cx+dx,s*(1.06-(cx+dx+.25)/1.3*.15+.018),cz+dz) for dx,dz in outline]
    mesh('Swiss_Cross_'+str(s),vv,[tuple(range(12))] if s<0 else [tuple(reversed(range(12)))],'white',root)
    mesh('Nose_Intake_'+str(s),[(-3.29,s*.50,1.01),(-3.12,s*.76,1.00),(-2.70,s*.84,1.09),(-2.70,s*.87,1.29),(-3.15,s*.80,1.27)],[(0,1,2,3,4)] if s>0 else [(4,3,2,1,0)],'black',root)
mesh('Front_Nose_Intake',[(-3.412,-.32,1.07),(-3.412,.32,1.07),(-3.412,.38,1.25),(-3.412,-.38,1.25)],[(0,1,2,3)],'black',root)
# Raised turbine cowling and pale gearbox, angular like the reference.
box('Turbine_Cowling',(-.38,0,2.64),(1.8,1.16,.49),'red',root)
box('Gearbox_White',(-.45,0,2.78),(.75,1.20,.48),'white',root)
for s in [-1,1]:
    rod('Turbine_Exhaust',(.61,s*.48,2.63),(1.05,s*.48,2.65),.19,'darkred',8,root,r2=.15)
    rod('Exhaust_Dark_Opening',(1.051,s*.48,2.65),(1.057,s*.48,2.65),.12,'black',8,root)
    box('Upper_Air_Intake',(-1.43,s*.37,2.67),(.44,.38,.14),'black',root)
# Tapered octagonal tail boom with reference white bands.
tail=[(1.1,.64,1.84),(1.9,.49,1.89),(2.55,.34,1.96),(3.18,.28,2.01),(3.85,.235,2.04),(4.50,.19,2.07),(5.65,.145,2.12)]
vv=[]
for x,r,z in tail:
    vv.extend((x,math.cos(i*math.pi/4)*r,z+math.sin(i*math.pi/4)*r) for i in range(8))
ff=[];kk=[]
for j in range(len(tail)-1):
    for i in range(8):ff.append((j*8+i,j*8+(i+1)%8,(j+1)*8+(i+1)%8,(j+1)*8+i));kk.append('white' if j in [2,4] else 'red')
mesh('Tapered_Tail_Boom',vv,ff,kk,root)
def fin(name,profile,thickness,kind):
    n=len(profile);v=[(x,y,z) for y in [-thickness/2,thickness/2] for x,z in profile]
    f=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return mesh(name,v,f,kind,root)
fin('Upper_Tail_Fin',[(5.37,2.43),(5.91,2.42),(6.34,3.97),(5.91,3.97)],.18,'red')
fin('Fin_White_Trailing_Stripe',[(5.78,2.45),(5.92,2.45),(6.34,3.97),(6.14,3.97)],.191,'white')
fin('Lower_Tail_Fin',[(5.39,1.79),(5.97,1.80),(6.10,1.05),(5.67,1.05)],.18,'red')
fin('Lower_Fin_White_Stripe',[(5.83,1.79),(5.98,1.79),(6.10,1.05),(5.94,1.05)],.19,'white')
for s in [-1,1]:
    mesh('Fin_Dark_Panel_'+str(s),[(5.79,s*.101,2.95),(6.00,s*.101,2.95),(6.15,s*.101,3.43),(5.96,s*.101,3.43)],[(0,1,2,3)] if s<0 else [(3,2,1,0)],'glass',root)
box('Horizontal_Tailplane',(4.91,0,1.95),(.52,2.17,.12),'red',root)
for s in [-1,1]:box('Tailplane_Endplate',(4.92,s*1.07,1.97),(.62,.09,.35),'red',root)
# Fenestron: real open annulus, with separate spinning rotor inside.
center=Vector((5.69,0,2.13));v=[];n=12
for y,r in [(-.22,.53),(-.22,.36),(.22,.53),(.22,.36)]:
    v.extend(tuple(center+Vector((math.cos(i*2*math.pi/n)*r,y,math.sin(i*2*math.pi/n)*r))) for i in range(n))
f=[];k=[]
for i in range(n):
    j=(i+1)%n
    for a,b,kind in [(0,12,'white'),(24,36,'white'),(0,24,'red'),(12,36,'black')]:f.append((a+i,a+j,b+j,b+i));k.append(kind)
mesh('Tail_Rotor_Duct',v,f,k,root)
tailrot=bpy.data.objects.new('TailRotor_Pivot',None);scene.collection.objects.link(tailrot);tailrot.parent=root;tailrot.location=center
rod('Tail_Rotor_Hub',(0,-.25,0),(0,.25,0),.11,'metal',8,tailrot)
for i in range(8):
    a=i*math.pi/4;pts=[]
    for r,t in [(.09,-.03),(.34,-.045),(.34,.055),(.09,.055)]:pts.append((math.cos(a)*r-math.sin(a)*t,-.025,math.sin(a)*r+math.cos(a)*t))
    pts+= [(x,y+.035,z) for x,y,z in pts]
    ob=mesh('TailRotor_Blade_%02d'%i,pts,BF,'metal',tailrot)
# Landing runners, turned-up front ends and four diagonal support struts.
for s in [-1,1]:
    coords=[(-3.02,s*1.25,.39),(-2.82,s*1.25,.22),(-2.56,s*1.25,.18),(1.35,s*1.25,.18),(1.58,s*1.25,.26)]
    for j in range(len(coords)-1):rod('Skid_'+str(s)+'_'+str(j),coords[j],coords[j+1],.095,'metal',6,root)
    for x in [-1.84,.72]:
        rod('Skid_Strut',(x,s*.73,.99),(x+.16,s*1.25,.25),.082,'brightmetal',6,root)
# Four separate blades parented to a centered animation pivot.
rod('Rotor_Mast',(-.49,0,2.97),(-.49,0,3.57),.095,'black',8,root)
for s in [-1,1]:rod('Mast_Brace',(-.49,s*.25,2.98),(-.49,s*.14,3.47),.04,'metal',6,root)
rot=bpy.data.objects.new('MainRotor_Pivot',None);scene.collection.objects.link(rot);rot.parent=root;rot.location=(-.49,0,3.58)
rod('MainRotor_Hub',(0,0,-.07),(0,0,.08),.28,'metal',10,rot)
for i in range(4):
    a=math.radians(25)+i*math.pi/2
    profile=[(.21,-.10),(.61,-.17),(5.45,-.22),(5.57,.08),(.63,.11)]
    pts=[(math.cos(a)*r-math.sin(a)*t,math.sin(a)*r+math.cos(a)*t,z) for z in [-.023,.023] for r,t in profile]
    nn=len(profile);fs=[tuple(reversed(range(nn))),tuple(range(nn,2*nn))]+[(j,(j+1)%nn,(j+1)%nn+nn,j+nn) for j in range(nn)]
    mesh('MainRotor_Blade_%d'%(i+1),pts,fs,'metal',rot)
# Recalculate normals consistently; preserve faceted shading.
for ob in parts:
    bpy.context.view_layer.objects.active=ob;ob.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT');ob.select_set(False)
# Merge static pieces into three efficient meshes while preserving rotor pivots.
joined=[]
groups=[(par,label,[o for o in parts if o.parent==par]) for par,label in [(root,'Helicopter_Body'),(rot,'MainRotor_Mesh'),(tailrot,'TailRotor_Mesh')]]
for par,label,objects in groups:
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();o=bpy.context.object;o.name=label;joined.append(o)
parts=joined
for ob in parts:
    if ob.data.validate(verbose=True):raise RuntimeError('Invalid mesh repaired: '+ob.name)
# Model exports: hierarchy and rotor pivots retained.
bpy.ops.object.select_all(action='DESELECT')
for ob in [root,rot,tailrot]+parts:ob.select_set(True)
bpy.context.view_layer.objects.active=root
bpy.ops.export_scene.fbx(filepath=str(OUT/'PS1_Rescue_Helicopter.fbx'),use_selection=True,object_types={'MESH','EMPTY'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False,path_mode='COPY',embed_textures=True)
bpy.ops.export_scene.gltf(filepath=str(OUT/'PS1_Rescue_Helicopter.glb'),use_selection=True,export_format='GLB')
stats={'triangles':sum(sum(len(p.vertices)-2 for p in ob.data.polygons) for ob in parts),'mesh_objects':len(parts),'atlas':'256x256','rotor_pivots':['MainRotor_Pivot','TailRotor_Pivot'],'units':'metres'}
(OUT/'Model_Stats.json').write_text(json.dumps(stats,indent=2))
# Actual model render for visual verification.
scene.render.engine='CYCLES';scene.cycles.samples=24
scene.world.color=(.16,.16,.16)
def area(name,loc,power,size):
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size;o=bpy.data.objects.new(name,d);scene.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,1.6))-o.location).to_track_quat('-Z','Y').to_euler()
area('Key',(-5,-8,10),1500,9);area('Fill',(-1,6,7),1100,8);area('Rim',(6,3,9),1800,7)
camdata=bpy.data.cameras.new('PreviewCamera');cam=bpy.data.objects.new('PreviewCamera',camdata);scene.collection.objects.link(cam);scene.camera=cam;camdata.type='ORTHO';camdata.ortho_scale=13.2
scene.render.resolution_x=1200;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.film_transparent=True
scene.view_settings.view_transform='Standard'
for label,loc in [('Front',(-11,-14,7)),('Rear',(12,13,6)),('Side',(0,-17,3.4))]:
    cam.location=loc;cam.rotation_euler=(Vector((.7,0,1.9))-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(OUT/('Preview_'+label+'.png'));bpy.ops.render.render(write_still=True)
cam.location=(-11,-14,7);cam.rotation_euler=(Vector((.7,0,1.9))-cam.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'PS1_Rescue_Helicopter.blend'))
print('RESCUE_HELICOPTER_COMPLETE',json.dumps(stats))
