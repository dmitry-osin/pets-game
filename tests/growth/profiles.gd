# Orthographic regression check. All days share the same lens, pose and background.
extends SceneTree

var camera := Camera3D.new()
var output: String
var failed := false
var head_width := 0

# Reference centres on the 640 x 360 oblique view. Each disc samples the
# sclera, iris and highlight independently of the material's own mask.
const EYES := {
    1: [Vector2(240,238), Vector2(302,254), 14],
    4: [Vector2(239,219), Vector2(304,231), 14],
    7: [Vector2(212,203), Vector2(274,215), 13],
    10: [Vector2(228,190), Vector2(299,206), 15],
}

# Crown, back and both antenna leaves on the same oblique view.
const FLEECE := {
    1: [Vector2(270,192), Vector2(350,253), Vector2(265,162), Vector2(307,173)],
    4: [Vector2(267,172), Vector2(356,236), Vector2(245,123), Vector2(315,132)],
    7: [Vector2(246,152), Vector2(413,204), Vector2(215,119), Vector2(305,124)],
    10: [Vector2(269,138), Vector2(412,194), Vector2(225,89), Vector2(321,94)],
}
var palettes := {}

# Bridge, forehead and both cheeks. The other three ages set the skin tone.
const MUZZLE := {
    1: [Vector2(270,240), Vector2(240,214), Vector2(309,288), Vector2(222,266)],
    4: [Vector2(271,223), Vector2(236,191), Vector2(314,262), Vector2(215,246)],
    7: [Vector2(242,208), Vector2(210,177), Vector2(280,246), Vector2(187,224)],
    10: [Vector2(262,199), Vector2(223,162), Vector2(307,244), Vector2(200,215)],
}
var faces := {}

func sample_regions(image: Image, locations: Array) -> Array[Color]:
    var scale := image.get_width()/640.0
    var radius := roundi(4*scale)
    var samples: Array[Color] = []
    for location in locations:
        var centre := Vector2i(location * scale)
        var total := Color(0,0,0,0)
        for x in range(-radius,radius+1):
            for y in range(-radius,radius+1):
                total += image.get_pixelv(centre + Vector2i(x,y))
        samples.append(total / float((2*radius+1)**2))
    return samples

func sample_palette(day: int, tint: int, image: Image) -> void:
    palettes[Vector2i(day,tint)] = sample_regions(image,FLEECE[day])
    faces[Vector2i(day,tint)] = sample_regions(image,MUZZLE[day])

func check_muzzle(tint: int) -> void:
    for i in MUZZLE[7].size():
        var target := Color(0,0,0,0)
        for day in [1,4,10]:
            target += faces[Vector2i(day,tint)][i] / 3.
        var actual: Color = faces[Vector2i(7,tint)][i]
        var hue := absf(wrapf(actual.h-target.h,-.5,.5)) * 360.
        if hue > 4.5 or absf(actual.s-target.s) > .08 or absf(actual.v-target.v) > .08:
            print("FAIL muzzle tint=",tint," region=",i," expected=",target," actual=",actual)
            failed = true

func check_palettes() -> void:
    for tint in 3:
        check_muzzle(tint)
        var reference: Array = palettes[Vector2i(7,tint)]
        for day in [1,4,10]:
            var samples: Array = palettes[Vector2i(day,tint)]
            for i in samples.size():
                var target: Color = reference[i]
                var actual: Color = samples[i]
                var hue := absf(wrapf(actual.h-target.h,-.5,.5)) * 360.
                # The spring back alternates light and dark natural bands.
                var tolerance := 15. if tint == 0 and i == 1 else 6.
                if hue > tolerance or absf(target.v-actual.v) > .13 or absf(target.s-actual.s) > .16:
                    print("FAIL palette day=",day," tint=",tint," region=",i," expected=",target," actual=",actual)
                    failed = true

func temple(before: Image, after: Image, centre: Vector2i, radius: int, direction: int) -> Vector2i:
    var counts := Vector2i.ZERO
    for dx in range(int(radius*1.1),int(radius*1.80)):
        for dy in range(-radius,radius):
            var p := centre + Vector2i(dx*direction,dy)
            var c := after.get_pixelv(p)
            var spring := before.get_pixelv(p)
            if absf(spring.b-c.b) >= .012 or absf(spring.r-c.r) >= .012: continue
            if c.g > .35 and c.g-c.b > .16 and absf(c.r-c.g) < .043:
                # Clipping red to 255 compresses the hue of bright cream.
                if c.r == 1. and c.r > c.g and c.b > .7:
                    counts.y += 1
                else:
                    counts.x += 1
    return counts

func check_tints(actor: Node3D, day: int) -> void:
    var before := root.get_texture().get_image()
    sample_palette(day,0,before)
    var scale := before.get_width()/640.0
    var radius := int(EYES[day][2] * scale)
    for tint in [1,2]:
        actor.SetVariant(tint)
        for i in 4: await process_frame
        await RenderingServer.frame_post_draw
        var after := root.get_texture().get_image()
        sample_palette(day,tint,after)
        var changed := 0
        for y in range(0,after.get_height(),12):
            for x in range(0,after.get_width(),12):
                if absf(after.get_pixel(x,y).g - before.get_pixel(x,y).g) > .05: changed += 1
        if changed < 50:
            print("FAIL coat did not change ",day," ",tint)
            failed = true
        var counts := [0,0]
        for side in 2:
            var centre := Vector2i(EYES[day][side] * scale)
            for y in range(-radius,radius+1):
                for x in range(-radius,radius+1):
                    if x*x+y*y > radius*radius: continue
                    var p := centre + Vector2i(x,y)
                    var diff := before.get_pixelv(p) - after.get_pixelv(p)
                    if maxf(absf(diff.r),maxf(absf(diff.g),absf(diff.b))) > .012:
                        counts[side] += 1
        print("eye changes ",day," ",tint," ",counts)
        if counts != [0,0]: failed = true
        # Inspect the temples between lashes and hood in both non-spring coats.
        var fringe := Vector2i.ZERO
        for side in 2:
            var centre := Vector2i(EYES[day][side] * scale)
            fringe += temple(before,after,centre,radius,1 if side else -1)
        print("green fringe ",day," ",tint," ",fringe.x," bright cream ",fringe.y)
        if fringe.x > 0: failed = true
        if day == 7 or day == 1:
            # Both source atlases have a stray stroke inside the left sclera.
            var inner := Vector2(284.75,221) if day == 7 else Vector2(316.25,262)
            var outer := Vector2(287.5,220) if day == 7 else Vector2(318,262)
            var white := after.get_pixelv(Vector2i(inner * scale))
            var lash := after.get_pixelv(Vector2i(outer * scale))
            print("sclera and lash ", white, " ", lash)
            if white.r < .75 or lash.r > .6: failed = true
        if day == 10:
            var pollen := Vector2i(Vector2(395.5,217.5)*scale)
            var delta := after.get_pixelv(pollen) - before.get_pixelv(pollen)
            if maxf(absf(delta.r),maxf(absf(delta.g),absf(delta.b))) > .012:
                print("FAIL pollen highlight ",tint)
                failed = true
        if after.save_png(output.path_join("eyes%d-%d.png" % [day,tint])) != OK: failed = true
    actor.SetVariant(0)

func _initialize() -> void:
    run.call_deferred()

func capture(label: String, direction: Vector3) -> Rect2i:
    var focus := Vector3(0, 1.0, 0)
    camera.look_at_from_position(focus + direction.normalized() * 5, focus, Vector3.UP)
    for i in 4: await process_frame
    await RenderingServer.frame_post_draw
    var im := root.get_texture().get_image()
    var bg := im.get_pixel(0, 0)
    var bounds := Rect2i()
    for y in range(0, im.get_height(), 3):
        for x in range(0, im.get_width(), 3):
            var c := im.get_pixel(x, y)
            if absf(c.r-bg.r) + absf(c.g-bg.g) + absf(c.b-bg.b) > .09:
                var p := Vector2i(x, y)
                bounds = bounds.expand(p) if bounds.has_area() else Rect2i(p, Vector2i.ONE)
    if label == "front1": head_width = bounds.size.x
    print(label, " ", bounds)
    if im.save_png(output.path_join(label + ".png")) != OK or !bounds.has_area():
        failed = true
    return bounds

func prepare_actor() -> Node3D:
    if OS.get_cmdline_user_args().size() != 1:
        quit(2)
        return null
    output = OS.get_cmdline_user_args()[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(output.path_join(".pets-test")) or DisplayServer.get_name() == "headless":
        quit(2)
        return null
    root.add_child(camera)
    camera.set_orthogonal(2.42, .05, 30)
    camera.environment = Environment.new()
    camera.environment.background_mode = Environment.BG_COLOR
    camera.environment.background_color = Color("#e2e9f2")
    camera.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
    camera.environment.ambient_light_color = Color.WHITE
    camera.environment.ambient_light_energy = .56
    camera.make_current()
    var light := DirectionalLight3D.new()
    root.add_child(light)
    light.rotation_degrees = Vector3(-50, 8, 0)
    light.light_energy = .49
    var actor := load("res://leaf/Leaf.tscn").instantiate() as Node3D
    root.add_child(actor)
    # Pointer motion would move the face away from the fixed sample regions.
    actor.get_node("Gaze").set_process_unhandled_input(false)
    actor.get_node("Motion").active = false
    var player := actor.get_node("Model/AnimationPlayer") as AnimationPlayer
    player.play("Idle")
    player.seek(.1, true)
    player.speed_scale = 0
    actor.get_node("Face").set_process(false)
    actor.SetVariant(0)
    return actor

func run() -> void:
    var actor := prepare_actor()
    if not actor: return
    var player := actor.get_node("Model/AnimationPlayer") as AnimationPlayer
    var side := Vector3(.6, .10, .8)
    var widths: Array[int] = []
    var first := Rect2i()
    for day in range(1, 11):
        actor.SetAge(day, 1.0)
        var bounds := await capture("day%d" % day, side)
        widths.append(bounds.size.x)
        if actor.find_child("ButtonNose",true,false).layers != 0:
            failed = true
        if day == 1: first = bounds
        if day in [1, 4, 7, 10]:
            await capture("oblique%d" % day, Vector3(0,.24,1))
            await check_tints(actor,day)
            await capture("front%d" % day, Vector3(-.8, .10, .6))
    check_palettes()
    for day in [1,4,10]:
        actor.SetAge(day, 1.0)
        var mesh := actor.find_child("Coat" + str(day), true, false) as MeshInstance3D
        if !mesh or mesh.get_blend_shape_count() != 13 or mesh.mesh.get_faces().size() != 150000:
            failed = true
            continue
        var face := actor.find_child("SoftFaceL",true,false) as MeshInstance3D
        var reference := face.get_surface_override_material(0) as ShaderMaterial
        var coat := mesh.material_override as ShaderMaterial
        for channel in ["albedo_map","normal_map","orm"]:
            var source = reference.get_shader_parameter(channel)
            if source == null or coat.get_shader_parameter("velvet_" + channel) != source:
                print("FAIL velvet atlas ",day," ",channel)
                failed = true
        for key in ["Blink", "Nibble", "Sip"]:
            var index := mesh.find_blend_shape_by_name(key)
            mesh.set_blend_shape_value(index, 1.)
            if key == "Blink": mesh.material_override.set_shader_parameter("blink", 1.)
            await capture(key + str(day), Vector3(0, .13, 1))
            mesh.set_blend_shape_value(index, 0.)
            if key == "Blink": mesh.material_override.set_shader_parameter("blink", 0.)
        actor.SetVariant(2)
        await capture("amber" + str(day), side)
        actor.SetVariant(0)
    actor.SetAge(1,1.)
    player.play("GreetingWave")
    player.seek(.7, true)
    await capture("hello", Vector3(0,.15,1))
    await capture("helloSide", side)
    player.play("WakeStretch")
    player.seek(.33,true)
    for day in [3,6,9]:
        var last_size := 0.
        for progress in [0.,.25,.5,.75,1.]:
            actor.SetAge(day, progress)
            if actor.BodySize < last_size:
                failed = true
            last_size = actor.BodySize
            var count := 0
            for skin in actor.find_children("Coat*", "MeshInstance3D", true, false):
                if skin.visible and skin.layers != 0: count += 1
            if actor.find_child("SoftFaceL",true,false).layers != 0: count += 1
            if count != 1:
                print("FAIL overlapping forms ", day, " ", progress)
                failed = true
            await capture("wake%d_%d" % [day,roundi(progress*100)], side)
        actor.SetAge(day, .5)
        actor.SetAge(7, 1.)
        for part in actor.find_children("Coat*", "MeshInstance3D", true, false):
            if part.visible: failed = true
    actor.SetAge(7,1.)
    player.play("Idle")
    player.seek(.1,true)
    var nose := actor.find_child("ButtonNose",true,false) as MeshInstance3D
    if nose.layers != 0 or !actor.find_child("Nose",true,false):
        print("FAIL visible nose or missing contact marker")
        failed = true
    await process_frame
    var centre: Vector3 = actor.find_child("Head",true,false).global_position
    camera.size = 1.48
    for angle in [Vector3(0,.1,1),Vector3(1,.1,.1)]:
        camera.look_at_from_position(centre + angle.normalized()*5,centre,Vector3.UP)
        for i in 4: await process_frame
        await RenderingServer.frame_post_draw
        var pic := root.get_texture().get_image()
        if pic.save_png(output.path_join("face%d.png" % int(angle.x))) != OK: failed = true
    var share := float(head_width) / maxi(1, first.size.x)
    var length_ratio := float(first.size.x) / maxi(1, widths[6])
    print("head/length %.3f, day1/day7 %.3f" % [share, length_ratio])
    # The two eyes and the cheeks are on a tilted head. Use the full frontal
    # silhouette (the hood is the widest part), not an arbitrary horizontal slice.
    if share < .53 or share > .69 or length_ratio >= .72:
        print("FAIL hatchling proportions")
        failed = true
    for i in range(1, widths.size()):
        if widths[i] <= widths[i-1] or widths[i] - widths[i-1] > .11 * widths[6]:
            print("FAIL growth at day ", i+1)
            failed = true
    if !failed: print("PASS growth profiles")
    quit(1 if failed else 0)
