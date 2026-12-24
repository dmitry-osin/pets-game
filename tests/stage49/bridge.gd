# The export ignores --script. Attach only to a copy via override.cfg.
extends Node

var driver

func _ready() -> void:
    process_mode = Node.PROCESS_MODE_ALWAYS
    var args := OS.get_cmdline_user_args()
    if args.is_empty() or !args[0].begins_with("--pets-test-root="):
        get_tree().quit(2)
        return
    var folder := args[0].trim_prefix("--pets-test-root=")
    if !FileAccess.file_exists(folder.path_join(".pets-test")):
        get_tree().quit(2)
        return
    var script = load(ProjectSettings.get_setting("stage49/check"))
    if !script or !script.can_instantiate():
        get_tree().quit(3)
        return
    driver = script.new()
    driver.tree49 = get_tree()
    driver._initialize()
