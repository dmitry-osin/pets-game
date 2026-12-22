# Two runs (three for route39-) in the same marked world, at 60 fps.
extends "FinishChecks.gd"

var book: Node

func durable() -> Dictionary:
    for i in 200:
        await process_frame
        OS.delay_msec(4)
        var data := read_save()
        if data.has("Album"): return data
    check(false,"saved state")
    return {}

func exercise(previous: Dictionary) -> void:
    suite = "02-39/Album"
    book = world.get_node_or_null("Album")
    check(book!=null,"book exists")
    if !book: return
    easel = world.get_node("Layout/Studio/Scenery/Easel")
    palette = easel.get_node("Tools/Palette")
    canvas = easel.get_node("Canvas")
    finish = easel.get_node("Tools/FinishDrawing")
    if DisplayServer.get_name()!="headless":
        root.mode = Window.MODE_WINDOWED
        root.size = Vector2i(1280,800)
        await frames(10)
    if folder.contains("return39-"):
        var ticket: int = route.Confirm(1,2)
        check(ticket!=0 and route.Arrive(ticket),"hint trip")
        await frames(30)
        check(route.CanReturn,"return path")
        press("Album")
        await frames(20)
        var back: Vector2 = book.BackPoint()
        click(back)
        await frames(6)
        var leaf := current_scene.get_node("WorldHud/Return")
        check(leaf.visible and leaf.get_global_rect().has_point(back),"overlapping return")
        click(back)
        await frames(130)
        check(!book.Opened and route.Current==1 and route.CanReturn,"repeat stays in kitchen")
        press("Return")
        await travel(5)
        return
    if !previous.is_empty() and !previous.Album.Open:
        check(route.Current==3 and !route.InTransit,"confirmed destination")
        check((await durable()).Album.Anchor==previous.Catalog.Originals[0],"arrival keeps bookmark")
        press("Album")
        await frames(8)
        check(book.Index==1 and book.Works==1,"bookmark after interrupted trip")
        return
    if !previous.is_empty():
        check(book.Opened and book.Index==1 and book.Works==1 and route.Current==2,"restore last spread")
        key(KEY_ESCAPE)
        await frames(6)
        check(!book.Opened and !paused and route.Current==2,"back to studio")
        press("Album")
        await frames(35)
        check(book.Index==1 and book.Works==1,"bookmark on re-entry")
        key(KEY_LEFT)
        await frames(35)
        check(book.Index==0 and book.Works==4,"previous spread")
        var extent := root.get_visible_rect().size
        button(extent*Vector2(.71,.55),true)
        button(extent*Vector2(.33,.55),false)
        await frames(30)
        check(book.Index==1 and !route.InTransit,"swipe inside album")
        var scroll := InputEventMouseButton.new()
        scroll.position = extent*.5
        scroll.button_index = MOUSE_BUTTON_WHEEL_UP
        scroll.pressed = true
        root.push_input(scroll,true)
        await frames(30)
        check(book.Index==0,"wheel previous")
        if folder.contains("route39-"):
            key(KEY_RIGHT)
            await frames(32)
            click(book.BackPoint())
            await frames(4)
            press("Next")
            check(route.InTransit,"travel pending")
            key(KEY_SPACE)
            await frames(45)
            OS.delay_msec(150)
            check((await durable()).Album.Anchor==previous.Album.Anchor,"leave with bookmark")
        return
    await shot("hud")
    press("Album")
    await frames(40)
    check(book.Opened and !book.Pages,"cover")
    await shot("cover")
    var stamp = world.ActiveSeconds
    current_scene._process(121)
    var tab: Vector2 = book.TabPoint()
    click(tab)
    await frames(24)
    for down in [true,false]:
        var event := InputEventMouseButton.new()
        event.position = tab
        event.button_index = MOUSE_BUTTON_LEFT
        event.double_click = down
        event.pressed = down
        root.push_input(event,true)
    await frames(70)
    await shot("brush")
    await frames(197)
    check(book.Opened and route.Current==5,"double click stays in book")
    if !book.Opened: return
    check(book.Invitation and !easel.Opened and book.Works==0 and world.ActiveSeconds==stamp,"invitation without drawing or time")
    await shot("empty")
    click(current_scene.get_node("Pause/Clock").get_global_rect().get_center())
    await frames(3)
    check(paused and book.Opened,"pause")
    key(KEY_SPACE)
    await frames(6)
    click(book.StudioPoint())
    await travel(2)
    check(!book.Opened and !easel.Opened and (await durable()).Draft==null,"explicit travel only")
    for count in range(1,6):
        if !await enter(): return
        if count==1:
            await sunshine()
            var actions: int = easel.Actions
            await show_choices()
            choice(3)
            await frames(65)
            press("Album")
            await frames(260)
            check(book.Invitation and book.Works==0 and easel.Actions==actions,"real draft stays private")
            click(book.StudioPoint())
            await frames(8)
            if !await enter(): return
            check(canvas.InkAt(.43,.43)==6 and easel.Actions==actions,"sunshine does not touch the drawing")
        else: paint_picture(count)
        await show_choices()
        choice(0)
        await wait_for_save(count,false)
        await frames(65)
        if count in [1,4,5]:
            press("Album")
            await frames(40)
            check(book.Opened and book.Pages and !book.Invitation and book.Works==mini(count,4),"published drawings "+str(count))
            await shot("works"+str(count))
            if count!=5:
                click(book.BackPoint())
                await frames(8)
    root.size=Vector2i(1024,768)
    await frames(12)
    if DisplayServer.get_name()!="headless": check(root.size==Vector2i(1024,768),"4:3 window")
    await shot("narrow")
    click(book.NextPoint())
    await frames(40)
    check(book.Index==1 and book.Works==1,"fifth work")
    await shot("last")
    await wait_for_save(5,false)
    for i in 200:
        var data := read_save()
        if data.has("Album") and data.Album.Anchor==data.Catalog.Originals[0]: return
        await frames(1)
        OS.delay_msec(4)
    check(false,"saved bookmark")

func paint_picture(count: int) -> void:
    click(palette.ToolPoint(2))
    for j in 5:
        click(palette.ToolPoint(3+(count+j)%7))
        for i in 38:
            var x := float(i)/37
            var at := paper(.13+x*.74,.56+.064*j-.39*sin(x*PI*(count-1)))
            if i==0: button(at,true)
            else: move(at,true)
            if i==37: button(at,false)
