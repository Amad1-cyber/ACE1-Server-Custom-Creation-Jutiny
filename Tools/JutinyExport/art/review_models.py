import bpy,math,os
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
root=r'C:\ACE\Build\art\3D IO\ac\preview'
files=['02000121_advanced_chair','0200FE00_bag','0200016D_bed_simple','berry bush','bok choy','02000183_bookshelf','calendula plant','wall','cauldron','02001631_grave+tombstone+3d+model','obelisk_cr','02000597_rock_boulder','rose bush','020003A1_stylized tree','0200011F_table','02000BC9_tree']
rot=Vector((0,-1,0.65)).to_track_quat('Z','Y')
for i,name in enumerate(files):
    path=os.path.join(root,name+'.obj')
    if not os.path.exists(path): print('Missing',path); continue
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.wm.obj_import(filepath=path,forward_axis='Y',up_axis='Z')
    objs=list(bpy.context.selected_objects)
    pts=[o.matrix_world@v.co for o in objs if o.type=='MESH' for v in o.data.vertices]
    lo=Vector(tuple(min(v[a] for v in pts) for a in range(3))); hi=Vector(tuple(max(v[a] for v in pts) for a in range(3)))
    scale=1.5/max(hi-lo); center=(lo+hi)/2
    col=i%4;row=i//4
    at=rot@Vector(((col-1.5)*2.5,(1.5-row)*2.5,0))
    for o in objs:
        for v in o.data.vertices: v.co=(v.co-center)*scale
        o.location=at
    txt=bpy.data.curves.new('label','FONT');txt.body=name.split('_',1)[-1] if name[:8].isalnum() and name.startswith('0') else name;txt.size=0.16;txt.align_x='CENTER'
    ob=bpy.data.objects.new('label',txt);bpy.context.scene.collection.objects.link(ob);ob.rotation_euler=rot.to_euler();ob.location=at+rot@Vector((0,-1,0))
scene=bpy.context.scene;scene.render.engine='BLENDER_WORKBENCH';scene.display.shading.color_type='MATERIAL';scene.display.shading.light='STUDIO';scene.display.shading.show_shadows=True
scene.display.shading.background_type='VIEWPORT';scene.display.shading.background_color=(0.065,0.065,0.065)
cam=bpy.data.objects.new('cam',bpy.data.cameras.new('cam'));scene.collection.objects.link(cam);cam.location=rot@Vector((0,0,20));cam.rotation_euler=rot.to_euler();cam.data.type='ORTHO';cam.data.ortho_scale=10.5;scene.camera=cam
scene.render.resolution_x=1400;scene.render.resolution_y=1400;scene.render.resolution_percentage=100;scene.render.filepath=r'C:\ACE\Build\models-v2\model-review.png';bpy.ops.render.render(write_still=True)
