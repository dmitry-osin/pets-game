# Only the disposable export copy needs a SceneTree facade.
extends RefCounted

var tree49: SceneTree
var root: Window:
    get: return tree49.root
var current_scene: Node:
    get:
        var scene := tree49.current_scene
        return null if scene != null and scene.name=="Empty" else scene
var paused: bool:
    get: return tree49.paused
    set(value): tree49.paused = value
var scene_changed: Signal:
    get: return tree49.scene_changed
var process_frame: Signal:
    get: return tree49.process_frame
var physics_frame: Signal:
    get: return tree49.physics_frame
var node_added: Signal:
    get: return tree49.node_added

func quit(code := 0): tree49.quit(code)
func change_scene_to_file(path49: String) -> Error: return tree49.change_scene_to_file(path49)
func reload_current_scene() -> Error: return tree49.reload_current_scene()
func get_nodes_in_group(group49: StringName) -> Array[Node]: return tree49.get_nodes_in_group(group49)
func get_node_count() -> int: return tree49.get_node_count()
func create_timer(t: float, always := true) -> SceneTreeTimer: return tree49.create_timer(t, always)
