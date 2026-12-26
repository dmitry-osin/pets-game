# Keep the genuine bedroom pose, gestures and light. Move only the inspection lens.
extends "NightChecks.gd"

func portrait(label: String) -> void:
    var lens := Camera3D.new()
    current_scene.add_child(lens)
    lens.set_orthogonal(1.38, .05, 30)
    lens.global_basis = camera.global_basis
    lens.global_position = head.global_position + lens.global_basis.z * 4
    lens.make_current()
    await frames(2)
    await shot(label)
    if label == "sleep": await check_eyes(lens)
    camera.make_current()
    lens.queue_free()

func check_eyes(lens: Camera3D) -> void:
    # The blue vertex channel identifies the eye patches in bind_study.py.
    # Compare visible pixels with and without the quilt under the same camera.
    var skin := pet.find_child("Coat1", true, false) as MeshInstance3D
    var material := skin.material_override
    var mask := ShaderMaterial.new()
    mask.shader = Shader.new()
    mask.shader.code = """shader_type spatial;
render_mode unshaded;
void fragment() {
    bool eye = COLOR.b > .98 && length(COLOR.rg - .5) < .20;
    ALBEDO = eye ? vec3(1.,0.,1.) : vec3(0.);
}"""
    skin.material_override = mask
    var counts: Array[int] = []
    for covered in [true, false]:
        quilt.visible = covered
        await frames(3)
        await RenderingServer.frame_post_draw
        var image := root.get_texture().get_image()
        captures["mask-" + str(covered)] = image
        var point := Vector2i(lens.unproject_position(head.global_position))
        var radius := int(image.get_height()*.46)
        var box := Rect2i(point - Vector2i.ONE*radius, Vector2i.ONE*radius*2)
        box = box.intersection(Rect2i(Vector2i.ZERO, image.get_size()))
        var count := 0
        for x in range(box.position.x, box.end.x):
            for y in range(box.position.y, box.end.y):
                var c := image.get_pixel(x,y)
                if c.r>.8 and c.g<.35 and c.b>.8: count += 1
        counts.append(count)
    quilt.visible = true
    skin.material_override = material
    print("eye pixels with/without quilt ", counts)
    check(counts[1] > 50 and counts[0] > counts[1]*.92, "quilt across eyes")

func exercise(previous: Dictionary) -> void:
    suite = "03-12/sleepface03"
    check(previous.get("Version") == 23 and int(previous.Pet.Day) == 1, "newborn")
    bind_bed()
    night = room.get_node("Night")
    hud = current_scene.get_node("WorldHud")
    await map_to(0)
    await carry(at_bed(Vector3(0,.8,0)))
    check(pillow.position.y < -.09, "on pillow")
    await portrait("pillow")
    await show_tray()
    await bite()
    await sip()
    await pull()
    await until_time(1.8)
    await portrait("sleep")
    await check_back_covered()
    await until_time(6.3)
    await portrait("waking")
    await until_time(8)
    await frames(20)
    check(pet.AgeDay == 2 and pet.position.y < .03, "awake")
