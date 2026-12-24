extends "../NightChecks.gd"

func exercise(previous: Dictionary) -> void:
    suite = "49/Mornings"
    bind_bed()
    night = room.get_node("Night")
    hud = current_scene.get_node("WorldHud")
    var model := pet.get_node("Model")
    var player := pet.get_node("Voice") as AudioStreamPlayer
    var checks := folder.path_join("identity.json")
    if !previous.is_empty():
        var identity = JSON.parse_string(FileAccess.get_file_as_string(checks))
        check(previous.DaysLived==3 and previous.Pet==identity.pet and previous.ProfileId==identity.profile, "same pet on fourth day")
        check(model.scene_file_path==identity.model and player.bus==identity.bus, "model and voice bus after restart")
        await shot("fourth-day")
        return
    move(Vector2(160,700))
    await map_to(0)
    await walk()
    var initial := await checkpoint_at(0)
    if initial.is_empty(): return
    check(initial.DaysLived==0 and initial.Pet.Day==7 and initial.Pet.Stage==3, "initial pet")
    var identity := {"pet": initial.Pet, "profile": initial.ProfileId, "model": model.scene_file_path, "bus": player.bus}
    var file := FileAccess.open(checks, FileAccess.WRITE)
    file.store_string(JSON.stringify(identity))
    file.close()
    await shot("first-day")
    await step(600)
    await frames(30)
    var stars := lamp.get_node("Stars")
    check(stars.visible, "automatic evening light")
    await switch_light()
    check(!stars.visible, "evening light off")
    await shot("lamp-off")
    await switch_light()
    check(stars.visible, "evening light back on")
    await shot("lamp-on")
    for day in 3:
        if day>0: await carry(at_bed(Vector3(0,.8,0)))
        await sleep_now(day,day==0)
        if day==0: check(lamp.get_node("Glow").light_energy>0, "sleep with light")
        await until_time(6.91)
        check(player.playing and player.stream.resource_path.begins_with("res://audio/voice/hello_"),
            "same greeting pool")
        await shot("wake"+str(day+1))
        await finish_day(day+1)
        var data := await checkpoint_at(0)
        if data.is_empty(): return
        check(data.Pet==identity.pet and data.ProfileId==identity.profile and data.DaysLived==day+1, "same pet after night")
        check(model==pet.get_node("Model") and player==pet.get_node("Voice"), "model and speaker retained")
        print("T01 day=", day+1, " model=", model.scene_file_path, " bus=", player.bus)
