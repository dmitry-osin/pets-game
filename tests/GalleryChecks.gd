# view40- needs two launches. damage40- only damages the first drawing of its own fresh test world.
extends "AlbumChecks.gd"

var gallery: Control

func wait_image(id: String, missing := false) -> void:
    for i in 200:
        if gallery.visible and gallery.Loaded and gallery.Artwork==id:
            check(gallery.Missing==missing,"original availability")
            await frames(24)
            return
        await process_frame
        OS.delay_msec(4)
    check(false,"expected gallery drawing "+id)

func wheel(index: MouseButton) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = index
    event.pressed = true
    event.position = root.get_visible_rect().size*.5
    root.push_input(event,true)

func publish(n: int) -> void:
    if !await enter(): return
    if n==1: await sunshine()
    else: paint_picture(n)
    await show_choices()
    choice(0)
    await wait_for_save(n,false)
    await frames(65)

func exercise(previous: Dictionary) -> void:
    suite = "02-40/Gallery"
    book = world.get_node("Album")
    gallery = book.get_node_or_null("Gallery")
    check(gallery!=null,"gallery exists")
    if !gallery: return
    easel = world.get_node("Layout/Studio/Scenery/Easel")
    palette = easel.get_node("Tools/Palette")
    canvas = easel.get_node("Canvas")
    finish = easel.get_node("Tools/FinishDrawing")
    if DisplayServer.get_name()!="headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(10)
    if !previous.is_empty():
        await resume_favorites(previous.Catalog.Originals)
        return
    await map_to(2)
    for n in range(1,6): await publish(n)
    var ids: Array = (await durable()).Catalog.Originals
    check(ids.size()==5,"five pictures")
    press("Album")
    await frames(12)
    click(book.TabPoint())
    await frames(45)
    if folder.get_file().begins_with("Pets-test-insert40-"):
        # The fourth drawing on the first spread moves to page three after the next publication.
        click(book.WorkPoint(3))
        await wait_image(ids[1])
        click(gallery.HeartPoint())
        await frames(6)
        key(KEY_ESCAPE)
        await frames(26)
        click(book.BackPoint())
        await frames(10)
        await publish(6)
        press("Album")
        await frames(32)
        check(book.Index==1 and book.Works==2,"bookmark follows drawing through insertion")
        click(book.WorkPoint(0))
        await wait_image(ids[1])
        check((await durable()).Catalog.Favorites==[ids[1]],"favorite retained after publication")
        return
    if folder.get_file().begins_with("Pets-test-damage40-"):
        await damage(ids)
        return
    var stamp = world.ActiveSeconds
    click(book.WorkPoint(0))
    await wait_image(ids[4])
    click(gallery.HeartPoint())
    await frames(24)
    move(Vector2(24,128))
    await frames(3)
    await shot("heart")
    key(KEY_LEFT)
    await wait_image(ids[0])
    check(gallery.ImageRect().size.aspect()>1.799 and gallery.ImageRect().size.aspect()<1.801,"uncropped")
    await shot("sunshine")
    click(gallery.NextPoint())
    await wait_image(ids[4])
    wheel(MOUSE_BUTTON_WHEEL_UP)
    await wait_image(ids[0])
    key(KEY_ESCAPE)
    await frames(30)
    click(book.FavoritesPoint())
    await frames(36)
    click(book.TabPoint())
    await frames(36)
    check(book.Index==1,"general bookmark when work is not a favorite")
    if book.Index!=1: return
    click(book.WorkPoint(0))
    await wait_image(ids[0])
    click(gallery.HeartPoint())
    await frames(30)
    key(KEY_SPACE)
    await frames(3)
    check(paused and gallery.visible,"pause over gallery")
    key(KEY_SPACE)
    await frames(6)
    click(root.get_visible_rect().size*Vector2(.44,.94))
    await frames(36)
    check(!gallery.visible and book.Index==1 and book.Works==1,"outside returns to matching spread")
    click(book.FavoritesPoint())
    await frames(40)
    check(book.FavoritesOnly and book.Works==2 and !book.Invitation,"favorites tab")
    move(Vector2(24,128))
    await frames(3)
    await shot("favorites")
    click(book.WorkPoint(0))
    await wait_image(ids[4])
    var center := root.get_visible_rect().size*.5
    button(center,true)
    move(center-Vector2(230,0),true)
    button(center-Vector2(230,0),false)
    await wait_image(ids[0])
    check(world.ActiveSeconds==stamp,"time stands still")
    var saved := await durable()
    check(saved.Catalog.Originals==ids and saved.Catalog.Favorites==[ids[0],ids[4]],"same five originals")
    check(saved.Album.Enlarged and saved.Album.FavoritesOnly and saved.Album.Anchor==ids[0],"durable selection")

func resume_favorites(ids: Array) -> void:
    check(book.Opened and book.FavoritesOnly and gallery.visible,"restore enlarged favorites")
    await wait_image(ids[0])
    if DisplayServer.get_name()!="headless":
        for size in [Vector2i(800,500),Vector2i(960,600),Vector2i(1024,768)]:
            root.size=size
            await frames(12)
            var clock: Rect2 = current_scene.get_node("Pause/Clock").get_global_rect()
            if size.x==800: await shot("small")
            check(root.size==size and !gallery.ImageRect().intersects(clock),"visible under clock "+str(size))
    check(root.get_visible_rect().encloses(gallery.ImageRect()),"fits narrow screen")
    await shot("restored")
    click(gallery.HeartPoint())
    await wait_image(ids[4])
    wheel(MOUSE_BUTTON_WHEEL_DOWN)
    await wait_image(ids[4])
    key(KEY_LEFT)
    await wait_image(ids[4])
    click(gallery.NextPoint())
    await frames(8)
    check(!gallery.visible and book.FavoritesOnly,"empty space instead of hidden arrow")
    if !gallery.visible:
        click(book.WorkPoint(0))
        await wait_image(ids[4])
    click(gallery.HeartPoint())
    await frames(36)
    check(!gallery.visible and !book.FavoritesOnly and book.Index==0 and book.Works==4,"last heart")
    key(KEY_RIGHT)
    await frames(36)
    click(book.WorkPoint(0))
    await wait_image(ids[0])
    click(gallery.HeartPoint())
    await frames(10)
    key(KEY_ESCAPE)
    await frames(30)
    key(KEY_LEFT)
    await frames(35)
    click(book.WorkPoint(0))
    await wait_image(ids[4])
    key(KEY_ESCAPE)
    await frames(30)
    click(book.FavoritesPoint())
    await frames(35)
    click(book.TabPoint())
    await frames(35)
    check(book.Index==0,"switching back restores general bookmark")
    click(book.FavoritesPoint())
    await frames(34)
    click(book.WorkPoint(0))
    await wait_image(ids[0])
    click(gallery.HeartPoint())
    await frames(34)
    check(book.Index==1 and !gallery.visible and !book.FavoritesOnly,"last heart back on second spread")
    await shot("returned")
    var saved := await durable()
    check(saved.Catalog.Favorites.is_empty() and saved.Catalog.Originals==ids,"removing all hearts preserves originals")

func damage(ids: Array) -> void:
    if !FileAccess.file_exists(folder.path_join(".pets-test")): return
    var prefix := folder.path_join("world/art/"+str(ids[0]).replace("-","")+".")
    for kind in ["preview","original","reserve"]:
        var file := FileAccess.open(prefix+kind,FileAccess.WRITE)
        file.store_8(0)
        file.close()
        key(KEY_RIGHT)
        await frames(36)
        click(book.WorkPoint(0))
        await wait_image(ids[0],kind=="reserve")
        if kind=="preview":
            check(FileAccess.get_file_as_bytes(prefix+kind).size()>46080,"rebuilt preview")
        key(KEY_RIGHT)
        await wait_image(ids[4])
        key(KEY_ESCAPE)
        await frames(30)
    check(current_scene.get_node("Pause/Panel/Settings/Recovered").visible,"adult notified")
    click(book.BackPoint())
    await frames(12)
    await publish(6)
    var saved := await durable()
    check(saved.Catalog.Originals.slice(0,5)==ids and saved.Catalog.Originals.size()==6,"new work after damage")
