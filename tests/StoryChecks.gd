extends "BirthChecks.gd"

var books: Node

func run() -> void:
    if !OS.get_cmdline_user_args()[0].contains("-legacybook03-"):
        await super.run()
        return
    folder = OS.get_cmdline_user_args()[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")) or !FileAccess.file_exists(folder.path_join(".pets-v23")):
        quit(2)
        return
    path = folder.path_join("world/world.json")
    root.size=Vector2i(1280,800)
    var old := read_save()
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(100)
    press("Start/Continue")
    await frames(145)
    world=current_scene.get_node("World")
    saves=current_scene.get_node("Saves")
    await exercise(old)
    # Report the isolated import path separately.
    print("03-08/Story failures=",failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func pick(id: int) -> void:
    click(books.Point(id))
    await frames(4)
    for i in 200:
        if !books.Loading: break
        OS.delay_msec(4)
        await process_frame
    check(!books.Loading,"book loaded")
    await flush()

func exercise(previous: Dictionary) -> void:
    if folder.contains("-facts03-"):
        await super.exercise(previous)
        var life: Dictionary = read_save().Life
        check(life.get("Journal") != null,"confirmed events recorded")
        if life.get("Journal")==null: return
        var actions := []
        for f in life.Journal.Frames: actions.append(int(f.Action))
        check(actions.count(1)==1 and actions.count(2)==1 and actions.count(21)==1
            and actions.count(32)==1,"one birth, one name after rename, first stroke and ball")
        return
    books=current_scene.get_node_or_null("Nest/Library/Books")
    check(books!=null,"personal books available")
    if !books: return
    var album := world.get_node("Album")
    if folder.contains("-finalbook03-"):
        var prior := read_save()
        await pick(1)
        check(books.Generation==1 and books.Mode==2,"read during final portrait")
        for i in 8:
            await pick(30+i)
            await frames(8)
            check(books.First==[1,6,21,27,37,3,52,56][i],"chapter "+str(i))
            await shot("chapter"+str(i))
            if i==1:
                await pick(4)
                check(books.First==10,"second page of treats")
                await pick(20)
                await frames(45)
                await pick(4)
                check(books.Action==11 and !books.Playing,"stop and turn mid-clip")
                await pick(2)
            if i==4:
                await pick(21)
                await frames(70)
                await shot("wall")
                await pick(2)
        await pick(2)
        check(books.Mode==0 and nest.Phase==18,"return to portrait")
        var saved := read_save()
        check(saved.Life.Journal==prior.Life.Journal and saved.Life.Rewards==prior.Life.Rewards,"no second gift")
        return
    if folder.contains("-cloudbook03-"):
        var m := nest.get_node("Memories")
        for id in [3,20,8]:
            click(m.Point(id))
            await flush()
            await frames(70 if id==20 else 6)
        check(m.Reading==1,"cloud picked first story")
        click(books.Point(1))
        var previous_key := InputEventAction.new()
        previous_key.action="previous_place"
        previous_key.pressed=true
        root.push_input(previous_key,true)
        await frames(50)
        check(books.Generation==1 and books.Mode==2,"no shelf navigation during direct loading")
        await pick(2)
        check(m.Reading==1 and m.Branch==1 and books.Mode==0,"portrait preserved")
        return
    if folder.contains("-book03-") and previous.Life.get("Shelf")!=null:
        await frames(40)
        check(books.Generation==10 and books.Mode==2 and books.First==52 and !books.Playing,
            "restart at the right book and chapter, playback stopped")
        check(books.Caption=="Листочек","book identity")
        if books.Mode!=2: return
        await shot("resumed")
        var cover: Array=read_save().Life.Shelf.Marks.filter(func(x): return x.Owner==10)
        check(cover[0].Cover!=cover[0].Page and cover[0].Cover!="00000000-0000-0000-0000-000000000000","saved cover and separate bookmark")
        await pick(5)
        await shot("hearts")
        await pick(2)
        check(books.Mode==2,"cancel replacement")
        await pick(5)
        await pick(47)
        check(read_save().Life.Visitors.Hearts.map(func(x): return int(x))==[1,2,3,4,5,6,7,10],"replace eighth favorite")
        await pick(2)
        await pick(4)
        await pick(10)
        check(books.Caption=="Искорка","permanent late name")
        await pick(5)
        await pick(47)
        check(read_save().Life.Visitors.Hearts.map(func(x): return int(x))==[1,2,3,4,5,6,7,8],"restore favorite from another book")
        await pick(2)
        await pick(2)
        await flush()
        check(read_save().Life.Shelf.Active==0 and album.Opened,"close restored book")
        return
    if !album.Opened and folder.contains("-legacybook03-"):
        var wall := world.get_node("Layout/Bedroom/Frame") as Node3D
        click(world.get_node("Camera").unproject_position(wall.global_position))
    elif !album.Opened: press("WorldHud/Album")
    await frames(35)
    check(album.Opened,"album opened")
    check(books.is_visible_in_tree() and books.get_parent().layer>album.layer
        and current_scene.get_node("Pause").layer>books.get_parent().layer,"overlay above gallery, below pause")
    await shot("entry")
    if !album.Opened: return
    await flush()
    var before := read_save()
    check(before.Album.Open, "initial gallery save complete")
    await pick(1)
    check(books.Mode==1,"shelf")
    await shot("shelf")
    await pick(10)
    check(books.Mode==2 and books.Generation==before.Life.Story.Generation,"current first")
    await shot("spread")
    if folder.contains("-legacybook03-"):
        check(books.First==0 and books.ArtCount==before.Catalog.Originals.size(),"first meeting and gallery")
        await pick(20)
        await frames(97)
        check(books.Playing and books.Action==0,"wave")
        var narrator:=current_scene.get_node("Nest")
        var spoken:=folder.contains("-legacybook03-voice-")
        check(read_save().Audio.Master.Muted!=spoken,"legacy master level retained")
        check(narrator.CurrentCue==("N23" if spoken else ""),"greeting respects master mute")
        await shot("wave")
        space()
        await frames(14)
        check(paused and books.Playing,"pause while watching")
        await shot("paused")
        space()
        await frames(10)
        check(!paused and books.Playing,"resume memory")
        if spoken:
            await frames(260)
            check(books.Playing and narrator.CurrentCue=="N23","first greeting lasts through the narration")
        await pick(2)
        check(narrator.CurrentCue=="","voice stopped on return")
        await pick(20)
        await frames(60)
        check(narrator.CurrentCue=="","repeated greeting silent")
        await frames(290)
        check(!books.Playing and books.Action==0,"repeated greeting")
        await pick(2)
        await pick(34)
        await frames(18)
        await shot("drawings")
        check(books.First==37,"drawings chapter")
        await pick(30)
        await pick(2)
    elif folder.contains("-book03-"):
        await pick(2)
        for id in [11,12]:
            await pick(id)
            check(books.Generation==21-id and books.Caption=="Листочек","separate names")
            await pick(2)
        await pick(4)
        await pick(10)
        check(books.Generation==8,"another shelf")
        if previous.Life.get("Shelf")==null:
            check(books.Caption=="Бабочка","unnamed adult")
            await pick(9)
            await pick(52)
            await shot("late")
            await pick(54)
        check(books.Caption=="Искорка","permanent late name")
        await pick(2)
        await pick(3)
        await pick(11)
        await pick(20)
        await pick(6)
        var marks: Array=read_save().Life.Shelf.Marks.filter(func(x): return x.Owner==10)
        check(marks.size()==1 and marks[0].Cover!="00000000-0000-0000-0000-000000000000","cover selection")
        await pick(2)
        await pick(2)
    else:
        await pick(2)
        await pick(11)
        check(books.Generation==1 and books.First==1,"true birth")
        await pick(20)
        await frames(15)
        check(!books.Playing,"half-second hold")
        await pick(4)
        check(!books.Playing and books.Action!=1,"fast turn")
        await pick(3)
        await pick(7)
        await frames(180)
        check(books.Playing,"full birth")
        await shot("birth")
        await frames(850)
        check(!books.Playing,"end birth")
        await pick(2)
        await pick(36)
        await pick(20)
        await pick(7)
        await frames(180)
        check(books.Playing,"full transformation")
        await shot("change")
        await frames(590)
        await shot("shell")
        await frames(1010)
        await shot("butterfly")
        for i in 12:
            var motion := InputEventMouseMotion.new()
            motion.position=books.Point(8)+Vector2(12*i,4*i)
            root.push_input(motion,true)
            await process_frame
        await frames(600)
        check(!books.Playing,"automatic ending")
        await pick(2)
        await pick(2)
    await pick(2)
    check(books.Mode==0 and album.Opened,"return to album")
    check(books.find_children("*","SubViewport",true,false).is_empty(),"release all memory views")
    var after := read_save()
    print("03-08/clock ",before.ActiveSeconds," -> ",after.ActiveSeconds)
    for field in ["ActiveSeconds","Pet","Cup","Basket","Garden","Catalog","Pictures","Draft","Route",
        "Can","Orchard","Ball","Bed","Fatigue","Ate","Drank","Album","DaysLived"]:
        check(after.get(field)==before.get(field),"unchanged "+field)
    for field in ["Rewards","Visitors","Journal","Discoveries","Phase","Story","Change","Preferences"]:
        check(after.Life.get(field)==before.Life.get(field),"unchanged "+field)
    if folder.contains("-book03-"):
        for id in [1,11,36,20]: await pick(id)
        await frames(60)
        check(books.Playing and books.Generation==10,"interrupt playback during exit")
    print("03-08/Story failures=",failures)
