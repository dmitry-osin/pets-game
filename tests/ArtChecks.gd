# T03/T38. Copy world/art and world/world.json from the first PictureChecks run
# to world/art and seed.json in a new marked root. Run twice for the saved draft.
# --fixed-fps 60. Use art45-, wide45- or compact45-. Screenshots stay in that root.
extends "PictureChecks.gd"

const PLACES := ["bedroom","kitchen","studio","pots","orchard","meadow"]
var returning := false
var rainbow: String
var extent45 := Vector2i(1280,800)

func run() -> void:
    var args := OS.get_cmdline_user_args()
    if args.size()!=1 or !args[0].begins_with("--pets-test-root="):
        quit(2)
        return
    var dest := args[0].trim_prefix("--pets-test-root=")
    var target := dest.path_join("world/world.json")
    if !FileAccess.file_exists(dest.path_join(".pets-test")):
        quit(2)
        return
    var data = JSON.parse_string(FileAccess.get_file_as_string(dest.path_join("seed.json")))
    if !data or data.Catalog.Originals.size()!=2:
        quit(2)
        return
    if dest.contains("compact45-"): extent45 = Vector2i(1024,768)
    if dest.contains("wide45-"): extent45 = Vector2i(1680,720)
    rainbow = data.Catalog.Originals[1]
    if FileAccess.file_exists(target):
        var saved = JSON.parse_string(FileAccess.get_file_as_string(target))
        if !saved or saved.Catalog.Originals!=data.Catalog.Originals or !saved.Draft:
            quit(2)
            return
        returning = true
        await super.run()
        return
    data.Pictures.Kitchen = rainbow
    data.Pictures.Candidate = null
    data.Pictures.Room = null
    data.Pictures.FromStudio = false
    data.Album.Open = false
    data.Album.Pages = false
    data.Garden.Second = {"Kind":7,"Slots":[1,1,1]}
    data.Garden.Third = {"Kind":1,"Slots":[2,2,2,2,2]}
    data.Garden.Fourth = {"Kind":10,"Slots":[0]}
    data.Cup.Portions = 2
    data.Orchard.Pears[2] = 87
    data.Basket.Counts.fill("17")
    data.Basket.Counts[12] = "1234567890123456789"
    data.Audio.Master.Muted = true
    var out := FileAccess.open(target,FileAccess.WRITE)
    var ints := RegEx.create_from_string("(\\d+)\\.0(?=[,}\\]])")
    out.store_string(ints.sub(JSON.stringify(data,"",true,true),"$1",true))
    out.close()
    await super.run()

func check_copy(house: Node, id: String, label: String) -> void:
    var rooms := house.get_node("Interior")
    for room in ["Bedroom","Kitchen","Studio"]:
        var frame := rooms.get_node(room+"Set/Frame")
        check(frame.Artwork==(rainbow if room=="Kitchen" else id) and frame.is_visible_in_tree(),label+" "+room)
        check(frame.get_node("Paper").material_override.albedo_texture!=null,label+" paper "+room)
    var bed := rooms.get_node_or_null("BedroomSet/LeafBed/Quilt")
    var lamp := rooms.get_node_or_null("BedroomSet/Lantern/Model/Toadstool")
    var stand := rooms.get_node_or_null("StudioSet/ArtStand/CloverStool")
    var paper := rooms.get_node_or_null("StudioSet/ArtStand/Paper")
    var live := current_scene.get_node("World/Layout/Studio/Scenery/Easel/Canvas")
    check(paper!=null and paper.material_override==live.material_override,label+" same drawing surface")
    var textured: bool = live.material_override.albedo_texture!=null
    check(textured==(returning or label!="title"),label+" draft texture")
    var stars := rooms.get_node("BedroomSet/Lantern/Stars")
    var lamp_on: bool = read_save().Bed.LampOn if label=="title" else world.ActiveSeconds>=600
    check(stars.visible==lamp_on,label+" lamp state")
    for room in ["Bedroom","Kitchen","Studio"]:
        var pane := rooms.get_node(room+"Set/"+room+"Set_sky") as MeshInstance3D
        var live_pane := current_scene.get_node("World/Layout/"+room+"/Scenery/"+room+"Set/"+room+"Set_sky") as MeshInstance3D
        check(pane.material_override!=null and pane.material_override==live_pane.material_override,label+" sky "+room)
    if label=="title" and returning:
        var lights := house.get_node("WindowLight")
        check(lights.is_visible_in_tree() and lights.get_child_count()==3,"evening windows")
        for light in lights.get_children():
            check(is_equal_approx(light.omni_range,5.4*house.scale.x), "interior window range")
            check(light.visible and light.light_energy>0 and light.position.z<0,"light inside room")
        var bulb := rooms.get_node("BedroomSet/Lantern/Glow") as OmniLight3D
        check(bulb.omni_range<=5.4*house.scale.x+.001,"miniature night light range")
        check(is_equal_approx(bulb.light_energy,2.4*house.scale.x) if lamp_on else bulb.light_energy==0,"miniature night light power")
    check(bed!=null and bed.is_visible_in_tree(),label+" real quilt")
    check(lamp!=null and lamp.is_visible_in_tree(),label+" real lamp")
    check(stand!=null and paper!=null and paper.is_visible_in_tree(),label+" real easel")
    var water := rooms.get_node("KitchenSet/Furniture/Mug/Water") as MeshInstance3D
    var surface := water.material_override as ShaderMaterial
    check(surface!=null and is_equal_approx(surface.get_shader_parameter("fill"),.5),label+" half cup")

func frames(count: int) -> void:
    if count==90 and current_scene.get_node("Start").visible:
        await super.frames(8)
        root.mode = Window.MODE_WINDOWED
        await super.frames(3)
        root.size = extent45
        if !returning:
            await super.frames(12)
            await shot("first-title")
    await super.frames(count)

func view(label: String) -> void:
    await frames(18)
    print("45/view ",label," ",root.get_visible_rect().size)
    await shot(label)

func exercise(previous: Dictionary) -> void:
    suite = "02-45/Art"
    if DisplayServer.get_name()!="headless":
        check(Vector2i(root.get_visible_rect().size)==extent45,"requested resolution")
    check(AudioServer.is_bus_mute(0),"no audio cues")
    check(route.Current==2 and !world.get_node("Album").Opened,"studio")
    if route.Current!=2: return
    original = previous.Catalog.Originals[0]
    book = world.get_node("Album")
    easel = world.get_node("Layout/Studio/Scenery/Easel")
    canvas = easel.get_node("Canvas")
    move(Vector2(170,120))
    if returning:
        check(canvas.material_override.albedo_texture!=null,"restored drawn sheet")
        var cottage := world.get_node("Meadow/House/Cottage")
        var glow := cottage.get_node("WindowLight")
        check(is_equal_approx(glow.get_child(0).omni_range,4.2*cottage.scale.x),"window range after title")
        check(glow.get_child(0).position.z>0 and !cottage.get_node("Interior").visible,"facade after title")
        await overview("reload")
        return
    await view("studio")
    palette = easel.get_node("Tools/Palette")
    if await enter():
        await sunshine()
        await view("paint")
        key(KEY_ESCAPE)
        await frames(70)
    press("Album")
    await frames(34)
    if book.Pages:
        click(book.TabPoint())
        await frames(38)
    await view("cover")
    click(book.TabPoint())
    await frames(38)
    await view("pages")
    click(book.BackPoint())
    await frames(50)
    await overview("day")
    await rooms("day")
    current_scene._process(601)
    await frames(100)
    await overview("late")
    await rooms("late")

func overview(light: String) -> void:
    press("Home")
    await frames(110)
    var home := world.get_node("HouseView")
    check(home.Opened,"cutaway")
    check_copy(home.get_node("Diorama/House"),original,"cutaway")
    await view(light+"-house")
    click(home.RoomPoint(1))
    await travel(1)
    press("Map")
    await frames(45)
    check_copy(atlas.get_node("Diorama/House"),original,"map")
    check_harvest()
    for place in 6:
        check(atlas.Hit(atlas.Point(place))==place,"map "+str(place))
    await view(light+"-map")
    key(KEY_ESCAPE)
    await frames(60)

func check_harvest() -> void:
    var pots := "Pots/Scenery/Pot%d/Plant"
    for i in range(1,5):
        var source := world.get_node("Layout/"+(pots%i))
        var copy := atlas.get_node("Diorama/"+(pots%i))
        check(source.get_node("Variety/Shoot").visible==copy.get_node("Variety/Shoot").visible,"shoot "+str(i))
        for slot in [3,3,5,1][i-1]:
            for prefix in ["Bud","Bloom","../Slot"]:
                var part: String = prefix+str(slot)
                check(source.get_node(part).visible==copy.get_node(part).visible,"pot %d "%i+part)
    for tree in ["AppleTree","PearTree"]:
        var path: String = "Orchard/Scenery/"+tree+"/"
        for i in (8 if tree=="AppleTree" else 6):
            for part in ["Bud","Blossom","Slot"]:
                var item: String = path+part+str(i)
                check(world.get_node("Layout/"+item).visible==atlas.get_node("Diorama/"+item).visible,item)

func rooms(light: String) -> void:
    for place in [1,0,5,4,3,2]:
        if route.Current!=place: await map_to(place)
        var hud := current_scene.get_node("WorldHud")
        check(hud.get_node("Home").is_visible_in_tree()==(place<3),"house button")
        if place<3:
            var wall := world.get_node("Layout/"+PLACES[place].capitalize()+"/Frame")
            check(wall.Artwork==(rainbow if place==1 else original),"room original")
            var top := camera.unproject_position(wall.to_global(Vector3(0,.84,.12)))
            check(top.y>0,PLACES[place]+" frame fully visible "+str(top))
        await view(light+"-"+PLACES[place])
        if place==0:
            var stars := world.get_node("Layout/Bedroom/Scenery/Lantern/Stars")
            check(stars.visible==(light=="late"),"bedroom lamp at "+light)
        if place==1 and light=="day":
            if await open(kitchen):
                await view("basket")
                key(KEY_ESCAPE)
                await frames(26)
        if place==5:
            camera.SetClose(true)
            await frames(60)
            await view(light+"-close")
            camera.SetClose(false)
            await frames(62)
        if place==3:
            press("Map")
            await frames(28)
            click(atlas.SpringPoint())
            await travel(3)
            check(route.AtSpring,"spring")
            await view(light+"-spring")
