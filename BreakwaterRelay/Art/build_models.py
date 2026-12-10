"""Generate the original in-game models with Blender 4.3, in meters."""
from pathlib import Path
import json
from math import pi, sin, cos
from random import Random
import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parents[1] / "App" / "Models"
OUT.mkdir(exist_ok=True)
rng = Random(403)

def material(name, paint, metal=0, rough=0.58):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*paint, 1)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*paint, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    return m

def shape(obj, name, mat, bevel=0):
    obj.name = name
    obj.data.materials.append(mat)
    if bevel:
        modifier = obj.modifiers.new("Rounded manufactured edges", "BEVEL")
        modifier.width = bevel
        modifier.segments = 3
        obj.modifiers.new("Face-weighted normals", "WEIGHTED_NORMAL")
    return obj

def block(name, p, dims, m, bevel=0.03):
    bpy.ops.mesh.primitive_cube_add(size=1, location=p)
    obj = bpy.context.object
    obj.dimensions = dims
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return shape(obj, name, m, bevel)

def tube(name, p, radius, depth, m, axis="z", sides=20):
    rot = (0, pi/2, 0) if axis == "x" else ((pi/2, 0, 0) if axis == "y" else (0, 0, 0))
    bpy.ops.mesh.primitive_cylinder_add(vertices=sides, radius=radius, depth=depth, location=p, rotation=rot)
    return shape(bpy.context.object, name, m, 0.009)

def reset():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)

def export(name):
    # Batch meshes by material to reduce SceneKit draw calls.
    groups = {}
    for obj in list(bpy.context.scene.objects):
        if obj.type != "MESH":
            continue
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        for modifier in list(obj.modifiers):
            bpy.ops.object.modifier_apply(modifier=modifier.name)
        groups.setdefault(obj.data.materials[0].name, []).append(obj)
    for key, objects in groups.items():
        bpy.ops.object.select_all(action="DESELECT")
        for obj in objects: obj.select_set(True)
        bpy.context.view_layer.objects.active = objects[0]
        if len(objects) > 1: bpy.ops.object.join()
        bpy.context.object.name = key
    groups = []
    def srgb(value):
        return 12.92*value if value < .0031308 else 1.055*value**(1/2.4)-.055
    for obj in sorted(bpy.context.scene.objects, key=lambda item: item.name):
        mesh = obj.data
        mesh.calc_loop_triangles()
        points, normals, indices, corners = [], [], [], {}
        for triangle in mesh.loop_triangles:
            for loop in triangle.loops:
                vertex = mesh.loops[loop].vertex_index
                n = (obj.matrix_world.to_3x3() @ mesh.corner_normals[loop].vector).normalized()
                key = (vertex, *[round(t, 4) for t in n])
                index = corners.get(key)
                if index is None:
                    corners[key] = index = len(points)//3
                    v = obj.matrix_world @ mesh.vertices[vertex].co
                    points.extend(round(t, 4) for t in (v.x, v.z, -v.y))
                    normals.extend(round(t, 4) for t in (n.x, n.z, -n.y))
                indices.append(index)
        material = mesh.materials[0]
        bsdf = material.node_tree.nodes.get("Principled BSDF")
        groups.append({"color":[round(srgb(t), 4) for t in material.diffuse_color[:3]],
                       "metal":bsdf.inputs["Metallic"].default_value,
                       "rough":bsdf.inputs["Roughness"].default_value,
                       "points":points,"normals":normals,"indices":indices})
    (OUT / (name + ".json")).write_text(json.dumps(groups, separators=(",", ":")))

paint = material("Moss enamel", (.13, .26, .18), .25, .34)
cream = material("Parchment enamel", (.76, .71, .51), .25, .35)
rubber = material("Tire rubber", (.024, .03, .034), 0, .81)
steel = material("Brushed aluminum", (.35, .42, .45), .6, .32)
glass = material("Smoked window", (.027, .065, .08), .35, .19)
red = material("Red lamp housing", (.61, .043, .024), .12, .35)
amber = material("Amber clearance lens", (.98, .42, .07), .1, .35)
ivory = material("Headlamp glass", (.95, .83, .56), 0, .22)
wood = material("Weathered timber", (.28, .135, .063), 0, .84)
root = material("Dark fir bark", (.14, .078, .043), 0, .85)
needles = [material("Needles " + str(i), c, 0, .87) for i,c in enumerate(
    [(.045,.12,.083),(.061,.176,.095),(.084,.23,.12),(.12,.29,.15)])]
concrete = material("Powder coat", (.28, .31, .34), .35, .61)
teal = material("Indicator cyan", (.07, .76, .68), .22, .28)

reset()
block("Chassis", (0,0,.51), (1.56,4.27,.23), rubber)
block("Lower silhouette", (0,0,.81), (1.77,4.38,.46), paint,.13)
block("Hood", (0,-1.51,1.12), (1.70,1.27,.25), paint,.11)
block("Cabin lower", (0,-.38,1.18), (1.68,1.08,.45), paint)
block("Cab roof", (0,-.38,1.86), (1.61,1.23,.145), cream,.065)
for x in [-.80,.80]:
    for y in [-.97,.23]:
        tube("Cab pillar", (x,y,1.57), .064, .60, cream, sides=10)
    block("Side glass", (x,-.40,1.60), (.035,.96,.40), glass)
    block("Cargo side rail", (x,.99,1.15), (.15,1.72,.50), cream,.047)
    block("Door crease", (x*1.10,-.34,.95), (.024,.93,.057), steel,.009)
    block("Mirror", (x*1.21,-.91,1.46), (.29,.17,.19), rubber,.025)
    block("Door handle", (x*1.105,-.04,1.28), (.035,.16,.06), steel,.01)
    for y in [-1.44,1.43]:
        tube("All-terrain tire", (x*1.08,y,.43), .402,.28,rubber,"x",36)
        tube("Recessed wheel", (x*1.26,y,.43), .252,.058,steel,"x",28)
        tube("Wheel hub", (x*1.29,y,.43), .089,.046,rubber,"x",16)
        for a in range(6):
            angle = a*pi/3
            tube("Wheel lug", (x*1.30,y+cos(angle)*.127,.43+sin(angle)*.127), .027,.045,rubber,"x",10)
    block("Red tail lens", (x*.86,2.19,1.05), (.21,.07,.25), red)
    block("Headlight", (x*.84,-2.15,1.03), (.29,.064,.22), ivory)
    block("Corner lens", (x*1.03,-2.14,1.02), (.09,.08,.17), amber)
block("Windscreen", (0,-.993,1.59), (1.52,.048,.47), glass,.035)
block("Rear glass", (0,.255,1.58), (1.32,.046,.38), glass,.035)
block("Tailgate", (0,2.03,1.14), (1.61,.20,.47), cream,.04)
block("Cargo bed", (0,1.07,1.00), (1.40,1.7,.17), rubber)
block("Grille", (0,-2.142,1.04), (.99,.06,.26), rubber)
for z in [.97,1.03,1.09]:
    block("Grille slat", (0,-2.187,z), (.99,.045,.017), steel,.008)
for y in [-2.24,2.24]:
    block("Steel bumper", (0,y,.64), (1.85,.24,.22), steel,.037)
block("Tailgate badge", (0,2.153,1.20), (.20,.02,.08), steel,.008)
for x,y in [(-.41,.78),(.40,1.12)]:
    block("Delivery crate", (x,y,1.27), (.49,.48,.38), wood)
    for dx in [-.17,.17]:
        block("Crate strap", (x+dx,y,1.465), (.039,.48,.018), steel,.005)
export("UtilityPickup")

reset()
tube("Fir trunk", (0,0,2.21), .18,4.42,root,sides=9)
# Asymmetric branch silhouettes. Each tier has individual tapered branches.
for tier in range(9):
    z = 1.18 + tier*.42
    span = 1.50 - tier*.145
    for branch in range(7):
        angle = branch * 2*pi/7 + tier*.73 + rng.uniform(-.16,.16)
        d = Vector((cos(angle), sin(angle), 0))
        right = Vector((-d.y,d.x,0))
        center = Vector((0,0,z))
        length = span*rng.uniform(.75,1.12)
        points = [center + right*length*.28, center-right*length*.28,
                  center+d*length+Vector((0,0,-.24)), center+d*(length*.20)+Vector((0,0,.31)),
                  center+d*(length*.16)+Vector((0,0,-.34))]
        mesh = bpy.data.meshes.new("Fir branch")
        mesh.from_pydata(points, [], [(0,2,3),(2,1,3),(0,4,2),(2,4,1),(0,3,1),(0,1,4)])
        mesh.update()
        obj = bpy.data.objects.new("Branch cluster", mesh)
        bpy.context.collection.objects.link(obj)
        shape(obj, "Branch cluster", needles[rng.randrange(len(needles))])
export("CoastalFir")

reset()
for x in [-.80,.80]:
    for y in [-.32,.32]:
        block("Bench frame leg", (x,y,.43), (.13,.13,.86), concrete)
block("Timber worktop", (0,0,.92), (1.91,.89,.14), wood,.045)
block("Lower shelf", (0,.07,.27), (1.72,.63,.095), wood,.02)
block("Tool backboard", (0,.39,1.43), (1.81,.08,.95), concrete,.02)
for i in range(10):
    x = i*.162-.73
    block("Backboard rail slot", (x,.34,1.52), (.014,.013,.66), rubber,.002)
for x in [-.54,-.06,.44]:
    block("Tray", (x,.11,1.01), (.35,.35,.08), paint)
    for dx in [-.162,.162]:
        block("Tray lip", (x+dx,.11,1.07), (.026,.35,.11), paint,.006)
for x in [.17,.30,.43]:
    tube("Insulated spool", (x,-.08,1.13), .081,.125,steel,"x",20)
block("Test meter", (-.63,.0,1.15), (.29,.33,.27), rubber,.04)
block("Test meter display", (-.63,-.172,1.195), (.23,.022,.13), teal,.011)
for x in [-.71,-.63,-.55]:
    tube("Meter button", (x,-.18,1.08), .017,.031,amber,"y",12)
block("Task light arm", (.69,.34,1.88), (.048,.048,.36), steel)
block("Task light shade", (.68,.03,2.02), (.49,.23,.11), cream)
block("Task light lens", (.68,.03,1.957), (.40,.16,.024), ivory)
export("RelayBench")
