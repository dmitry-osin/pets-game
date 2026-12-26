extends "ChangeChecks.gd"

var tints: Dictionary = {}

func compare_guests(parent: Node, prefix: String) -> void:
    for id in range(1,9):
        var guest := parent.get_node_or_null(prefix+str(id)) as Node3D
        check(guest!=null and guest.is_visible_in_tree(),"visible "+prefix+str(id))
        if !guest: continue
        var wing := guest.get_node("RightWings/ButterflyWingR") as MeshInstance3D
        var tint: Color = wing.material_override.get_shader_parameter("base_tint")
        if prefix=="Friend":
            tints[id] = tint
        else:
            check(tints.has(id) and tints[id]==tint,"same wing colour "+str(id))

func exercise(previous: Dictionary) -> void:
    check(previous.Life.Story.Generation==10,"nine completed stories")
    await frames(90)
    compare_guests(world.get_node("Layout/Grove/Scenery/WonderTree/Friends"),"Friend")
    check(tints.size()==8 and tints[1]!=tints[2] and tints[2]!=tints[3] and tints[1]!=tints[3],"three colours")
    await shot("before")
    await super.exercise(previous)

func choose(point: int, delay: int=4) -> void:
    click(scene.Point(point))
    await flush()
    await frames(delay)

func flying(resumed: bool) -> void:
    # The second branch holds the ninth and tenth stories.
    check(!resumed and flower_tree.Memories==2 and !flower_tree.Lit,"tenth permanent flower")
    await frames(190)
    await choose(9)
    await choose(21,55)
    check(nest.Phase==14,"tenth gift")
    await choose(24,36)
    var stage := scene.get_node("Metamorphosis")
    compare_guests(stage,"GardenGuest")
    await shot("decor")
    await choose(26,144)
    await choose(25,112)
    await choose(24)
    check(nest.Phase==16,"tenth flower")
    compare_guests(stage,"GardenGuest")
    await shot("plant")
    mouse(scene.Point(40),true)
    drag(Vector2(5,2))
    mouse(Vector2(5,2),false)
    await flush()
    check(read_save().Life.Rewards.Places.is_empty(),"cancel flower at edge")
    compare_guests(stage,"GardenGuest")
    await choose(40)
    await choose(70)
    await choose(26,130)
    var placed: Array = read_save().Life.Rewards.Places
    check(nest.Phase==17 and placed.size()==1 and placed[0].Kind.Owner==10,"tenth flower saved")
    await choose(26)
    await choose(5,40)
    check(nest.Phase==18,"return after portrait")
    compare_guests(stage,"GardenGuest")
    await shot("after")
