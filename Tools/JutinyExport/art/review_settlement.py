import bpy,json,os
from mathutils import Vector,Quaternion
bpy.ops.wm.read_factory_settings(use_empty=True)
rows=json.load(open(r'C:\ACE\Build\settlement\preview\scene.json'))
meshes={}
for r in rows:
    path=r['Path']
    if path not in meshes:
        bpy.ops.object.select_all(action='DESELECT');bpy.ops.wm.obj_import(filepath=path,forward_axis='Y',up_axis='Z')
        base=list(bpy.context.selected_objects);meshes[path]=base
    else:
        base=[]
        for src in meshes[path]:
            obj=src.copy();obj.data=src.data;bpy.context.collection.objects.link(obj);base.append(obj)
    for obj in base: obj.location=Vector((r['X'],r['Y'],r['Z']));obj.rotation_mode='QUATERNION';obj.rotation_quaternion=Quaternion(r['Q'])
bpy.ops.mesh.primitive_plane_add(size=420,location=(192,192,61.5));ground=bpy.context.object
mat=bpy.data.materials.new('grass');mat.diffuse_color=(0.21,0.34,0.13,1);ground.data.materials.append(mat)
scene=bpy.context.scene;scene.render.engine='BLENDER_WORKBENCH';scene.display.shading.color_type='MATERIAL';scene.display.shading.light='STUDIO';scene.display.shading.show_shadows=True;scene.display.shading.show_cavity=True;scene.display.shading.cavity_type='BOTH';scene.display.shading.background_type='VIEWPORT';scene.display.shading.background_color=(0.14,0.17,0.21)
cam=bpy.data.objects.new('camera',bpy.data.cameras.new('camera'));scene.collection.objects.link(cam);cam.location=Vector((510,-440,640));target=Vector((192,192,62));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.clip_end=5000;cam.data.type='ORTHO';cam.data.ortho_scale=590;scene.camera=cam
scene.render.resolution_x=1500;scene.render.resolution_y=1200;scene.render.resolution_percentage=100;scene.render.filepath=r'C:\ACE\Build\settlement\settlement-review.png';bpy.ops.render.render(write_still=True)
