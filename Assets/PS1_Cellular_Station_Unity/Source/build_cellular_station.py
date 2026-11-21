import bpy, math, random, os, json
import numpy as np
from pathlib import Path
from mathutils import Vector

OUT=Path(os.environ.get('PS1_CELLULAR_OUTPUT',bpy.path.abspath('//PS1_Cellular_Station')))
OUT.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system='METRIC'; sc.unit_settings.scale_length=1
random.seed(276); rng=np.random.default_rng(276)
groups={}; current='Building'; mats=[]

# A 256-pixel shared atlas: pigment, frost, rust, concrete and old steel.
palette=[(.45,.422,.403),(.24,.24,.265),(.45,.095,.073),(.65,.64,.64),
         (.72,.73,.79),(.24,.25,.28),(.08,.092,.12),(.55,.40,.09),
         (.40,.36,.31),(.34,.35,.38),(.13,.14,.16),(.59,.57,.51),
         (.41,.39,.38),(.25,.14,.10),(.58,.59,.62),(.70,.11,.07)]
atlas=np.ones((256,256,4),np.float32)
for k,col in enumerate(palette):
    tile=np.clip(np.array(col)+rng.normal(0,.027,(64,64,1)),0,1)
    for j in range(200):
        x,y=random.randrange(64),random.randrange(64)
        w,h=random.randrange(1,6),random.randrange(1,5)
        tint=np.array(col)*random.uniform(.65,1.22)
        if k in [2,3,5,9,14] and j%4==0:tint=np.array([.28,.22,.19])*random.uniform(.7,1.4)
        tile[y:y+h,x:x+w]=np.clip(tint,0,1)
    if k in [0,8,12]:
        for y in range(0,64,16):
            tile[y:y+1]*=.69
            for x in range((y//16%2)*16,64,32):tile[y:y+16,x:x+1]*=.72
        for j in range(13):
            x=random.randrange(64);y=random.randrange(32);tile[y:y+random.randrange(4,22),x:x+2]*=.79
    if k==4:tile=np.clip(tile,.55,.88)
    yy,xx=divmod(k,4);atlas[yy*64:yy*64+64,xx*64:xx*64+64,:3]=tile

def texture_image(name,pixels):
    h,w=pixels.shape[:2]; im=bpy.data.images.new(name,width=w,height=h,alpha=True)
    im.pixels.foreach_set(np.flipud(pixels).ravel());im.filepath_raw=str(OUT/(name+'.png'));im.file_format='PNG';im.save();im.pack();return im
def material(name,color=None,image=None,emission=0):
    ma=bpy.data.materials.new(name);ma.use_nodes=True;p=ma.node_tree.nodes.get('Principled BSDF')
    p.inputs['Roughness'].default_value=.93
    if image:
        n=ma.node_tree.nodes.new('ShaderNodeTexImage');n.image=image;n.interpolation='Closest';ma.node_tree.links.new(n.outputs['Color'],p.inputs['Base Color'])
    else:p.inputs['Base Color'].default_value=(*color,1)
    if emission:
        p.inputs['Emission Color'].default_value=(*color,1);p.inputs['Emission Strength'].default_value=emission
    mats.append(ma);return ma
atlasmat=material('PS1_Station_Atlas',image=texture_image('Station_Atlas_256',atlas))
pad=np.ones((128,128,4),np.float32);pad[:,:,:3]=np.clip(np.array([.235,.24,.27])+rng.normal(0,.017,(128,128,1)),0,1)
yy,xx=np.mgrid[0:128,0:128];rr=np.sqrt((xx-63.5)**2+(yy-63.5)**2)
mask=((rr>46)&(rr<50))|((xx>=47)&(xx<=53)&(yy>=40)&(yy<=87))|((xx>=74)&(xx<=80)&(yy>=40)&(yy<=87))|((xx>=47)&(xx<=80)&(yy>=60)&(yy<=67))
pad[mask,:3]=(.68,.53,.16)
pad[:3,:,:3]=(.46,.45,.43);pad[-3:,:,:3]=(.46,.45,.43);pad[:,:3,:3]=(.46,.45,.43);pad[:,-3:,:3]=(.46,.45,.43)
for j in range(420):
    x,y=random.randrange(128),random.randrange(128);pad[y:y+random.randrange(1,3),x:x+random.randrange(1,4),:3]*=random.uniform(.62,1.16)
for y in [4,123]:
    for x in range(6,124,12):pad[y:y+1,x:x+1,:3]=(.14,.14,.15)
padmat=material('PS1_Helipad_Marking',image=texture_image('Helipad_Marking_128',pad))
redmat=material('Beacon_Red_Emission',(.88,.015,.008),emission=2.5)
lampmat=material('Door_Lamp_Warm_Emission',(.95,.72,.30),emission=2)

def finish(o,k=0,ma=None):
    o.data.materials.append(ma or atlasmat)
    uv=o.data.uv_layers.active or o.data.uv_layers.new(name='UVMap')
    for f in o.data.polygons:
        axes=sorted(range(3),key=lambda i:abs(f.normal[i]))[:2]
        coords=[o.data.vertices[o.data.loops[li].vertex_index].co for li in f.loop_indices]
        mins=[min(v[a] for v in coords) for a in axes];spans=[max(v[a] for v in coords)-mins[i] for i,a in enumerate(axes)]
        for li,v in zip(f.loop_indices,coords):
            u=(v[axes[0]]-mins[0])/max(spans[0],1e-5);w=(v[axes[1]]-mins[1])/max(spans[1],1e-5)
            uv.data[li].uv=((k%4*64+1+62*u)/256,1-(k//4*64+63-62*w)/256)
    groups.setdefault(current,[]).append(o);return o
def box(name,loc,size,k=0,ma=None):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.name=name;o.scale=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);return finish(o,k,ma)
def mesh(name,verts,faces,k=0,ma=None):
    me=bpy.data.meshes.new(name);me.from_pydata(verts,[],faces);me.update();o=bpy.data.objects.new(name,me);sc.collection.objects.link(o);return finish(o,k,ma)
def beam(name,a,b,width=.08,k=9,depth=None):
    a,b=Vector(a),Vector(b);o=box(name,(a+b)*.5,(width,depth or width,(b-a).length),k);o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o
def cyl(name,a,b,r,k=9,n=6,ma=None,r2=None):
    a,b=Vector(a),Vector(b);d=b-a
    bpy.ops.mesh.primitive_cone_add(vertices=n,radius1=r,radius2=r if r2 is None else r2,depth=d.length,location=(a+b)*.5)
    o=bpy.context.object;o.name=name;o.rotation_euler=d.to_track_quat('Z','Y').to_euler();return finish(o,k,ma)
def snow_patch(name,x,y,z,rx,ry,h=.16,n=12):
    angles=[2*math.pi*i/n for i in range(n)];v=[]
    for ring,zz in [(1,0),(.82,h*.6),(.35,h)]:
        for a in angles:
            s=random.uniform(.88,1.08);v.append((x+math.cos(a)*rx*ring*s,y+math.sin(a)*ry*ring*s,z+zz+random.uniform(-.025,.025)))
    v.append((x,y,z+h));faces=[]
    for r in range(2):
        for i in range(n):faces.append((r*n+i,r*n+(i+1)%n,(r+1)*n+(i+1)%n,(r+1)*n+i))
    for i in range(n):faces.append((2*n+i,2*n+(i+1)%n,3*n))
    return mesh(name,v,faces,4)
def rail(name,a,b,height=.82,spacing=1.0,k=3):
    a,b=Vector(a),Vector(b);L=(b-a).length;n=max(1,math.ceil(L/spacing))
    for j in range(n+1):
        p=a.lerp(b,j/n);beam(name+'_post',p,p+Vector((0,0,height)),.06,k)
    for h in [height*.48,height]:beam(name+'_bar',a+Vector((0,0,h)),b+Vector((0,0,h)),.055,k)
def beacon(x,y,z,large=False):
    global current
    old=current;current='Beacon_Housings';r=.12 if large else .09
    box('Beacon_Base',(x,y,z+.035),(r*2.5,r*2.5,.07),1)
    current='Beacon_Lenses';cyl('Red_Lens',(x,y,z+.07),(x,y,z+(.4 if large else .23)),r,n=6,ma=redmat)
    current='Beacon_Housings';cyl('Beacon_Cap',(x,y,z+(.4 if large else .23)),(x,y,z+(.43 if large else .25)),r*1.15,k=2)
    current=old

# Ground and service hut. Front faces -Y, metre scale.
current='Ground_Snow';box('Concrete_Foundation',(0,0,-.13),(13.4,12.0,.26),8)
box('Snow_Ground',(0,0,-.015),(13.5,12.1,.08),4)
for i in range(38):
    x=random.uniform(-6.4,6.4);y=random.choice([-5.8,5.8]) if i<20 else random.uniform(-5.7,5.7)
    if i>=20:x=random.choice([-6.4,6.4])
    snow_patch('Snow_Drift',x,y,.02,random.uniform(.35,.9),random.uniform(.25,.65),random.uniform(.08,.22),8)
current='Building'
box('Hut_Structure',(0,0,1.78),(8.4,8.0,3.56),0)
# Subdivided facade tiles retain a deliberately small and visible texel scale.
for side in [-1,1]:
    for ix in range(7):
        for iz in range(3):box('Concrete_Facade',( -3.6+ix*1.2,side*4.015,.6+iz*1.14),(1.196,.032,1.136),random.choice([0,0,0,12]))
    for iy in range(7):
        for iz in range(3):box('Side_Concrete',(side*4.215,-3.43+iy*1.143,.6+iz*1.14),(.032,1.139,1.136),random.choice([0,0,12]))
box('Roof_Fascia',(0,0,3.57),(8.78,8.4,.24),1)
box('Roof_Deck',(0,0,3.71),(8.68,8.3,.08),8)
current='Roof_Snow'
for x in [-4.22,4.22]:
    for y in np.linspace(-3.85,3.85,14):snow_patch('Snow_Roof_Edge',x,y,3.73,.30,.42,.17,8)
for y in [-4.04,4.04]:
    for x in np.linspace(-3.95,3.95,15):snow_patch('Snow_Roof_Edge',x,y,3.73,.41,.26,.16,8)
for i in range(14):snow_patch('Roof_Snow_Patch',random.uniform(-3.5,3.5),random.uniform(-3.4,3.4),3.77,.7,.55,.08,8)
current='Building_Details'
box('Door_Frame',(0,-4.09,1.2),(1.25,.15,2.42),1)
current='Door';box('Red_Steel_Door',(0,-4.18,1.16),(1.08,.09,2.23),2)
box('Door_Inset',(-.19,-4.235,1.65),(.23,.025,.58),10)
beam('Door_Window_Divider',(-.19,-4.255,1.38),(-.19,-4.255,1.91),.018,9)
box('Door_Handle',(.35,-4.27,1.11),(.06,.045,.18),3)
for z in [.35,1.94]:box('Door_Hinge',(-.51,-4.25,z),(.075,.06,.15),9)
current='Building_Details'
box('Lamp_Frame',(0,-4.15,2.79),(1.02,.19,.43),1)
box('Lamp_Glow',(0,-4.255,2.79),(.81,.035,.23),ma=lampmat)
def window(x,y,z,side=False):
    if not side:
        box('Window_Shadow',(x,y,z),(1.18,.08,1.25),10)
        for dx in [-.58,0,.58]:box('Window_Frame',(x+dx,y-.055,z),(.065,.08,1.24),9)
        for dz in [-.61,0,.61]:box('Window_Frame',(x,y-.055,z+dz),(1.2,.08,.065),9)
        box('Window_Sill',(x,y-.13,z-.66),(1.4,.24,.1),12)
    else:
        box('Side_Window_Shadow',(x,y,z),(.08,1.12,1.22),10)
        for dy in [-.55,0,.55]:box('Side_Window_Frame',(x+.055,y+dy,z),(.08,.06,1.22),9)
        for dz in [-.60,0,.60]:box('Side_Window_Frame',(x+.055,y,z+dz),(.08,1.14,.06),9)
window(-2.7,-4.11,1.95);window(2.65,-4.11,1.95);window(4.29,1.3,1.95,True)
for x,y,z,side in [(-1.65,-4.12,2.80,False),(1.67,-4.12,2.7,False),(4.3,-2.35,2.6,True)]:
    box('Vent_Box',(x,y,z),(.58,.16,.4) if not side else (.16,.58,.4),3)
    for k in range(4):box('Vent_Slat',(x,y-.095,z-.12+k*.08) if not side else (x+.095,y,z-.12+k*.08),(.46,.025,.027) if not side else (.025,.46,.027),1)
# Rear electrical cabinets, external conduit, rusted sill detail.
for x in [1.3,2.18,3.05]:
    box('Rear_Electrical_Cabinet',(x,4.11,2.4),(.65,.22,.85),14)
    box('Cabinet_Inset',(x,4.235,2.4),(.48,.025,.65),3)
    for z in [2.26,2.37,2.48]:box('Cabinet_Slots',(x,4.26,z),(.20,.02,.035),1)
    beam('Conduit',(x,4.12,1.2),(x,4.12,1.97),.047,9)
beam('Rear_Pipe',(-3.5,4.12,.55),(3.3,4.12,.55),.065,9)
beam('Rear_Pipe_Up',(-3.5,4.12,.55),(-3.5,4.12,3.5),.065,9)
box('Warning_Plate',(2.7,-4.13,.94),(.48,.035,.25),11)
for x in [2.55,2.65,2.75,2.85]:box('Warning_Letter',(x,-4.155,.95),(.035,.01,.055),1)
current='Ground_Snow'
for x in [-4.32,4.32]:
    for y in np.linspace(-3.8,3.8,12):snow_patch('Snow_Hut_Base',x,y,.05,.3,.49,.13,8)
for x in np.linspace(-4,4,15):
    if abs(x)>.8:snow_patch('Snow_Hut_Base',x,-4.14,.04,.4,.3,.13,8)

# Front raised helipad. Side access walkway leaves a genuine opening in rails.
current='Helipad_Structure'
px,py,pz=-.65,-1.4,4.83;pw,pd=6.15,5.15
for x in [px-pw/2+.17,px+pw/2-.17]:
    for y in [py-pd/2+.17,py+pd/2-.17]:beam('Pad_Support',(x,y,3.75),(x,y,pz),.18,1)
box('Helipad_Underframe',(px,py,pz-.12),(pw+.12,pd+.12,.27),9)
box('Helipad_Deck',(px,py,pz+.035),(pw,pd,.08),5)
o=mesh('Helipad_H',[(px-pw/2,py-pd/2,pz+.078),(px+pw/2,py-pd/2,pz+.078),(px+pw/2,py+pd/2,pz+.078),(px-pw/2,py+pd/2,pz+.078)],[(0,1,2,3)],ma=padmat)
for l,uv in zip(o.data.uv_layers.active.data,[(0,0),(1,0),(1,1),(0,1)]):l.uv=uv
for y in [py-pd/2,py+pd/2]:box('Pad_Edge_Rim',(px,y,pz+.1),(pw+.16,.1,.12),3)
for x in [px-pw/2,px+pw/2]:box('Pad_Edge_Rim',(x,py,pz+.1),(.1,pd,.12),3)
current='Helipad_Rails'
x0,x1=px-pw/2,px+pw/2;y0,y1=py-pd/2,py+pd/2
rail('Pad_Front_Rail',(x0,y0,pz+.15),(x1,y0,pz+.15),.66)
rail('Pad_Left_Rail',(x0,y0,pz+.15),(x0,y1,pz+.15),.66)
rail('Pad_Back_Rail',(x0,y1,pz+.15),(x1,y1,pz+.15),.66)
rail('Pad_Right_Rail',(x1,y0,pz+.15),(x1,y1-1.3,pz+.15),.66)
for x in [x0+.10,x1-.10]:
    for y in [y0+.10,y1-.10]:beacon(x,y,pz+.19)
current='Walkway'
# 1.4 metre clear walkway joins stair landing to pad at rear-right opening.
box('Connecting_Walkway',((x1+5.7)/2,.55,pz-.055),(5.7-x1,1.35,.26),5)
for x in [4.4,5.55]:beam('Walkway_Leg',(x,.98,.05),(x,.98,pz-.15),.16,1)
rail('Walkway_Back',(x1,1.225,pz+.075),(5.65,1.225,pz+.075),.85)
rail('Walkway_Front',(x1,-.125,pz+.075),(4.35,-.125,pz+.075),.85)
rail('Landing_Right',(5.7,-.125,pz+.075),(5.7,1.225,pz+.075),.85)
current='Stairs'
# Stair rises front-to-back outside the right wall, reaching the pad landing.
sx=5.05;sw=1.38;start=-5.55;end=-.13;top=pz+.075;count=27
for i in range(count):
    ya=start+(end-start)*i/count;yb=start+(end-start)*(i+1)/count;z=top*(i+1)/count
    box('Stair_Tread',(sx,(ya+yb)/2,z-.07),(sw,yb-ya+.018,.14),9)
    box('Tread_Nosing',(sx,ya-.012,z-.012),(sw+.03,.045,.045),3)
    if i%5==0:box('Stair_Snow',(sx+.37,(ya+yb)/2,z+.009),(.42,.11,.025),4)
for x in [sx-sw/2+.07,sx+sw/2-.07]:beam('Stair_Stringer',(x,start,-.02),(x,end,top-.15),.18,1)
for x in [sx-sw/2,sx+sw/2]:rail('Stair_Railing',(x,start,top/count),(x,end,top),.88,1.25)
current='Roof_Service_Rails'
rail('Rear_Roof_Rail',(-4.25,3.9,3.81),(4.1,3.9,3.81),.75)
rail('Rear_Left_Roof_Rail',(-4.25,1.6,3.81),(-4.25,3.9,3.81),.75)

# Tapered four-legged cellular lattice tower with alternating paint bands.
current='Tower_Footings';tx,ty=0,2.25;tz=4.08
for x in [-1.27,1.27]:
    for y in [-1.27,1.27]:
        box('Concrete_Tower_Foot',(tx+x,ty+y,3.99),(.63,.63,.49),12)
        box('Tower_Base_Plate',(tx+x,ty+y,4.25),(.49,.49,.07),9)
current='Tower_Lattice'
levels=[4.27,5.9,7.55,9.2,10.85,12.5,14.15,15.30]
widths=[1.27,1.12,.97,.82,.69,.57,.48,.43]
corners=[(-1,-1),(1,-1),(1,1),(-1,1)]
for b in range(len(levels)-1):
    z0,z1=levels[b:b+2];w0,w1=widths[b:b+2];k=2 if b%2==0 else 3
    pts0=[(tx+x*w0,ty+y*w0,z0) for x,y in corners];pts1=[(tx+x*w1,ty+y*w1,z1) for x,y in corners]
    for j in range(4):
        n=(j+1)%4
        beam('Tower_Leg',pts0[j],pts1[j],.105,k)
        beam('Tower_Crossbrace',pts0[j],pts1[n],.085,k)
        beam('Tower_Crossbrace',pts0[n],pts1[j],.085,k)
        beam('Tower_Horizontal',pts0[j],pts0[n],.095,k)
        # Square bolted junction plates at each level.
        box('Tower_Joint',pts0[j],(.17,.17,.18),k)
current='Tower_Cables'
for x in [-.09,.03,.15]:beam('Coax_Cable',(x,ty+.44,4.3),(x,ty+.44,15.35),.028,10)
# Low-poly maintenance ladder within the rear of the frame.
for x in [-.21,.21]:beam('Ladder_Upright',(x,ty+.33,4.3),(x,ty+.33,15.35),.035,9)
for z in np.arange(4.5,15.3,.32):beam('Ladder_Rung',(-.21,ty+.33,z),(.21,ty+.33,z),.028,9)
current='Antenna_Array'
for z in [14.78,15.52]:
    for i in range(8):
        a=i*math.tau/8;b=(i+1)*math.tau/8
        beam('Antenna_Ring',(tx+1.23*math.cos(a),ty+1.23*math.sin(a),z),(tx+1.23*math.cos(b),ty+1.23*math.sin(b),z),.065,9)
    for i in range(4):
        a=i*math.tau/4;beam('Antenna_Outrigger',(tx,ty,z),(tx+1.45*math.cos(a),ty+1.45*math.sin(a),z),.075,2)
for i in range(6):
    a=i*math.tau/6+math.pi/6;x=tx+1.50*math.cos(a);y=ty+1.50*math.sin(a)
    o=box('Sector_Panel_Antenna',(x,y,15.35),(.27,.22,1.55),11);o.rotation_euler[2]=a
    o=box('Antenna_Face',(x+math.cos(a)*.12,y+math.sin(a)*.12,15.35),(.035,.28,1.43),3);o.rotation_euler[2]=a
    beam('Panel_Mount',(tx+math.cos(a)*1.1,ty+math.sin(a)*1.1,15.15),(x,y,15.15),.06,9)
cyl('Beacon_Mast',(tx,ty,15.3),(tx,ty,16.80),.065,9)
beacon(tx,ty,16.8,True)
# Parabolic microwave dish: actual concave low-poly surface, not a flat disc.
current='Microwave_Dish';dx,dy,dz=1.0,ty-.27,13.15
v=[(dx,dy,dz)];n=12
for r in [.21,.43]:
    for i in range(n):
        a=math.tau*i/n;v.append((dx+r*math.cos(a),dy-.19*(r/.43)**2,dz+r*math.sin(a)))
faces=[]
for i in range(n):faces.append((0,1+i,1+(i+1)%n));faces.append((1+i,13+i,13+(i+1)%n,1+(i+1)%n))
mesh('Dish_Reflector',v,faces,11)
for i in range(3):
    a=math.tau*i/3;beam('Dish_Feed_Strut',(dx+.37*math.cos(a),dy-.15,dz+.37*math.sin(a)),(dx,dy-.43,dz),.022,9)
cyl('Dish_Feed',(dx,dy-.39,dz),(dx,dy-.53,dz),.055,1)
beam('Dish_Bracket',(.48,ty,13.15),(dx,dy+.06,dz),.08,9)

# Perimeter chain-link fence: diamond wire is real mesh and exports without alpha.
current='Fence'
def fence(a,b,h=1.48):
    a,b=Vector(a),Vector(b);direction=(b-a).normalized();length=(b-a).length;n=max(1,math.ceil(length/2))
    for i in range(n+1):
        p=a.lerp(b,i/n);cyl('Fence_Post',p,p+Vector((0,0,h+.09)),.043,9,6)
    for z in [.12,h]:beam('Fence_Rail',a+Vector((0,0,z)),b+Vector((0,0,z)),.04,9)
    verts=[];faces=[]
    # Two diagonal families clipped to the fence rectangle. Narrow two-sided ribbons.
    for slope in [-1,1]:
        for c in np.arange(-length-h,length+h,.23):
            pts=[]
            for u,z in [(0,c),(length,slope*length+c),((.12-c)/slope,.12),((h-c)/slope,h)]:
                if -.0001<=u<=length+.0001 and .1199<=z<=h+.0001:
                    if not any(abs(u-uu)<1e-5 and abs(z-zz)<1e-5 for uu,zz in pts):pts.append((u,z))
            if len(pts)!=2:continue
            p=a+direction*pts[0][0]+Vector((0,0,pts[0][1]));q=a+direction*pts[1][0]+Vector((0,0,pts[1][1]))
            side=(direction-Vector((0,0,slope))).normalized()*.009;j=len(verts)
            verts.extend([p-side,p+side,q+side,q-side]);faces.extend([(j,j+1,j+2,j+3),(j+3,j+2,j+1,j)])
    mesh('Diamond_Chain_Link',verts,faces,9)
fence((-6,-5.3,0),(-1,-5.3,0));fence((1,-5.3,0),(4.17,-5.3,0))
fence((-6,-5.3,0),(-6,5.3,0));fence((-6,5.3,0),(6.05,5.3,0));fence((6.05,5.3,0),(6.05,-5.3,0))
# Open pedestrian entry aligns with red door; the staircase has its own open approach.
current='Ground_Snow'
for x in np.linspace(-5.8,5.8,20):
    if abs(x)>1.1 and not 4.1<x<5.9:snow_patch('Fence_Foot_Snow',x,-5.3,.04,.42,.18,.15,7)
for y in np.linspace(-5.1,5.1,17):
    for x in [-6,6.05]:snow_patch('Fence_Foot_Snow',x,y,.04,.2,.44,.14,7)

# Join by useful game part, retain UVs and materials; triangulate for predictable exports.
meshes=[]
for name,objects in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects:o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();o=bpy.context.object;o.name=name
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    sc.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    mod=o.modifiers.new('Game_Triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
    meshes.append(o)
root=bpy.data.objects.new('PS1_Cellular_Station',None);sc.collection.objects.link(root)
for o in meshes:o.parent=root
root['Design']='PS1 snowy cellular station reconstructed from supplied turnaround reference'
root['Units']='metres';root['Helipad_Height_m']=round(top,3);root['Stair_Clear_Width_m']=sw
# Named landmarks survive FBX export and help helicopter placement.
for name,loc in [('Helipad_Landing_Point',(px,py,pz+.09)),('Stair_Approach',(sx,start-.7,0)),('Door_Entry',(0,-4.8,0)),('Antenna_Target',(0,ty,15.35)),('Collision_Axis_X',(1,0,0)),('Collision_Axis_Y',(0,0,1)),('Collision_Axis_Z',(0,1,0)),('Collision_Origin',(0,0,0))]:
    o=bpy.data.objects.new(name,None);sc.collection.objects.link(o);o.location=loc;o.parent=root;o.empty_display_size=.25

def point_camera(name,loc,target,scale):
    d=bpy.data.cameras.new(name);o=bpy.data.objects.new(name,d);sc.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();d.type='ORTHO';d.ortho_scale=scale;return o
cam=point_camera('Preview_Hero',(24,-32,23),(0,0,7.2),22)
point_camera('Preview_Front',(0,-40,9),(0,0,8),20)
point_camera('Preview_Right',(40,0,10),(0,0,8),20)
point_camera('Preview_Back',(0,40,10),(0,0,8),20)
point_camera('Preview_Top',(0,0,40),(0,0,0),16)
sc.camera=cam
def light(name,loc,power,size,color):
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.shape='DISK';d.size=size;d.color=color;o=bpy.data.objects.new(name,d);sc.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,7))-o.location).to_track_quat('-Z','Y').to_euler()
light('Key',(-10,-14,23),2400,13,(1,.88,.76));light('Fill',(13,-5,17),1800,11,(.74,.80,1));light('Rim',(-6,12,20),2500,10,(.84,.88,1))
sc.world=bpy.data.worlds.new('Station_Preview_World');sc.world.color=(.12,.12,.12);sc.render.engine='CYCLES';sc.cycles.samples=24;sc.cycles.use_denoising=True
sc.render.resolution_x=1000;sc.render.resolution_y=1100;sc.render.resolution_percentage=100
sc.render.image_settings.file_format='PNG';sc.render.film_transparent=False
sc.view_settings.view_transform='Standard';sc.view_settings.look='Medium High Contrast' if 'Medium High Contrast' in [] else 'None';sc.view_settings.exposure=0;sc.view_settings.gamma=1
world=sc.world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs['Color'].default_value=(.065,.07,.09,1);world.node_tree.nodes['Background'].inputs['Strength'].default_value=.5
for area in bpy.context.screen.areas if bpy.context.screen else []:
    if area.type=='VIEW_3D':
        area.spaces.active.shading.type='MATERIAL';area.spaces.active.region_3d.view_distance=25

bpy.ops.object.select_all(action='DESELECT');root.select_set(True)
for o in root.children:o.select_set(True)
bpy.context.view_layer.objects.active=root
bpy.ops.export_scene.fbx(filepath=str(OUT/'PS1_Cellular_Station.fbx'),use_selection=True,object_types={'MESH','EMPTY'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_space_transform=True,path_mode='COPY',embed_textures=True,add_leaf_bones=False)
bpy.ops.export_scene.gltf(filepath=str(OUT/'PS1_Cellular_Station.glb'),export_format='GLB',use_selection=True,export_yup=True,export_apply=True)
points=[o.matrix_world@v.co for o in meshes for v in o.data.vertices]
bounds=[max(p[i] for p in points)-min(p[i] for p in points) for i in range(3)]
info={'triangles':sum(len(o.data.polygons) for o in meshes),'mesh_parts':len(meshes),'materials':len(mats),'textures':['Station_Atlas_256.png','Helipad_Marking_128.png'],'size_m':bounds,'helipad_height_m':round(top,3),'stair_width_m':sw,'stair_count':count,'parts':{o.name:len(o.data.polygons) for o in meshes}}
(OUT/'Model_Info.json').write_text(json.dumps(info,indent=2))
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'PS1_Cellular_Station.blend'))
sc.render.filepath=str(OUT/'Preview_Hero.png');bpy.ops.render.render(write_still=True)
print('CELLULAR_BUILD_COMPLETE '+json.dumps(info))
