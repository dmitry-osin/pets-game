# Run against Main at 60 fixed frames per second after build and import.
extends SceneTree

var failures := 0
var pet: Node3D
var cam: Camera3D
var router: Node

func _initialize() -> void:
    run.call_deferred()

func check(ok: bool, label: String) -> void:
    if not ok:
        printerr("FAIL 19/", label)
        failures += 1

func frames(count: int) -> void:
    for i in count:
        await process_frame

func button(point: Vector2, down: bool, index := MOUSE_BUTTON_LEFT) -> void:
    var event := InputEventMouseButton.new()
    event.button_index = index
    event.pressed = down
    event.position = point
    root.push_input(event, true)

func move(point: Vector2) -> void:
    var event := InputEventMouseMotion.new()
    event.button_mask = MOUSE_BUTTON_MASK_LEFT
    event.position = point
    root.push_input(event, true)

func click(point: Vector2) -> void:
    button(point, true)
    button(point, false)


var main: Node
var play: Node
var activity: Node
var cup: Node
var apple: Node3D
var ball: Node3D
var head: Node3D

func fresh() -> void:
    if is_instance_valid(main):
        main.queue_free()
        await frames(2)
    main = load("res://app/Main.tscn").instantiate()
    root.add_child(main)
    pet = main.get_node("World/Target")
    cam = main.get_node("World/Camera")
    router = main.get_node("World/PointerRouter")
    cup = main.get_node("World/Meadow/Cup")
    apple = main.get_node("World/Meadow/Basket/Apple1")
    ball = main.get_node("World/Meadow/Ball")
    head = pet.find_child("Head",true,false)
    play = pet.get_node("BallPlay")
    activity = pet.get_node_or_null("Activity")
    view = main.get_node_or_null("World/Wish/View")
    await frames(30)

var view: Control
var cloud: TextureButton
var hand: TextureRect

func run() -> void:
    root.size = Vector2i(1280,800)
    seed(1801)
    await fresh()
    check(view != null, "hint view in meadow")
    if view:
        cloud = view.get_node("Cloud")
        hand = view.get_node("Hand")
        await observe()
        await fresh()
        cloud = view.get_node("Cloud")
        hand = view.get_node("Hand")
        await interrupt()
        await learn()
        await familiar()
        await reenter()
        for kind in ["Belly","Invite"]:
            await fresh()
            hand = view.get_node("Hand")
            await follow_short_gesture(kind)
        for kind in ["Water","Apple"]:
            await fresh()
            hand = view.get_node("Hand")
            await follow_demo(kind)
        await fresh()
        check(view.LearnedCount == 0, "forget gestures on a new meeting")
        var point := cam.unproject_position(head.global_position + Vector3.UP*0.1)
        button(point, true)
        move(Vector2(15, 520))
        await frames(5)
        button(Vector2(15, 520), false)
        check(view.LearnedCount == 0, "drag off pet is not a stroke")
        cam.SetClose(true)
        await frames(1050)
        check(view.Stage=="None" and play.Hits==0, "no help in close view")
    print("19/Hint failures=", failures)
    await preload("AudioDrain.gd").finish(self)
    quit(1 if failures else 0)

func observe() -> void:
    var clicked := []
    var demos := []
    var fruit := apple.global_position
    var clock := main.get_node("Pause/Clock") as Control
    var lens := main.get_node("World/Loupe/Button") as Control
    var rest_checked := false
    var first_exchange := false
    var evening := false
    for i in 28000:
        await process_frame
        if !first_exchange and play.Activity=="Explore":
            check(play.Hits==2,"no synthetic ball hits in the first exchange")
            first_exchange = true
        if not cloud.visible:
            check(not hand.visible, "no stray hand")
            if !evening and demos.size()==4 and activity.Current=="Idle":
                # The sleep icon is reserved for the sleepy band.
                main._process(610)
                evening = true
            continue
        var rect := cloud.get_global_rect()
        check(root.get_visible_rect().encloses(rect), "inside viewport")
        check(not clock.get_global_rect().intersects(rect), "clear of pause")
        check(not lens.visible or not lens.get_global_rect().intersects(rect), "clear of loupe")
        check(not rect.has_point(cam.unproject_position(head.global_position)), "face clear")
        var kind: String = view.WishName
        # The new outings may take Leaf off the meadow. Stay here to check local gestures.
        if kind=="Idle":
            check(view.Prompt in ["Flowers","Draw","Pond","Harvest","Fireflies","Splash","Garden"] and !hand.visible,"outing without automatic gesture")
            continue
        if not clicked.has(kind):
            clicked.append(kind)
            click(rect.get_center())
            await process_frame
            if kind=="Rest":
                var route := main.get_node("World/Travel")
                check(route.InTransit and route.Target==0 and !cloud.visible,"sleep opens bedroom only")
            else:
                check(view.Stage=="Sparkles" and view.WishName==kind,"same target after click " + kind)
            check(router.CapturedId==0 and not main.get_node("World/Destination").visible,"no world click")
            if kind=="Rest":
                rest_checked = true
                root.size=Vector2i(1024,768)
        if kind=="Rest":
            check(not hand.visible, "no rest demo")
        if hand.visible and not demos.has(kind):
            demos.append(kind)
            check(hand.mouse_filter==Control.MOUSE_FILTER_IGNORE, "visual only")
            check(view.Stage=="Demo","hand only during demo")
            var position_before := hand.position
            paused = true
            await frames(42)
            check(not hand.is_visible_in_tree() and not cloud.is_visible_in_tree(), "hidden in pause")
            check(hand.position==position_before and view.Stage=="Demo", "frozen clock")
            paused = false
            await frames(22)
            check(hand.position.distance_to(position_before)>1, "gesture moves " + kind)
            root.size=Vector2i(1280,720)
        if clicked.size()==5 and demos.size()==4 and rest_checked:
            break
    print("19/wishes ",clicked," demos ",demos)
    for kind in ["Apple","Water","Invite","Belly","Rest"]:
        check(clicked.has(kind),kind + " offered")
        check(demos.has(kind)==(kind!="Rest"),kind + " gesture")
    check(apple.global_position.is_equal_approx(fruit) and cup.Level==1, "no automatic care")
    check(first_exchange and view.LearnedCount==0, "no synthetic play or learning")

func interrupt() -> void:
    # The first game invitation now needs 45–60 idle seconds.
    for i in 4200:
        if hand.visible:
            break
        await process_frame
    check(hand.visible, "automatic gesture without clicking")
    var point := cam.unproject_position(apple.global_position)
    button(point, true)
    check(not hand.visible and not cloud.visible,"press stops help immediately")
    await frames(440)
    check(view.Stage=="None" and view.LearnedCount==0, "no help during capture")
    button(point, false)
    await frames(420)
    check(view.Stage=="None" and view.LearnedCount==0, "selection is not a bite")

func learn() -> void:
    click(cam.unproject_position(head.global_position))
    await frames(75)
    check(view.LearnedCount==1, "one bite")
    var mug := cup.get_node("Mug") as Node3D
    click(cam.unproject_position(mug.global_position))
    click(cam.unproject_position(head.global_position))
    await frames(92)
    check(cup.Level==0.75 and view.LearnedCount==2,"one sip")
    var point := cam.unproject_position(head.global_position) + Vector2.UP * 25
    button(point,true)
    move(point+Vector2.RIGHT*20)
    await frames(12)
    button(point,false)
    check(view.LearnedCount==3,"stroke")
    click(cam.unproject_position(ball.global_position))
    await frames(5)
    check(view.LearnedCount==4, "rolled ball")

func reenter() -> void:
    # Detaching the world also closes its session clock. Check this after the timed offers.
    var meadow := main.get_node("World")
    main.remove_child(meadow)
    main.add_child(meadow)
    await frames(25)
    check(view.LearnedCount==4 and not cloud.visible, "reentry keeps learning only")

func follow_demo(kind: String) -> void:
    var path: Array[Vector2] = []
    if kind=="Apple":
        main._process(120)
        await frames(4)
        check(view.WishName=="Water", "water before food")
        main._process(5)
        await frames(3)
        main._process(30)
    else:
        main._process(60)
    for i in 5600:
        await process_frame
        if view.WishName == kind and hand.visible:
            check(hand.flip_h == (cam.unproject_position(head.global_position).x > source_x(kind)), "glove stays on the supply side")
            path.append(hand.position + hand.size * Vector2(0.85 if hand.flip_h else 0.15, 0.15))
        elif not path.is_empty():
            break
    check(path.size()>90, "complete demo " + kind)
    if path.is_empty():
        return
    var source := mug_point() if kind == "Water" else cam.unproject_position(apple.global_position)
    var start := 0
    var close_frames := 0
    var mouth := pet.find_child("Mouth",true,false) as Node3D
    for p in path:
        if p.distance_to(cam.unproject_position(mouth.global_position)) < 14:
            close_frames += 1
    print("19/hold ",kind," near mouth ",close_frames," frames")
    check(close_frames>=68, "hold long enough to finish " + kind)
    for i in 45:
        if path[i].distance_to(source)<path[start].distance_to(source):
            start = i
    button(path[start],true)
    for i in range(start+1,path.size()):
        move(path[i])
        await process_frame
    button(path.back(),false)
    await frames(12)
    var succeeded: bool = cup.Level==0.75 if kind=="Water" else apple.get_node("Bite1").visible
    check(succeeded and view.LearnedCount==1, "following the shown gesture succeeds " + kind)

func source_x(kind: String) -> float:
    return mug_point().x if kind=="Water" else cam.unproject_position(apple.global_position).x

func mug_point() -> Vector2:
    var mug := cup.get_node("Mug") as Node3D
    return cam.unproject_position(mug.global_position)

func familiar() -> void:
    var seen := []
    var advanced := false
    # Finish with a flower so the last activity is neither of the gestures under test.
    var flower := main.get_node("World/Meadow/Foliage/Flowers/Sunny") as Node3D
    click(cam.unproject_position(flower.global_position+Vector3.UP*.4))
    for i in 36000:
        await process_frame
        if cloud.visible and view.Prompt=="Flowers":
            click(cloud.get_global_rect().get_center())
            continue
        if not cloud.visible:
            # Check invitations before advancing to repeat needs and sleepy rest.
            if not advanced and seen.has("Invite") and seen.has("Belly") and activity.Current=="Idle":
                main._process(425)
                advanced = true
            continue
        if hand.visible:
            check(false, "first familiar gesture should be shorter " + view.WishName)
            break
        if view.Stage == "Sparkles" and not seen.has(view.WishName):
            seen.append(view.WishName)
            if seen.has("Invite") and seen.has("Water") and seen.has("Apple") and seen.has("Belly"): break
    check(seen.has("Invite") and seen.has("Water") and seen.has("Apple") and seen.has("Belly"), "familiar gestures still get sparkles")
    print("19/familiar ",seen)

func follow_short_gesture(kind: String) -> void:
    # Ignoring the first invitation gives the child at least three quiet minutes.
    # Water and food can take the next two slots before the quiet period ends.
    for i in 25500:
        if hand.visible and view.WishName == kind:
            break
        await process_frame
    check(hand.visible and view.WishName==kind, "gesture available " + kind)
    if not hand.visible:
        return
    await frames(24)
    if kind=="Invite":
        click(hand.position + hand.size * 0.15)
    else:
        var path: Array[Vector2] = []
        for i in 36:
            path.append(hand.position + hand.size * Vector2(0.15,0.85))
            await process_frame
        var tickle := 0.0
        button(path[0],true)
        for point in path:
            move(point)
            await process_frame
            tickle = maxf(tickle, pet.get_node("Motion").get("parameters/Tickle/blend_amount"))
        check(tickle==0, "forehead gesture does not tickle")
        button(path.back(),false)
    await frames(5)
    check(view.LearnedCount==1 and not hand.visible, "following the shown gesture succeeds " + kind)
