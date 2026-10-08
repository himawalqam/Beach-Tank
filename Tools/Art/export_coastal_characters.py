"""Convert Blender Studio Rain/Snow into game rigs and distinct coastal outfits.
No embedded rig scripts are executed. Exports meshes, weights and a plain Humanoid rig.
"""
import bpy, bmesh, math, re, sys, json
from mathutils import Vector, Matrix
from pathlib import Path
import numpy as np

ROOT=Path(__file__).resolve().parents[2]
WORK=ROOT/'.utmp/character-revision'
OUT=ROOT/'Assets/ThirdParty/BlenderStudioCoastal'
OUT.mkdir(parents=True,exist_ok=True)
REPORT=[]
PALETTE={'skin':(.74,.44,.27,1),'white':(.96,.97,1,1),'gold':(.9,.6,.12,1),
         'brown':(.13,.055,.025,1),'navy':(.055,.11,.23,1),'coral':(.95,.19,.29,1),
         'aqua':(.03,.62,.71,1),'iris':(.045,.35,.5,1),'pupil':(.008,.012,.02,1)}

def material(name,color,texture=None,metal=0,rough=.42):
    mat=bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes=True;mat.diffuse_color=color
    nodes=mat.node_tree.nodes;nodes.clear()
    out=nodes.new('ShaderNodeOutputMaterial');bs=nodes.new('ShaderNodeBsdfPrincipled')
    bs.inputs['Base Color'].default_value=color;bs.inputs['Roughness'].default_value=rough
    bs.inputs['Metallic'].default_value=metal;mat.node_tree.links.new(bs.outputs['BSDF'],out.inputs['Surface'])
    if texture:
        tex=nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(texture),check_existing=True)
        mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
    return mat

def atlas(source,stem,target):
    if target.exists():return
    pixels=np.zeros((1024,3072,4),dtype=np.float32);pixels[:,:,3]=1
    for tile in range(3):
        path=source/(stem+f'.{1001+tile}.png')
        if not path.exists():continue
        im=bpy.data.images.load(str(path),check_existing=True);im.scale(1024,1024)
        data=np.empty(1024*1024*4,dtype=np.float32);im.pixels.foreach_get(data)
        pixels[:,tile*1024:(tile+1)*1024,:]=data.reshape((1024,1024,4))
    im=bpy.data.images.new(target.stem,width=3072,height=1024,alpha=True)
    im.pixels.foreach_set(pixels.ravel());im.filepath_raw=str(target);im.file_format='PNG';im.save()

def chibi(p,male=False):
    # Preserve the earlier game's large head and short-legged, playful silhouette.
    pivot=1.39 if male else 1.29
    head_scale=1.4 if male else 1.48;body_scale=.72 if male else .75
    t=max(0,min(1,(p.z-(pivot-.065))/.12));t=t*t*(3-2*t)
    side=.86+(head_scale-.86)*t
    z=p.z*body_scale if p.z<pivot else pivot*body_scale+(p.z-pivot)*head_scale
    return Vector((p.x*side,p.y*side,z))

def source_bone(rig,names):
    for name in names:
        if name in rig.data.bones:return rig.data.bones[name]
    raise RuntimeError('Missing source bone: '+str(names))

def create_rig(source,male):
    rigdata=bpy.data.armatures.new('CoastalHumanoid');rig=bpy.data.objects.new('CoastalHumanoid',rigdata)
    bpy.context.collection.objects.link(rig);bpy.context.view_layer.objects.active=rig;rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    def point(*names,tail=False):
        b=source_bone(source,names);return chibi(source.matrix_world@(b.tail_local if tail else b.head_local),male)
    points={
        'Root':Vector((0,0,0)),
        'Hips':point('DEF-Hips' if male else 'DEF-Spine1'),
        'Spine':point('DEF-RibCage' if male else 'DEF-Spine2'),
        'Chest':point('DEF-Chest' if male else 'DEF-Spine3'),
        'Neck':point('DEF-Neck'),'Head':point('DEF-Head')}
    parents={'Hips':'Root','Spine':'Hips','Chest':'Spine','Neck':'Chest','Head':'Neck'}
    tips={}
    for suffix,label in [('L','Left'),('R','Right')]:
        points[label+'Shoulder']=point(('DEF-Shoulder.' if male else 'DEF-Clavicle.')+suffix)
        points[label+'UpperArm']=point(('DEF-UpperArm_1.' if male else 'DEF-Upperarm1.')+suffix)
        points[label+'LowerArm']=point(('DEF-Forearm_1.' if male else 'DEF-Forearm1.')+suffix)
        points[label+'Hand']=point('DEF-Forearm_2.'+suffix,tail=True) if male else point('DEF-Hand.'+suffix)
        points[label+'UpperLeg']=point(('DEF-Thigh_1.' if male else 'DEF-Thigh1.')+suffix)
        points[label+'LowerLeg']=point(('DEF-Knee_1.' if male else 'DEF-Shin1.')+suffix)
        points[label+'Foot']=point('DEF-Foot.'+suffix)
        points[label+'Toes']=point(('DEF-Toes.' if male else 'DEF-Toe.')+suffix)
        parents.update({label+'Shoulder':'Chest',label+'UpperArm':label+'Shoulder',label+'LowerArm':label+'UpperArm',label+'Hand':label+'LowerArm',label+'UpperLeg':'Hips',label+'LowerLeg':label+'UpperLeg',label+'Foot':label+'LowerLeg',label+'Toes':label+'Foot'})
        for finger in ['Thumb','Index','Middle','Ring','Pinky']:
            for idx,part in enumerate(['Proximal','Intermediate','Distal']):
                number=idx+1 if male or finger=='Thumb' else idx+2
                source_name=('DEF-Finger_' if male else 'DEF-')+finger+str(number)+'.'+suffix
                name=label+('Little' if finger=='Pinky' else finger)+part
                points[name]=point(source_name)
                tips[name]=point(source_name,tail=True)
                parents[name]=label+'Hand' if idx==0 else label+('Little' if finger=='Pinky' else finger)+['Proximal','Intermediate'][idx-1]
    for name,p in points.items():
        b=rigdata.edit_bones.new(name);b.head=p
        children=[k for k,v in parents.items() if v==name]
        b.tail=points[children[0]] if children else tips.get(name,p+Vector((0,0,.045)))
        if name=='Root':b.tail=Vector((0,0,.08))
        if name=='Hips':b.tail=points['Spine']
        if name=='Head':b.tail=chibi(source.matrix_world@source_bone(source,['DEF-Head']).tail_local,male)
        if (b.tail-b.head).length<.001:b.tail=b.head+Vector((0,0,.035))
        b.align_roll(Vector((0,1,0)));b.use_deform=True
    for name,parent in parents.items():rigdata.edit_bones[name].parent=rigdata.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT');rig.select_set(False)
    return rig

def map_group(name,male):
    s=name.lower().replace('_','').replace('-','')
    side='Left' if name.endswith('.L') else 'Right' if name.endswith('.R') else ''
    if 'upperarm' in s:return side+'UpperArm'
    if 'forearm' in s:return side+'LowerArm'
    if 'clavicle' in s or 'shoulder' in s:return side+'Shoulder'
    if 'hand' in s or 'carp' in s or 'wrist' in s:return side+'Hand'
    for finger in ['thumb','index','middle','ring','pinky']:
        if finger in s and side:
            match=re.search(finger+r'(\d)',s)
            if not match:return side+'Hand'
            number=int(match.group(1))
            if not male and finger!='thumb':number-=1
            if number<1:return side+'Hand'
            return side+('Little' if finger=='pinky' else finger.title())+['Proximal','Intermediate','Distal'][min(3,number)-1]
    if 'thigh' in s:return side+'UpperLeg'
    if 'shin' in s or 'knee' in s:return side+'LowerLeg'
    if 'toe' in s:return side+'Toes'
    if 'foot' in s:return side+'Foot'
    if 'neck' in s:return 'Neck'
    if 'scarf' in s:return 'Chest'
    if 'head' in s or any(x in s for x in ['face','jaw','eye','brow','nose','cheek','lip','tongue','hair','ear']):return 'Head'
    if male:
        if 'ribcage' in s:return 'Spine'
        if 'chest' in s:return 'Chest'
        if 'spine' in s:return 'Hips'
    else:
        if 'spine4' in s:return 'Neck'
        if 'spine3' in s:return 'Chest'
        if 'spine2' in s:return 'Spine'
    return 'Hips'

def duplicate_mesh(source,name,source_rig,target_rig,male,subdivision=0,clip=None,material_override=None,offset=0):
    ob=source.copy();ob.data=source.data.copy();bpy.context.collection.objects.link(ob)
    ob.animation_data_clear()
    ob.name=name;ob.hide_render=False;ob.hide_viewport=False;ob.hide_set(False)
    ob.parent=None;ob.matrix_world=source.matrix_world.copy()
    if ob.data.shape_keys:
        for key in ob.data.shape_keys.key_blocks:key.value=0
        ob.shape_key_clear()
    # Mirror while the source .L/.R groups still exist, so footwear keeps correct weights.
    bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
    for mod in list(ob.modifiers):
        if mod.type=='MIRROR':
            mod.show_viewport=True;bpy.ops.object.modifier_apply(modifier=mod.name)
    # Collapse controls, facial-only bones and bendy segments into an ordinary game skeleton.
    names={g.index:g.name for g in ob.vertex_groups};weights=[]
    for vertex in ob.data.vertices:
        dst={}
        facial=name in ['Face','Hair','Brows','Lashes','Ponytail','HairStrand','Eyes','EyeCatchlights']
        for item in vertex.groups:
            old=names[item.group]
            # Some source meshes keep earlier segment names (Spine4 / Thigh1).
            # Keep their deform weights, but never merge control or mask groups.
            if not old.startswith('DEF-'):continue
            new='Head' if facial else map_group(old,male)
            if new in target_rig.data.bones:dst[new]=dst.get(new,0)+item.weight
        if not dst:dst={'Head' if facial else 'Hips':1}
        weights.append(dst)
    ob.vertex_groups.clear()
    groups={b.name:ob.vertex_groups.new(name=b.name) for b in target_rig.data.bones}
    for index,dst in enumerate(weights):
        total=sum(dst.values())
        for key,value in dst.items():groups[key].add([index],value/total,'REPLACE')
    # Apply geometric mirror/subdivision only. Rig and control modifiers stay out of the exported mesh.
    for mod in list(ob.modifiers):
        if mod.type not in ['MIRROR','SUBSURF']:ob.modifiers.remove(mod)
        elif mod.type=='SUBSURF':
            if not subdivision:ob.modifiers.remove(mod)
            else:mod.levels=subdivision;mod.render_levels=subdivision;mod.show_viewport=True;mod.show_render=True
    if not any(m.type=='SUBSURF' for m in ob.modifiers) and subdivision:
        m=ob.modifiers.new('Surface refinement','SUBSURF');m.levels=subdivision;m.render_levels=subdivision
    bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
    for mod in list(ob.modifiers):bpy.ops.object.modifier_apply(modifier=mod.name)
    if clip:
        bm=bmesh.new();bm.from_mesh(ob.data)
        discard=[f for f in bm.faces if not clip(ob.matrix_world@f.calc_center_median())]
        bmesh.ops.delete(bm,geom=discard,context='FACES')
        if name in ['Swimsuit','SummerShirt','PirateShirt']:
            boundary=[v for v in bm.verts if v.is_boundary]
            for _ in range(4):bmesh.ops.smooth_vert(bm,verts=boundary,factor=.45,use_axis_x=True,use_axis_y=True,use_axis_z=True)
        bm.to_mesh(ob.data);bm.free();ob.data.update()
    # Read all normals before changing positions; Blender recalculates normals lazily.
    # Sampling them while progressively changing coordinates produces a noisy shell.
    positions=[ob.matrix_world@v.co for v in ob.data.vertices]
    normals=[ob.matrix_world.to_3x3()@v.normal for v in ob.data.vertices] if offset else None
    for index,v in enumerate(ob.data.vertices):
        p=positions[index]
        if offset:p+=normals[index]*offset
        v.co=chibi(p,male)
    ob.matrix_world=Matrix.Identity(4)
    for face in ob.data.polygons:face.use_smooth=True
    if material_override:
        ob.data.materials.clear();ob.data.materials.append(material_override)
        for p in ob.data.polygons:p.material_index=0
    if name in ['Swimsuit','SummerShirt','PirateShirt']:
        rim=ob.modifiers.new('Finished garment edges','SOLIDIFY');rim.thickness=.004;rim.offset=-1;rim.use_rim_only=True
        bpy.ops.object.modifier_apply(modifier=rim.name)
    ob.parent=target_rig
    mod=ob.modifiers.new('Game skeleton','ARMATURE');mod.object=target_rig
    return ob

def assign_skin(ob,skin):
    ob.data.materials.clear();ob.data.materials.append(skin)
    for p in ob.data.polygons:p.material_index=0
    for uv in ob.data.uv_layers:
        for point in uv.data:point.uv.x/=3

def rigid_mesh(name,vertices,faces,mat,rig,bone):
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vertices,[],faces);mesh.update()
    ob=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(ob);ob.data.materials.append(mat)
    group=ob.vertex_groups.new(name=bone);group.add(list(range(len(vertices))),1,'REPLACE')
    ob.parent=rig;mod=ob.modifiers.new('Game skeleton','ARMATURE');mod.object=rig
    for poly in mesh.polygons:poly.use_smooth=True
    return ob

def tricorn(rig,male):
    center=chibi(Vector((0,-.018,1.60)),male);N=96;verts=[];faces=[]
    for ring in range(6):
        t=ring/5;radius=.15+t*.21
        for i in range(N):
            a=i*2*math.pi/N;lift=(.5+.5*math.cos(a*3))*t*t*.17
            verts.append((center.x+math.cos(a)*radius,center.y+math.sin(a)*radius,center.z+lift))
    for ring in range(5):
        for i in range(N):a=ring*N+i;b=ring*N+(i+1)%N;faces.append((a,b,b+N,a+N))
    for ring in range(7):
        z=.015+ring*.02;radius=.18*(1-ring/8)
        for i in range(N):a=i*2*math.pi/N;verts.append((center.x+math.cos(a)*radius,center.y+math.sin(a)*radius,center.z+z))
    offset=6*N
    for ring in range(6):
        for i in range(N):a=offset+ring*N+i;b=offset+ring*N+(i+1)%N;faces.append((a,b,b+N,a+N))
    ob=rigid_mesh('PirateTricorn',verts,faces,material('PirateHat',PALETTE['navy']),rig,'Head')
    m=ob.modifiers.new('Hat thickness','SOLIDIFY');m.thickness=.012
    bpy.context.view_layer.objects.active=ob;bpy.ops.object.modifier_apply(modifier=m.name)
    return ob

def export_character(character):
    male=character=='tide'
    blend=WORK/'snow/Snow/snow_v4.2.blend' if male else WORK/'rain/Rain v3.3/rain_v3.2.blend'
    bpy.ops.wm.open_mainfile(filepath=str(blend),load_ui=False,use_scripts=False)
    bpy.context.scene.render.use_simplify=False
    prefix='GEO-snow-' if male else 'GEO-rain-'
    source_rig=bpy.data.objects.get('RIG-Snow' if male else 'RIG-rain')
    originals=list(bpy.data.objects)
    rig=create_rig(source_rig,male)
    texdir=blend.parent/'textures'
    skinfile=OUT/('SnowSkin.png' if male else 'RainSkin.png')
    atlas(texdir,'skin_diffuse' if male else 'TEX-rain_body_diffuse',skinfile)
    skin=material('SnowSkin' if male else 'RainSkin',(1,1,1,1),skinfile,rough=.5)
    haircolor=(.55,.27,.065,1) if character=='pirate' else (.25,.035,.10,1) if character=='summer' else (.038,.025,.028,1) if character=='casual' else (.11,.045,.023,1)
    hairmat=material(character+'_Hair',haircolor,rough=.32)
    meshes=[]
    def add(src,name,sub=0,clip=None,mat=None,offset=0):
        ob=duplicate_mesh(bpy.data.objects[src],name,source_rig,rig,male,sub,clip,mat,offset);meshes.append(ob);return ob
    def covered(p):
        torso=abs(p.x)<.17 and .745<p.z<1.24
        hips=abs(p.x)<.19 and .645<p.z<.86
        if character=='summer':torso=torso and p.z>1.025
        return torso or hips
    def visible_skin(p):
        if character in ['default','summer']:return not covered(p)
        if male:return p.z>1.395 or abs(p.x)>.305
        hem=.48 if character=='casual' else .40
        return not (hem+.015<p.z<.925)
    def shirt_cover(p):
        torso=abs(p.x)<.175 and .88<p.z<1.27
        sleeves=abs(p.x)<.29 and 1.205<p.z<1.30
        neckline=abs(p.x)<.056 and p.z>1.245
        return (torso or sleeves) and not neckline
    body=add(prefix+('body' if male else 'body_nomask'),'Body',1,visible_skin);assign_skin(body,skin)
    head=add(prefix+'head','Face',1);assign_skin(head,skin)
    add(prefix+('hair_base' if male else 'hair_main'),'Hair',1,mat=hairmat)
    if not male:
        add(prefix+'eyebrows','Brows',1,mat=hairmat);add(prefix+'eyelashes','Lashes',1,mat=material('Lashes',(.03,.025,.025,1)))
        if character in ['default','summer','pirate']:
            pony=add(prefix+'hair_ponytail','Ponytail',1,mat=hairmat)
            pivot=chibi(Vector((0,.08,1.55)),male)
            rotation=Matrix.Rotation(-math.pi*.45,3,'X')
            for v in pony.data.vertices:v.co=pivot+rotation@(v.co-pivot)
        else:add(prefix+'hair_strand','HairStrand',1,mat=hairmat)
        eyes=add(prefix+'eyes_viewport','Eyes',0)
    else:
        add(prefix+'eyebrows','Brows',1,mat=hairmat);eyes=add(prefix+'eye_anim','Eyes',0)
    indices=[p.material_index for p in eyes.data.polygons]
    eyes.data.materials.clear()
    for name,col in [('EyeWhite',PALETTE['white']),('EyeIris',PALETTE['iris']),('EyePupil',PALETTE['pupil'])]:eyes.data.materials.append(material(name,col,rough=.18))
    # Preserve the white / iris / pupil assignments from the original viewport eye mesh.
    for p,index in zip(eyes.data.polygons,indices):p.material_index=min(2,index)
    add(prefix+'eye_dots','EyeCatchlights',0,mat=material('EyeCatchlight',(1,1,1,1),rough=.05))
    if character in ['default','summer']:
        col=PALETTE['aqua'] if character=='default' else PALETTE['coral']
        suit=add(prefix+'body_nomask','Swimsuit',1,covered,material(character+'_Swimsuit',col,rough=.3),.009)
        suit.data.materials.append(material(character+'_Trim',PALETTE['white']))
        # Edging uses the same surface, avoiding coincident cloth shells.
        for poly in suit.data.polygons:
            z=sum(suit.data.vertices[i].co.z for i in poly.vertices)/len(poly.vertices)/.75
            poly.material_index=1 if (.80<z<.823 or 1.205<z<1.24 or .665<z<.685) else 0
    elif character=='casual':
        add(prefix+'body_nomask','SummerShirt',1,shirt_cover,material('CasualTop',(.26,.58,.75,1),rough=.6),.012)
        add(prefix+'jeans','SummerShorts',1,lambda p:p.z>.48,material('CasualShorts',(.065,.105,.20,1),rough=.65))
    elif character=='pirate':
        add(prefix+'body_nomask','PirateShirt',1,shirt_cover,material('PirateVest',PALETTE['navy'],rough=.42),.012)
        add(prefix+'jeans','PirateShorts',1,lambda p:p.z>.40,material('PirateShorts',(.21,.12,.07,1),rough=.6))
        add(prefix+'scarf','PirateScarf',1,mat=material('PirateScarf',PALETTE['coral'],rough=.6),offset=.022);meshes.append(tricorn(rig,male))
    else:
        add(prefix+'shirt','PatrolShirt',1,mat=material('PatrolShirt',(.08,.28,.49,1),rough=.5),offset=.015)
        add(prefix+'pants','PatrolTrousers',1,mat=material('PatrolTrousers',(.035,.085,.15,1),rough=.65))
        add(prefix+'shoes_base','PatrolBoots',0,mat=material('PatrolBoots',(.045,.05,.065,1),rough=.4))
    # Lower detail model is still smoothly shaded, and uses exactly the same skeleton and materials.
    bpy.context.view_layer.objects.active=body
    dec=body.modifiers.new('Body topology budget','DECIMATE');dec.ratio=.60
    bpy.ops.object.modifier_move_up(modifier=dec.name);bpy.ops.object.modifier_apply(modifier=dec.name)
    lods=[]
    for ob in meshes:
        low=ob.copy();low.data=ob.data.copy();bpy.context.collection.objects.link(low);low.name=ob.name+'_LOD1'
        bpy.context.view_layer.objects.active=low
        if len(low.data.polygons)>4:
            dec=low.modifiers.new('Distance reduction','DECIMATE');dec.ratio=.25
            bpy.ops.object.modifier_move_up(modifier=dec.name);bpy.ops.object.modifier_apply(modifier=dec.name)
        lods.append(low)
    for ob in originals:
        if ob.name in bpy.data.objects:bpy.data.objects.remove(ob,do_unlink=True)
    bpy.ops.object.select_all(action='DESELECT')
    rig.select_set(True)
    for ob in meshes+lods:ob.select_set(True)
    bpy.context.view_layer.objects.active=rig
    path=OUT/('Coast_'+character+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'ARMATURE','MESH'},
        use_mesh_modifiers=False,add_leaf_bones=False,use_armature_deform_only=True,bake_anim=False,
        axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
        path_mode='COPY',embed_textures=False)
    triangles=lambda obs:sum(sum(len(p.vertices)-2 for p in ob.data.polygons) for ob in obs)
    entry={'character':character,'high_triangles':triangles(meshes),'lod1_triangles':triangles(lods),'bones':len(rig.data.bones),'fbx':str(path)}
    REPORT.append(entry);print('CHARACTER_EXPORTED',json.dumps(entry))

ids=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else ['default','summer','tide','pirate','casual']
for character in ids:export_character(character)
(WORK/'export-report.json').write_text(json.dumps(REPORT,indent=2),encoding='utf8')
