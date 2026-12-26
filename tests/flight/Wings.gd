extends RefCounted

# Sample posed triangles in world space after rendering, including both moving valves.
var file: FileAccess

func sample(stage: Node, phase: int, seconds: float, folder: String) -> void:
    if !file:
        file = FileAccess.open(folder.path_join("wings.bin"),FileAccess.WRITE)
    var actor := stage.get_node("FirstButterfly")
    var shell := stage.get_node("Chrysalis")
    var skin := PackedVector3Array()
    var face := PackedVector3Array()
    var left := PackedVector3Array()
    var right := PackedVector3Array()
    var thorax := PackedVector3Array()
    var silk := PackedVector3Array()
    for part in actor.find_children("*","MeshInstance3D",true,false):
        var m := part as MeshInstance3D
        if !m.is_visible_in_tree() or m.layers==0: continue
        var model := m.bake_mesh_from_current_skeleton_pose() as Mesh if m.skin else m.mesh
        var triangles: PackedVector3Array = m.global_transform*model.get_faces()
        if m.name.begins_with("SoftFace"): face.append_array(triangles)
        elif m.name=="ButterflyWingL": left.append_array(triangles)
        elif m.name=="ButterflyWingR": right.append_array(triangles)
        elif m.name=="ButterflyThoraxR": thorax.append_array(triangles)
        else: skin.append_array(triangles)
    for part in shell.find_children("*","MeshInstance3D",true,false):
        var m := part as MeshInstance3D
        if m.is_visible_in_tree() and !(m.mesh is SphereMesh):
            silk.append_array(m.global_transform*m.mesh.get_faces())
    file.store_32(phase)
    file.store_float(seconds)
    for vertices in [face,left,right,thorax,skin,silk]:
        file.store_32(vertices.size())
        file.store_buffer(vertices.to_byte_array())
    file.flush()
