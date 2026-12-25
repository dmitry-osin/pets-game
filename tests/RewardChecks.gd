extends "BirthChecks.gd"

var change: Node

func tap(id: int) -> void:
    click(change.Point(id))
    await flush()

func phase(id: int) -> bool:
    var ok:bool=nest.Phase==id and read_save().Life.Phase==id and !saves.Blocked
    check(ok,"published "+str(id))
    return ok

func exercise(previous: Dictionary) -> void:
    change=nest.get_node("Change")
    var entry:=int(previous.Life.Phase)
    if folder.contains("-roomgift03-") or folder.contains("-ballgift03-"):
        await install(previous)
        return
    var grant:=folder.contains("-grant03-")
    var stored:=folder.contains("-keep03-")
    var direct:=folder.contains("-direct03-") or folder.contains("-use03-")
    var state:=read_save()
    if entry==12:
        await frames(190)
        await tap(9)
        if !phase(13): return
        var red:Node3D=world.get_node("Meadow/Ball")
        check(red.position.distance_to(Vector3(2.2,.43,1.2))<.05,"ball reset on meadow, outside photo")
        var offer=read_save().Life.Rewards.Offer
        check(offer.Boxes.Direct==direct and read_save().Life.Rewards.Wear.Ball==0,"reset before boxes")
        await shot("boxes")
        await tap(5)
        if !phase(12): return
        await frames(190)
        await tap(9)
        check(read_save().Life.Rewards.Offer.Id==offer.Id,"same offer")
        if grant: return
        if folder.contains("-boxes03-"):
            check(offer.Boxes.Left==2 and offer.Boxes.Middle==2 and offer.Boxes.Right==2,"last group")
    if nest.Phase==13:
        if entry==13 and direct:
            check(change.Boxes and read_save().Life.Rewards.Offer.Boxes.Direct,"resume transparent boxes")
            await shot("boxes")
        var count:int=read_save().Life.Rewards.Grants.size()
        saves.set_process(false)
        click(change.Point(22))
        click(change.Point(20))
        await frames(15)
        check(saves.Writing and change.Boxes and !nest.Music,"closed until saved")
        saves.set_process(true)
        await flush()
        await frames(45)
        if !phase(14): return
        check(nest.MusicCue=="M08","music after grant")
        state=read_save()
        check(state.Life.Rewards.Grants.size()==count+1 and state.Life.Rewards.Grants[-1].Box==2,"one choice")
        if direct or count==8: check(state.Life.Rewards.Grants[-1].Item==9,"fairy flower")
        await shot("gift")
        if grant: return
    if nest.Phase==14:
        if grant: check(previous.Life.Rewards.Grants==read_save().Life.Rewards.Grants,"same gift")
        await tap(23)
        if !phase(15): return
        await frames(155)
        await shot("seed")
        await tap(25)
        if !phase(16): return
        await frames(120)
        await shot("bloom")
        if !stored:
            saves.set_process(false)
            click(change.Point(24))
            await frames(4)
            check(saves.Writing,"publishing editor entry")
            drag(Vector2(268,291))
            saves.set_process(true)
            await flush()
            await frames(3)
            await tap(70)
            check(read_save().Life.Rewards.Places.size()==1,"motion during write keeps selected flower")
            await tap(26)
        else:
            await tap(23)
        if !phase(17): return
        await frames(55)
        var snap=read_save().Life.Rewards.Grants[-1].Photo
        check(snap.Spot==(-1 if stored else 20),"portrait with own flower")
        await shot("photo")
        if stored or folder.contains("-portrait03-"): return
    if nest.Phase==17:
        await frames(145)
        await tap(26)
        if !phase(18): return
        if entry==17:
            check(previous.Life.Rewards.Grants==read_save().Life.Rewards.Grants,"no duplicate")
        await shot("book")
    if nest.Phase==18:
        await tap(5)
        if !stored:
            await tap(70)
            await frames(100)
            check(change.Visitor==read_save().Life.Story.Generation,"owner returns")
        if folder.contains("-use03-"):
            await tap(27)
            await shot("collection")
            for item in [1,2,3,4,5,6,0,4,5,6]:
                await tap(30+item)
                await frames(15)
                await shot("try-"+str(item)+"-"+str(change.OutfitCode))
                await tap(26)
                var wear=read_save().Life.Rewards.Wear
                var code:=int(wear.Ball)+4*int(wear.Quilt)+8*int(wear.Rug)+16*int(wear.Lamp)
                check(code==change.OutfitCode,"applied "+str(item))
            check(change.OutfitCode==0,"original")
        check(read_save().ActiveSeconds==previous.ActiveSeconds,"day frozen")

func install(previous: Dictionary) -> void:
    var is_ball:=folder.contains("-ballgift03-")
    var expected:=3 if is_ball else 16
    var frame:=world.get_node("Layout/Bedroom/Frame")
    if previous.Life.Phase==12:
        check(frame.Artwork!="","originally framed")
        await frames(190)
        await tap(9)
        check(frame.Artwork=="" and read_save().Catalog==previous.Catalog,"clear walls, keep originals")
        await tap(20)
        await frames(65)
        if !phase(14): return
        await tap(24)
        check(change.OutfitCode==expected,"try before confirming")
        await tap(5)
        check(change.OutfitCode==0 and nest.Phase==14,"cancel try")
        await tap(24)
        await shot("installed")
        await tap(26)
    if !phase(15): return
    check(change.OutfitCode==expected and frame.Artwork=="" and read_save().Catalog==previous.Catalog,"installed once")
