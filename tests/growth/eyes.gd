# Close-ups keep the profiles camera, light and rest pose across every tint.
extends "profiles.gd"

const POSES := ["front","left","right","up","down","smile","half","blink","turn_l","turn_r"]
const SHAPES := ["", "LookLeft","LookRight","LookUp","LookDown","Smile","Blink","Blink","",""]
const TILE := Vector2i(760,560)
const BROWS := {
    1: [Vector2i(300,101),Vector2i(532,167)],
    4: [Vector2i(265,101),Vector2i(534,154)],
    7: [Vector2i(286,107),Vector2i(517,156)],
    10: [Vector2i(300,87),Vector2i(531,144)]
}
const NEAR_EYES := {
    1: [Vector2i(333,265),Vector2i(411,321)],
    4: [Vector2i(378,265),Vector2i(401,321)],
    7: [Vector2i(360,265),Vector2i(395,315)],
    10: [Vector2i(399,256),Vector2i(395,322)]
}

func pose(parts: Array, index: int, centre: Vector3) -> void:
    var angle := -.38 if index == 8 else (.38 if index == 9 else 0.)
    var forward := Vector3(0,.24,1).normalized()
    camera.look_at_from_position(Vector3.UP+forward*5,Vector3.UP,Vector3.UP)
    if angle != 0.:
        var turn := Basis(Vector3.UP,angle)
        camera.transform = Transform3D(turn*camera.basis,centre+turn*(camera.position-centre))
    for part in parts:
        var weight := .5 if index == 6 else 1.
        for key in ["LookLeft","LookRight","LookUp","LookDown","Smile","Blink"]:
            var value := weight if key == SHAPES[index] else 0.
            part.set_blend_shape_value(part.find_blend_shape_by_name(key),value)
            if key == "Blink" and part.material_override:
                part.material_override.set_shader_parameter("blink",value)

func frame(day: int) -> Image:
    for i in 3: await process_frame
    await RenderingServer.frame_post_draw
    var image := root.get_texture().get_image()
    var centre := Vector2i((EYES[day][0]+EYES[day][1])*image.get_width()/1280.)
    return image.get_region(Rect2i(centre-TILE/2,TILE))

func check_blink(day: int, controls: Array[Image]) -> void:
    var gap: Vector2 = (EYES[day][1]-EYES[day][0])*2.
    for sign_x in [-1,1]:
        var eye := TILE/2 + Vector2i(gap*sign_x)
        var counts := [0,0,0]
        # A half-closed lid must cover the top of the eye instead of
        # superimposing the closed lash on the still visible pupil.
        for i in 3:
            var sample := controls[[0,6,7][i]]
            for y in range(-50,51):
                for x in range(-50,51):
                    if sample.get_pixelv(eye+Vector2i(x,y)).r < .60: counts[i] += 1
        print("blink ",day," ",sign_x," ",counts)
        if counts[0] < 3000 or counts[1] >= .85*counts[0] or counts[1] <= counts[2]:
            print("FAIL blink coverage ",day," ",sign_x)
            failed = true

func check_brows(day: int, tint: int, spring: Image, image: Image) -> void:
    # Light fur reaches into the day-ten brow boxes. Identify the dark
    # hairs in the spring control before looking at either dyed image.
    for brow in BROWS[day]:
        var hairs := 0
        var leaks := 0
        for y in range(-9,10):
            for x in range(-12,13):
                var at: Vector2i = brow + Vector2i(x,y)
                var c := spring.get_pixelv(at)
                if c.g >= .48: continue
                hairs += 1
                var delta := image.get_pixelv(at) - c
                if maxf(absf(delta.r),maxf(absf(delta.g),absf(delta.b))) > .012: leaks += 1
        if hairs < 50 or leaks:
            print("FAIL brow tint ",day," ",tint," ",brow," hairs ",hairs," leaks ",leaks)
            failed = true

func compare(day: int, tint: int, index: int, spring: Image, image: Image) -> void:
    if image.compute_image_metrics(spring,false)["max"] < 13:
        print("FAIL identical coats ",day," ",tint," ",POSES[index])
        failed = true
    if index == 0: check_brows(day,tint,spring,image)
    var gap: Vector2 = (EYES[day][1]-EYES[day][0])*2.
    # In a turn the near temple moves towards the centre of the frame.
    # Inspect the far eye visually since its lash is foreshortened.
    for sign_x in [-1,1]:
        var eye := TILE/2 + Vector2i(gap*sign_x)
        if index >= 8:
            if sign_x != (-1 if index == 8 else 1): continue
            eye = NEAR_EYES[day][index-8]
        if temple(spring,image,eye,EYES[day][2]*4,sign_x).x:
            print("FAIL temple ",day," ",tint," ",POSES[index]," side ",sign_x)
            failed = true
        var leaks := 0
        for y in range(-39,40):
            for x in range(-39,40):
                if x*x+y*y > 39*39: continue
                var at := eye + Vector2i(x,y)
                var c := image.get_pixelv(at) - spring.get_pixelv(at)
                if maxf(absf(c.r),maxf(absf(c.g),absf(c.b))) > .012: leaks += 1
        if leaks:
            print("FAIL eye tint ",day," ",tint," ",POSES[index]," side ",sign_x," pixels ",leaks)
            failed = true

func inspect_layers(day: int, parts: Array, centre: Vector3, amber: Image) -> void:
    # Show the same deformed UVs in the source atlas, effective dye mask
    # and final render. Only the local test instance uses diagnostic shaders.
    var mat: ShaderMaterial = parts[0].get_surface_override_material(0) if day == 7 else parts[0].material_override
    var original := mat.shader
    var code := original.code
    var layers := ["texture(base_map,UV).rgb","vec3(foliage)"]
    if day == 7:
        code = code.replace("float hood =", "hood =").replace("void fragment() {","void fragment() { float hood = 0.;")
        layers = ["texture(albedo_map,UV).rgb","vec3(hood)"]
    var sheet := Image.create_empty(TILE.x*3,TILE.y*3,false,Image.FORMAT_RGBA8)
    var indices := [0,6,7]
    for row in 3:
        var i: int = indices[row]
        sheet.blit_rect(amber,Rect2i(Vector2i(i%2,i/2)*TILE,TILE),Vector2i(2,row)*TILE)
    for col in 2:
        var preview := Shader.new()
        var body := code.left(code.rfind("}")).replace("render_mode cull_disabled;", "render_mode unshaded, cull_disabled;")
        if day != 7: body = body.replace("shader_type spatial;", "shader_type spatial; render_mode unshaded;")
        preview.code = body+"ALBEDO="+layers[col]+"; EMISSION=vec3(0.); }"
        mat.shader = preview
        for row in 3:
            pose(parts,indices[row],centre)
            var sample := await frame(day)
            sample.convert(Image.FORMAT_RGBA8)
            sheet.blit_rect(sample,Rect2i(Vector2i.ZERO,TILE),Vector2i(col,row)*TILE)
    mat.shader = original
    pose(parts,0,centre)
    if sheet.save_png(output.path_join("layers-%d.png" % day)) != OK: failed = true

func run() -> void:
    var actor := prepare_actor()
    if not actor: return
    for day in [1,4,7,10]:
        actor.SetAge(day,1.)
        for i in 3: await process_frame
        var centre: Vector3 = actor.find_child("Head",true,false).global_position
        var parts := [actor.find_child("Coat"+str(day),true,false)]
        if day == 7:
            parts = [actor.find_child("SoftFaceL",true,false),actor.find_child("SoftFaceR",true,false)]
        var controls: Array[Image] = []
        for tint in 3:
            actor.SetVariant(tint)
            var sheet := Image.create_empty(TILE.x*2,TILE.y*5,false,Image.FORMAT_RGBA8)
            for i in POSES.size():
                pose(parts,i,centre)
                var image := await frame(day)
                if tint == 0: controls.append(image)
                else: compare(day,tint,i,controls[i],image)
                image.convert(Image.FORMAT_RGBA8)
                sheet.blit_rect(image,Rect2i(Vector2i.ZERO,TILE),Vector2i(i%2,i/2)*TILE)
            if tint == 0: check_blink(day,controls)
            var file := "motion-%d-%d.png" % [day,tint]
            if sheet.save_png(output.path_join(file)) != OK: failed = true
            print(file)
            if tint == 2: await inspect_layers(day,parts,centre,sheet)
    if not failed: print("PASS eye motion")
    quit(1 if failed else 0)
