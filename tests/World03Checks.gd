extends "WorldClockChecks.gd"

func run() -> void:
    var folder := OS.get_cmdline_user_args()[0].trim_prefix("--pets-test-root=")
    var reference := folder.path_join("reference.json")
    if !FileAccess.file_exists(folder.path_join(".pets-test")) or !FileAccess.file_exists(reference):
        quit(2)
        return
    path = folder.path_join("world/world.json")
    var old: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(reference))
    var expected := folder.path_join("expected.json")
    var recovering := FileAccess.file_exists(expected)
    var before: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(expected)) if recovering else read_save()
    root.size = Vector2i(1280, 800)
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    await frames(90)
    var notice = current_scene.get_node("Saves/SaveNotice")
    if folder.contains("guard03-"):
        check(notice.visible and notice.get_node("Board/Detail").text.contains("другая версия"), "unsupported")
        check(read_save() == before and before.Version == 24, "future world unchanged")
    else:
        check(!notice.visible and current_scene.get_node("Start").visible, "title")
        if !notice.visible:
            await verify_world(old, before, recovering, folder.contains("base03-"))
    print("03-01/World failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func verify_world(old: Dictionary, before: Dictionary, recovering: bool, baseline: bool) -> void:
    var loaded := read_save()
    check(old.Version == 22 and old.DaysLived == 1 and old.Can.Portions == 3, "trip reference")
    check(old.Pictures.Bedroom == old.Catalog.Originals[0] and old.Audio.Master.Muted, "frame and mute")
    if baseline:
        check(loaded == old and !loaded.has("Life"), "normal world unchanged")
    elif before.Version == 22:
        var restored := loaded.duplicate(true)
        restored.erase("Life")
        check(loaded.Revision == old.Revision + 1 and old.Version == 22, "single migration")
        # Preserve JSON number types when comparing whole dictionaries.
        restored.Version = old.Version
        restored.Revision = old.Revision
        check(restored == old, "all v22 fields retained")
    else:
        check(loaded == before, "no second migration")
    if !baseline:
        check(loaded.get("Version") == 23 and loaded.has("Life"), "generation schema")
        if !loaded.has("Life"): return
        check(loaded.Life.Story.ProfileId == old.ProfileId and loaded.Life.Story.Generation == 1, "identity")
        check(loaded.Pet.Day == 7 and loaded.Pet.Stage == 3 and loaded.Life.Color == 0, "age and color")
        check(loaded.Life.Narration == 2 and loaded.Life.FirstPage.length() == 64, "story and narration")
    if recovering:
        check(current_scene.get_node("Pause/Panel/Settings/Recovered").visible, "recovery notice")
    press("Start/Continue")
    await frames(105)
    check(!current_scene.get_node("World/Greeting").visible and AudioServer.is_bus_mute(0), "resume")
    if !baseline:
        var pet := current_scene.get_node("World/Target")
        var tree := current_scene.get_node("World/Layout/Grove/Scenery/WonderTree")
        check(pet.AgeDay==7 and is_equal_approx(pet.BodySize,1.0),"neutral imported model")
        check(tree.Stage==2 and !tree.Lit and !tree.get_node("Star").visible,"imported fireflies")
    press("Pause/Clock")
    var saved := await saved_after(loaded.Revision)
    check(paused and saved.get("Version") == loaded.Version, "pause boundary")
    check(saved.get("Life") == loaded.get("Life") and saved.get("Catalog") == old.Catalog, "stable story")
    press("Pause/Panel/Resume")
    await frames(15)
    check(!paused, "resume from pause")
