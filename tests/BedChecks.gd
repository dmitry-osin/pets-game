# Isolated --fixed-fps 60. bed32- and tuck32- run twice in the same folder.
extends "NeedsChecks.gd"

var bed: Node3D
var lamp: Node3D
var quilt: MeshInstance3D
var pillow: MeshInstance3D
var pet: Node3D
var events: Array[int] = []

# A synthetic press does not hold the OS mouse button. Ignore desktop hover
# during the scripted drag, but deliver all held motion and button events.
class DragGuard extends Node:
    func _input(event: InputEvent) -> void:
        if event is InputEventMouseMotion and event.button_mask==0:
            get_viewport().set_input_as_handled()

func at_bed(offset: Vector3) -> Vector2:
    return camera.unproject_position(bed.to_global(offset))

func edge() -> Vector2:
    return at_bed(Vector3(1.19,1,.26))

func switch_light() -> void:
    click(camera.unproject_position(lamp.to_global(Vector3(0,2,0))))
    await frames(25)

func exercise(previous: Dictionary) -> void:
    suite = "02-32/Bed"
    bed = world.get_node("Layout/Bedroom/Scenery/Bed")
    lamp = bed.get_node("../Lantern")
    quilt = bed.get_node("Model/Quilt")
    pillow = bed.get_node("Model/Pillow")
    pet = world.get_node("Target")
    bed.Requested.connect(func(result: int): events.append(result))
    hints = world.get_node("Wish/View")
    cloud = hints.get_node("Cloud")
    meadow = world.get_node("Meadow")
    var frame := bed.get_node("Model/Cradle") as MeshInstance3D
    check(frame.get_aabb().size.x>3.6 and frame.get_aabb().size.x<4.2,"bed dimensions in metres")
    check(quilt.get_blend_shape_count()==1 and quilt.mesh.get_blend_shape_name(0)=="Tucked","quilt import")
    current_scene.set_process(false)
    move(Vector2(160,700))
    await frames(3)
    if !previous.is_empty():
        check(route.Current==0 and previous.Bed.InBed and pillow.position.y<-.09,"restored at pillow")
        if !previous.Bed.Covered:
            check(!previous.Bed.LampOn and !lamp.get_node("Stars").visible,"restored manual off")
        else:
            check(previous.Bed.LampOn and lamp.get_node("Glow").light_energy<1,"restored dim night light")
        check(events.is_empty(),"no replay")
        if previous.Bed.Covered:
            check(quilt.get_blend_shape_value(0)>.98, "restored cover")
        else:
            check(previous.Bed.Selected and quilt.material_overlay!=null,"restored selection")
            click(point(head))
            await frames(10)
            check(events==[1],"resume chosen edge")
        return
    await step(6)
    if folder.contains("tuck32-") or folder.contains("half50-"):
        await ready_for_sleep()
        return
    if folder.contains("offer32-"):
        click(point(apple_at(meadow)))
        await map_to(0)
        click(point(head))
        await frames(4)
        await switch_light()
        check(lamp.get_node("Stars").visible,"lamp interrupts apple before bite")
        await walk()
        return
    await map_to(0)
    await shot("room")
    await switch_light()
    check(lamp.get_node("Stars").visible,"daytime on")
    await switch_light()
    check(!lamp.get_node("Stars").visible,"daytime off")
    await step(600)
    await frames(30)
    check(lamp.get_node("Stars").visible,"automatic evening")
    await shot("lamp")
    await switch_light()
    await map_to(1)
    await map_to(0)
    check(!lamp.get_node("Stars").visible,"manual off on return")
    await walk()
    var before: float = world.Fatigue
    var spot := point(head)+Vector2.UP*17
    button(spot,true)
    move(spot+Vector2.RIGHT*20,true)
    await frames(10)
    await step(4)
    button(spot,false)
    check(absf(world.Fatigue-before+4)<.01,"stroking in bed is still petting")
    await frames(30)
    before = world.Fatigue
    spot = point(pet.find_child("Body03",true,false))+Vector2.DOWN*6
    button(spot,true)
    move(spot+Vector2.RIGHT*16,true)
    await frames(10)
    await step(2)
    button(spot,false)
    check(absf(world.Fatigue-before-3)<.01,"tickling in bed is still active")
    await frames(30)
    var start := edge()
    button(start,true)
    move(start+Vector2(-56,42),true)
    await frames(12)
    button(start+Vector2(-56,42),false)
    await frames(38)
    check(events.is_empty() and quilt.get_blend_shape_value(0)==0,"released short")
    button(edge(),true)
    move(point(head),true)
    await frames(10)
    check(quilt.get_blend_shape_value(0)>.12, "fabric follows pointer")
    key(KEY_ESCAPE)
    button(point(head),false)
    await frames(36)
    check(!paused and events.is_empty() and quilt.get_blend_shape_value(0)==0,"cancel drag")
    click(edge())
    await frames(2)
    check(quilt.material_overlay!=null,"selected")
    key(KEY_ESCAPE)
    await frames(3)
    check(!paused and quilt.material_overlay==null and events.is_empty(),"cancel selection")
    await pull()
    await frames(33)
    check(events==[1] and quilt.get_blend_shape_value(0)>.7,"request table")
    check(world.get_node("Layout/Bedroom/Tray").visible and world.get_node("Layout/Bedroom/BedCup").Level==1,"early cover opens tray")
    move(Vector2(160,700))
    await frames(5)
    await shot("peek")
    if DisplayServer.get_name() != "headless":
        await check_back_covered()
    await frames(70)
    check(quilt.get_blend_shape_value(0)==0 and pillow.position.y<-.09,"peeks out")
    click(camera.unproject_position(Vector3(2,0,1.3)))
    await frames(18)
    check(pillow.position.y==0 and pet.position.y==0,"floor exit")
    await cancel_carry()
    await carry(at_bed(Vector3(0,.8,0)))
    check(pillow.position.y<-.09,"carry in")
    await carry(camera.unproject_position(Vector3(2,0,1.3)))
    check(pillow.position.y==0 and pet.position.y==0,"carry out")
    await carry(at_bed(Vector3(0,.8,0)))
    await map_to(1)
    check(pillow.position.y==0 and pet.position.y==0,"room exit")
    await map_to(0)
    await carry(at_bed(Vector3(0,.8,0)))
    click(edge())
    await checkpoint(false)

func walk() -> void:
    click(at_bed(Vector3(-.25,.84,.12)))
    var climbing := false
    var upper := false
    for i in 1150:
        await process_frame
        if !climbing and pet.position.y>.32:
            climbing = true
            await shot("climb")
        if !upper and pet.position.y>.73:
            upper = true
            await shot("upper")
        if pillow.position.y<-.09: break
    await frames(40)
    check(climbing and upper and pillow.position.y<-.09 and events.is_empty(),"stairs and pillow")
    move(Vector2(160,700))
    await frames(6)
    await shot("rest")

func lift_pet() -> DragGuard:
    var guard := DragGuard.new()
    current_scene.add_child(guard)
    button(point(head),true)
    OS.delay_msec(535)
    await frames(6)
    check(world.get_node("PointerRouter").CapturedId==pet.get_instance_id(),"pet owns drag")
    return guard

func cancel_carry() -> void:
    var mattress := bed.get_node("Model/Mattress") as MeshInstance3D
    var centre := at_bed(Vector3(0,.8,0))
    var floor_point := camera.unproject_position(Vector3(2,0,1.3))
    var guard := await lift_pet()
    move(centre,true)
    check(mattress.material_overlay!=null,"highlight on entry before the next physics tick")
    await frames(4)
    move(floor_point,true)
    check(mattress.material_overlay==null,"clear on exit before the next physics tick")
    move(centre,true)
    await frames(4)
    check(mattress.material_overlay!=null,"highlight on return")
    key(KEY_SPACE)
    await frames(3)
    check(paused and mattress.material_overlay==null,"cancel clears highlight while paused")
    key(KEY_SPACE)
    button(centre,false)
    guard.queue_free()
    await frames(110)
    check(pillow.position.y==0 and pet.position.y==0,"no placement after cancellation")

func carry(dest: Vector2) -> void:
    var guard := await lift_pet()
    move(dest,true)
    await frames(34)
    if dest==at_bed(Vector3(0,.8,0)):
        check(bed.get_node("Model/Mattress").material_overlay!=null,"green mattress")
    else:
        check(bed.get_node("Model/Mattress").material_overlay==null,"no highlight over floor")
    if !captures.has("lift"): await shot("lift")
    button(dest,false)
    guard.queue_free()
    check(bed.get_node("Model/Mattress").material_overlay==null,"clear on release")
    await frames(110)

func pull() -> void:
    button(edge(),true)
    move(point(head),true)
    await frames(17)
    button(point(head),false)

func checkpoint(covered: bool) -> void:
    await frames(5)
    key(KEY_SPACE)
    for i in 160:
        await process_frame
        OS.delay_msec(8)
        var data := read_save()
        if data.has("Bed") and data.Bed.InBed and data.Bed.Covered==covered and data.Bed.Selected!=covered:
            check(data.Bed.LampOn==covered and paused,"saved light")
            return
    check(false,"bed checkpoint")

func ready_for_sleep() -> void:
    await step(115)
    click(point(apple_at(meadow)))
    click(point(head))
    await frames(78)
    click(mug(meadow))
    click(point(head))
    await frames(94)
    click(point(head))
    await frames(75)
    for dt in [300,5,115,5,35,5,30]: await step(dt)
    expect("Sleep")
    click(cloud.get_global_rect().get_center())
    await travel(0)
    check(pillow.position.y==0 and bed.get_node("Model/Mattress").material_overlay!=null,"hint only")
    await shot("guide")
    await frames(72)
    await walk()
    move(edge())
    await frames(14)
    var face := bed.to_local(head.global_position)
    var shoulders := bed.to_local(pet.find_child("Body02",true,false).global_position)
    # Measure in day-seven model units. Keep the original bounds at full size.
    var gap: Vector3 = (shoulders-face)/pet.get_node("Model").scale
    print("pillow day=",pet.AgeDay," gap=",gap)
    check(gap.x>.59 and -gap.z>.48,"cheek clears body while looking at quilt")
    await shot("look")
    move(Vector2(160,700))
    if folder.contains("half50-"):
        # Release below the body so the pointer alone cannot cover the pet.
        var target := at_bed(Vector3(-.22,1.37,.18))
        var start := at_bed(Vector3(.72,1,0))
        var across := (target-start).normalized().orthogonal()
        var away := start.lerp(target,.8)+across*start.distance_to(target)*2.5
        button(edge(),true)
        move(away,true)
        await frames(15)
        button(away,false)
        await frames(32)
        check(events.is_empty() and quilt.get_blend_shape_value(0)==0,"release away from bed cancels")
        for amount in [.49,.51]:
            var drop := start.lerp(target,amount)+across*start.distance_to(target)*.68
            button(edge(),true)
            if amount<.5:
                move(start.lerp(target,.8),true)
                await frames(8)
            move(drop,true)
            await frames(15)
            await shot("pull-"+str(amount))
            button(drop,false)
            if amount<.5:
                await frames(26)
                check(events.is_empty() and quilt.get_blend_shape_value(0)==0,"short pull springs back")
    else:
        click(edge())
        await frames(6)
        check(events.is_empty(),"selection alone")
        click(point(head))
    await frames(40)
    check(events==[2] and quilt.get_blend_shape_value(0)>.99,"sleep after covering")
    if events!=[2]: return
    check(lamp.get_node("Glow").light_energy>0 and lamp.get_node("Glow").light_energy<1,"dim")
    move(Vector2(160,700))
    await frames(6)
    await shot("tuck")
    if DisplayServer.get_name() != "headless":
        await check_back_covered()
    var chest := pet.find_child("Body02",true,false) as Node3D
    var upper_breath := 0.0
    var lower_breath := 0.0
    var low := 1.0
    var high := -1.0
    for i in 150:
        await process_frame
        if quilt.position.y < low: lower_breath = chest.global_position.y
        if quilt.position.y > high: upper_breath = chest.global_position.y
        low = minf(low,quilt.position.y)
        high = maxf(high,quilt.position.y)
    check(high-low>.04 and upper_breath-lower_breath>.025,"breathing follows chest")
    await switch_light()
    click(camera.unproject_position(Vector3(2,0,1.3)))
    await frames(15)
    check(events==[2] and quilt.get_blend_shape_value(0)>.99 and pillow.position.y<-.09,"night blocks floor exit")
    check(lamp.get_node("Glow").light_energy>0,"night blocks light switch")
    # NightChecks twice34 exercises drag with the light off on the following day.
    await checkpoint(true)

func check_back_covered() -> void:
    # Highlight only the back, leaving the head and the quilt's yellow stars alone.
    var marker := StandardMaterial3D.new()
    marker.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
    marker.albedo_color = Color.MAGENTA
    var originals := {}
    for i in range(2, 6):
        var part := pet.find_child("Plush0"+str(i),true,false) as MeshInstance3D
        originals[part] = part.material_override
        part.material_override = marker
    # The new forms use one continuous surface. UV2.x tracks the back in rest space.
    for coat in pet.find_children("Coat*", "MeshInstance3D", true, false):
        if not coat.is_visible_in_tree() or coat.layers == 0: continue
        var mask := ShaderMaterial.new()
        mask.shader = Shader.new()
        mask.shader.code = """shader_type spatial;
render_mode unshaded;
void fragment() {
    ALBEDO = UV2.x > .10 ? vec3(1.,0.,1.) : vec3(0.);
}"""
        originals[coat] = coat.material_override
        coat.material_override = mask
    await process_frame
    await RenderingServer.frame_post_draw
    var image := root.get_texture().get_image()
    for part in originals:
        part.material_override = originals[part]
    var centre := at_bed(Vector3(0,1.3,0))
    var extent := int(centre.distance_to(at_bed(Vector3(1.7,1.3,0))))
    var area := Rect2i(Vector2i(centre)-Vector2i.ONE*extent,Vector2i.ONE*extent*2)
    area = area.intersection(Rect2i(Vector2i.ZERO,image.get_size()))
    var exposed := 0
    for y in range(area.position.y,area.end.y):
        for x in range(area.position.x,area.end.x):
            var c := image.get_pixel(x,y)
            if c.r>.8 and c.g<.4 and c.b>.8: exposed += 1
    check(area.has_area() and exposed==0,"exposed back pixels: "+str(exposed))
