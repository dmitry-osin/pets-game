extends RefCounted

# Capture in world coordinates after the skeleton has moved. The Blender check
# reads triples of triangles for each cap and the posed day-one mesh.
var output: FileAccess
var coat: MeshInstance3D
var caps: Array[MeshInstance3D] = []
var frame := 0

func begin(world: Node, pet: Node, folder: String) -> void:
    coat = pet.find_child("Coat1",true,false)
    var egg := world.get_node("Layout/Grove/Scenery/WonderTree/Nest/Egg")
    for label in ["EggTop","EggBottom"]:
        caps.append(egg.find_child(label,true,false))
    output = FileAccess.open(folder.path_join("opening.bin"),FileAccess.WRITE)
    RenderingServer.frame_post_draw.connect(sample)

func sample() -> void:
    frame += 1
    if !coat.is_visible_in_tree() or (frame>190 and frame%5!=0): return
    output.store_32(frame)
    for cap in caps:
        write_faces(cap.global_transform*cap.mesh.get_faces())
    var pose := coat.bake_mesh_from_current_skeleton_pose()
    write_faces(coat.global_transform*pose.get_faces())

func write_faces(points: PackedVector3Array) -> void:
    output.store_32(points.size())
    output.store_buffer(points.to_byte_array())

func finish() -> void:
    RenderingServer.frame_post_draw.disconnect(sample)
    output.close()
