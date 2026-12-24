extends "../GalleryChecks.gd"

func run() -> void:
    folder = OS.get_cmdline_user_args()[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")):
        quit(2)
        return
    path = folder.path_join("world/world.json")
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(90)
    var data = read_save()
    check(data.get("Revision", 0)==expected_revision(folder) and current_scene.get_node("Start").visible,"restored before continue")
    check(current_scene.get_node("Pause/Panel/Settings/Recovered").visible,"recovery notice")
    if failures:
        quit(1)
        return
    click(current_scene.get_node("Start/Continue").get_global_rect().get_center())
    await frames(125)
    world = current_scene.get_node("World")
    route = world.get_node("Travel")
    camera = world.get_node("Camera")
    atlas = world.get_node("WorldMap")
    book = world.get_node("Album")
    gallery = book.get_node("Gallery")
    check(data.Catalog.Originals.size()==5 and data.Draft!=null,"five plus draft")
    press("Album")
    await frames(45)
    if !book.Pages:
        click(book.TabPoint())
        await frames(40)
    click(book.WorkPoint(0))
    for i in [4, 3, 2, 1, 0]:
        await wait_image(data.Catalog.Originals[i])
        if i>0: key(KEY_RIGHT)
    key(KEY_ESCAPE)
    await frames(45)
    key(KEY_ESCAPE)
    await frames(45)
    await map_to(2)
    easel = world.get_node("Layout/Studio/Scenery/Easel")
    canvas = easel.get_node("Canvas")
    check(canvas.material_override.albedo_texture!=null,"draft texture")
    if await enter():
        check(easel.Actions==5,"draft history")
    print("49/RestoreArt failures=", failures)
    quit(1 if failures else 0)

func expected_revision(at: String) -> int:
    return FileAccess.get_file_as_string(at.path_join("expected.txt")).to_int()
