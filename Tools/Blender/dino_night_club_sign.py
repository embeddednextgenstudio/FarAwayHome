"""Run in Blender 3.6+: blender --background --python dino_night_club_sign.py
Creates an editable .blend and exports a glTF .glb neon sign.
"""
import bpy, math, os
from mathutils import Vector
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
def material(name,color,energy):
    m=bpy.data.materials.new(name); m.diffuse_color=(*color,1); m.use_nodes=True
    n=m.node_tree.nodes; n.clear(); out=n.new('ShaderNodeOutputMaterial')
    em=n.new('ShaderNodeEmission'); em.inputs['Color'].default_value=(*color,1)
    em.inputs['Strength'].default_value=energy
    m.node_tree.links.new(em.outputs[0],out.inputs['Surface'])
    return m
pink=material('NEON Pink',(1,.015,.37),5)
cyan=material('NEON Cyan',(.005,.85,1),5)
purple=material('Backing Dark Purple',(.025,.012,.06),.3)
def text(label,position,size,mat):
    curve=bpy.data.curves.new(label,'FONT'); curve.body=label; curve.align_x='CENTER'
    curve.size=size; curve.extrude=.018; curve.bevel_depth=.007
    obj=bpy.data.objects.new(label,curve); bpy.context.collection.objects.link(obj)
    obj.location=position; obj.data.materials.append(mat)
    return obj
# Front of sign faces toward local -Y after Unity import orientation adjustments.
text('DINO', (0,0,.75),1.15,pink)
text('NIGHT CLUB',(0,0,-.15),.54,cyan)
# Simple editable brontosaurus silhouette made of rounded geometry
def sphere(name,loc,scale,mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20,ring_count=12,location=loc)
    o=bpy.context.object; o.name=name; o.scale=scale; o.data.materials.append(mat)
sphere('Dinosaur body',(0,0,1.83),(.60,.08,.24),cyan)
sphere('Dinosaur neck',(.40,0,2.10),(.10,.08,.46),cyan)
sphere('Dinosaur head',(.48,0,2.50),(.22,.08,.11),cyan)
for x in [-.35,.26]: sphere('Dinosaur leg',(x,0,1.59),(.08,.08,.26),cyan)
# Curved tail silhouette
sphere('Dinosaur tail',(-.72,0,1.94),(.40,.06,.075),cyan)
bpy.ops.mesh.primitive_cube_add(size=1,location=(0,.11,.75))
back=bpy.context.object; back.name='Sign Backing'; back.dimensions=(6,.12,4.3)
bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
back.data.materials.append(purple)
out=os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out,'DinoNightClubSign.blend'))
bpy.ops.export_scene.gltf(filepath=os.path.join(out,'DinoNightClubSign.glb'),export_format='GLB')
print('Created editable Blender file and Unity-importable GLB in',out)
