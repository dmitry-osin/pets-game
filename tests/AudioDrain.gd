extends RefCounted

# Fixed-step checks can exit faster than the mixer processes a stop request.
static func finish(tree: SceneTree) -> void:
    tree.paused = true
    for player in tree.root.find_children("Voice", "AudioStreamPlayer", true, false):
        player.stop()
    for i in 12:
        OS.delay_msec(12)
        await tree.process_frame
