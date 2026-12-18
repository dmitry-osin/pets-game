# Run after build and import: godot --headless --path game --script <absolute path to this file>
extends SceneTree

func _initialize() -> void:
    if OS.get_cmdline_user_args().is_empty():
        check_shutdown.call_deferred()
    else:
        exit_during_greeting.call_deferred()

func check_shutdown() -> void:
    # Godot emits leak diagnostics after quit() and can still return exit code zero.
    var failures := 0
    for mode in ["playing", "paused"]:
        var output := []
        var args := PackedStringArray([
            "--headless", "--verbose", "--max-fps", "60", "--quit-after", "600",
            "--path", ProjectSettings.globalize_path("res://"),
            "--script", get_script().resource_path, "--", mode
        ])
        var code := OS.execute(OS.get_executable_path(), args, output, true)
        var log := "\n".join(output)
        var started := log.contains("24/Exit during greeting " + mode)
        var issues := diagnostics(log)
        if code != 0 or not started or not issues.is_empty():
            failures += 1
            printerr("FAIL 24/Exit ", mode, " code=", code, " started=", started, "\n", issues)
    print("24/VoiceExit failures=", failures)
    quit(1 if failures else 0)

func diagnostics(log: String) -> String:
    var issues := PackedStringArray()
    for line in log.split("\n"):
        for marker in ["ERROR:", "WARNING:", "Leaked instance:", "Resource still in use:"]:
            if line.contains(marker):
                issues.append(line)
                break
    return "\n".join(issues)

func exit_during_greeting() -> void:
    change_scene_to_file("res://app/Main.tscn")
    await scene_changed
    var main := current_scene
    var voice := main.get_node("Meadow/Target/Voice") as AudioStreamPlayer
    var mode := OS.get_cmdline_user_args()[0]
    await create_timer(6.3).timeout
    if not voice.playing or not voice.stream.resource_path.get_file().begins_with("hello_"):
        quit(1)
        return
    if mode == "paused":
        paused = true
        await create_timer(0.15).timeout
    if not voice.has_stream_playback() or voice.stream_paused != (mode == "paused"):
        quit(1)
        return
    print("24/Exit during greeting ", mode)
    quit()
