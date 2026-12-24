extends "RewardChecks.gd"

func placed() -> Array:
    return read_save().Life.Rewards.Places

func spot(id: int) -> Dictionary:
    for p in placed():
        if p.Spot==id: return p
    return {}

func move_to(src: int,dest: int) -> void:
    var to:Vector2=change.Point(50+dest)
    var origin:Vector2=change.Point(src)
    mouse(origin,true)
    for i in 400: drag(origin.lerp(to,(i+1)/400.0))
    check(change.Hover==dest,"same preview and target "+str(dest))
    mouse(to,false)
    await flush()

func exercise(previous: Dictionary) -> void:
    change=nest.get_node("Change")
    var full:=folder.contains("-limit03-")
    if previous.Life.Phase==18:
        check(placed()==previous.Life.Rewards.Places,"saved placements")
        check(previous.Life.Rewards.get("Editing",false) and change.Hover==-1,"editor restored without capture")
        await shot("reloaded")
        await tap(26)
        check(!read_save().Life.Rewards.get("Editing",false),"exit persists")
        if full:
            check(placed().size()==23 and spot(20).is_empty(),"removed only the new flower")
        else:
            check(spot(4).Kind.Item==7 and spot(4).Switched,"moved lantern persisted")
        return
    await frames(190)
    await tap(9)
    await tap(21)
    await frames(55)
    if !phase(14): return
    await tap(24)
    await frames(20)
    var before:=placed()
    await shot("edit")
    mouse(change.Point(38),true)
    drag(Vector2(5,2))
    mouse(Vector2(5,2),false)
    await flush()
    check(placed()==before,"edge drop cancelled")
    await tap(38)
    await tap(50)
    check(spot(0).get("Kind",{}).get("Item")==8,"placed mushroom")
    var expected := "H13" if full else "H12"
    var lessons: Array=read_save().Life.Guidance.Lessons
    check(lessons.any(func(l): return l.Key==expected),"placement lesson "+expected)
    if full:
        check(change.get_node("Metamorphosis").find_children("GardenGuest*","Node3D",true,false).size()==8,"eight guests and current butterfly")
        check(placed().size()==24,"decor replaced in full row")
    else:
        await move_to(37,2)
        await move_to(52,4)
        check(spot(2).is_empty() and spot(4).get("Kind",{}).get("Item")==7,"moved by drag")
        await tap(39)
        var near:Vector2=change.Point(53)+Vector2.RIGHT*48*minf(change.size.x/1100,change.size.y/740)
        drag(near)
        check(change.Hover==3,"outer preview")
        click(near)
        await flush()
        check(placed().size()==3 and !spot(3).is_empty(),"click at preview edge")
    await shot("arranged")
    await tap(26)
    if !phase(15): return
    await frames(144)
    await tap(25)
    await frames(112)
    await tap(24)
    await shot("flowers")
    if full:
        var unchanged:=placed()
        await tap(50)
        check(placed()==unchanged,"not a decor slot")
        await tap(40)
        await tap(42)
        check(placed()==unchanged,"cancel replacement")
        await tap(40)
    await tap(70)
    var gen=previous.Life.Story.Generation
    check(spot(20).get("Kind",{}).get("Owner")==gen,"new personal flower")
    await tap(26)
    if !phase(17): return
    await frames(130)
    await tap(26)
    if !phase(18): return
    await tap(5)
    await tap(70)
    await frames(80)
    check(change.Visitor==gen,"correct owner")
    await shot("landing")
    await tap(8)
    check(change.Visitor==0,"tap lifts butterfly off flower")
    if full:
        await tap(71)
        await frames(70)
        check(change.Visitor==2,"previous flower calls its owner")
        await tap(28)
        await tap(70)
        await tap(41)
        await tap(26)
        check(placed().size()==23 and spot(20).is_empty(),"released flower")
    else:
        await tap(54)
        check(spot(4).get("Switched")==true,"lantern tap")
        var at:Vector2=change.Point(54)
        mouse(at,true)
        await frames(32)
        mouse(at,false)
        await flush()
        check(spot(4).get("Switched")==true,"hold suppressed tap")
        await tap(26)
    await shot("after")
    await tap(28)
    var grab:Vector2=change.Point(50)
    mouse(grab,true)
    drag(change.Point(55))
    await flush()
    check(read_save().Life.Rewards.get("Editing",false),"safe editor checkpoint")
