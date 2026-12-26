extends SceneTree

var page: Control
var dest: String

func _initialize():
    start.call_deferred()

func label_at(s: String, x: int, y: int, width: int, font: int, color: String = "#223954"):
    var tag := Label.new()
    tag.text = s
    tag.position = Vector2(x, y)
    tag.size = Vector2(width, font + 8)
    tag.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
    tag.add_theme_color_override("font_color", Color(color))
    tag.add_theme_font_size_override("font_size", font)
    page.add_child(tag)

func picture(file: String, x: float, y: float, region: Rect2, zoom: float):
    var tex := AtlasTexture.new()
    tex.atlas = ImageTexture.create_from_image(Image.load_from_file(dest.path_join(file + ".png")))
    tex.region = region
    var panel := TextureRect.new()
    panel.texture = tex
    panel.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
    panel.position = Vector2(x, y)
    panel.size = region.size * zoom
    page.add_child(panel)

func start():
    root.content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
    root.size = Vector2i(1280, 800)
    dest = OS.get_cmdline_user_args()[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(dest.path_join(".pets-test")):
        quit(2)
        return
    page = Control.new()
    root.add_child(page)
    var back := ColorRect.new()
    back.size = Vector2(1280, 800)
    back.color = Color("#f9fbfe")
    page.add_child(back)
    label_at("Как растёт Листочек", 0, 12, 1280, 31)
    label_at("Четыре формы в Godot     /     одна камера и одинаковый масштаб", 0, 57, 1280, 18, "#4a6582")
    for i in 4:
        var day: int = [1, 4, 7, 10][i]
        var x := 18 + 312 * i
        label_at("День " + str(day), x, 111, 308, 23)
        label_at(["Малыш из ZIP", "Hyper3D", "Знакомый Листочек", "Hyper3D"][i], x, 143, 308, 17, "#4a6582")
        picture("day" + str(day), x, 186, Rect2(330, 0, 1900, 1440), 308.0/1900)
        picture("oblique" + str(day), x, 425, Rect2(330, 0, 1900, 1440), 308.0/1900)
        label_at(["Три пары лапок", "Светлые точки", "Цветочки на спинке", "Крупные листики"][i], x, 671, 308, 17)
    label_at("Игровой скелет    •    фактура ворса из версии 0.2    •    весенняя окраска", 0, 742, 1280, 18, "#4a6582")
    for i in 4: await process_frame
    await RenderingServer.frame_post_draw
    var img := root.get_texture().get_image().get_region(Rect2i(0, 0, 1280, 800))
    if img.save_png(dest.path_join("fleece.png")) != OK:
        quit(1)
        return
    for child in page.get_children():
        if child != back: child.queue_free()
    await process_frame
    label_at("Глаза при смене окраски", 0, 7, 1280, 28)
    for i in 4:
        var day: int = [1, 4, 7, 10][i]
        var x := 18 + 312 * i
        label_at("День " + str(day), x, 51, 308, 19)
        var centre: Vector2 = [Vector2(270,246),Vector2(272,225),Vector2(242,208),Vector2(263,198)][i]
        var area := Rect2(centre*4 - Vector2(335,255),Vector2(670,510))
        for tint in 3:
            var file := "oblique%d" % day if tint == 0 else "eyes%d-%d" % [day,tint]
            picture(file,x,83+237*tint,area,308./670.)
    for i in 4: await process_frame
    await RenderingServer.frame_post_draw
    img = root.get_texture().get_image().get_region(Rect2i(0,0,1280,800))
    quit(0 if img.save_png(dest.path_join("eyes.png")) == OK else 1)
