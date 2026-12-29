extends SceneTree

const ROOT = "res://village_art/"
const MONSTERS = {
	"crow": Rect2i(0, 0, 320, 336),
	"scarecrow": Rect2i(320, 0, 306, 336),
	"thief": Rect2i(626, 0, 319, 336),
	"goblin": Rect2i(945, 0, 309, 336),
	"knight": Rect2i(0, 344, 314, 280),
	"horse": Rect2i(314, 344, 312, 280),
	"lion": Rect2i(626, 344, 322, 280),
	"snail": Rect2i(948, 344, 306, 280),
	"bandit_king": Rect2i(0, 626, 325, 324),
	"bandit": Rect2i(325, 626, 300, 324),
	"bag": Rect2i(625, 626, 321, 324),
	"windmill": Rect2i(946, 626, 308, 324),
	"boar": Rect2i(0, 956, 325, 298),
	"snake": Rect2i(325, 956, 300, 298),
	"haystack": Rect2i(625, 956, 321, 298),
}
const EVENTS = ["potato_eaters", "knight_and_windmill", "friendly_villager", "painter", "seven_samurai"]
const ICONS = [
	"wine", "sunflowers", "starry_night", "self_portrait",
	"arles", "painted", "flutter", "cunning",
	"mounted_fall", "snail_sleep", "snail_shell", "containment",
	"tailwind", "headwind", "windmill_boss", "snail_boss"
]

var failed := false

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 2 or args[0] not in ["slice", "pack", "equipment", "spirits", "festival", "axes", "emblems", "samurai"]:
		push_error("Expected 'slice <source directory>' or 'pack <output.pck>'.")
		quit(1)
		return
	if args[0] in ["slice","equipment"]:
		var equipment := Image.load_from_file(args[1].path_join("equipment_buffs.png"))
		for i in range(1,3):
			save_icon("buff_"+["hat","mantle","saddle"][i],grid(equipment,3,1,i))
	if args[0] in ["slice","spirits"]:
		var spirits := Image.load_from_file(args[1].path_join("equipment_spirits.png"))
		for i in 2:
			var part := grid(spirits,3,1,i)
			part.resize(512,512,Image.INTERPOLATE_LANCZOS)
			save(ROOT+"monsters/spirit_"+["lion","horse"][i]+".png",part)
	if args[0] in ["slice","equipment","spirits"]:
		var hats := Image.load_from_file(args[1].path_join("scarecrow_hats.png"))
		save_icon("buff_hat",grid(hats,2,1,0))
		save(ROOT+"icons/loot_hat.png",cover(Image.load_from_file(args[1].path_join("straw_hat_card.png")),Vector2i(250,190)))
		for i in 2:
			var hat := grid(hats,2,1,i)
			hat.resize(512,512,Image.INTERPOLATE_LANCZOS)
			save(ROOT+"monsters/scarecrow_hat"+["","_bow"][i]+".png",hat)
	if args[0] in ["slice","festival"]:
		var trio := Image.load_from_file(args[1].path_join("festival_events.png"))
		for i in 3:
			var panel := Image.load_from_file(args[1].path_join("bonfire.png")) if i == 1 else grid(trio,1,3,i)
			save(ROOT+"events/"+["ranger","festival","armory"][i]+".png",cover(panel,Vector2i(2560,1200)))
	if args[0] in ["slice","axes"]:
		var axes := Image.load_from_file(args[1].path_join("river_axes.png"))
		# The event viewport crops both sides. Keep the axes in the central 16:9 area.
		axes.resize(2080,1200,Image.INTERPOLATE_LANCZOS)
		var framed := Image.create(2560,1200,false,axes.get_format())
		framed.blit_rect(axes,Rect2i(0,0,2080,1200),Vector2i(240,0))
		for x in 240:
			framed.blit_rect(axes,Rect2i((239-x)/12,0,1,1200),Vector2i(x,0))
			framed.blit_rect(axes,Rect2i(2079-x,0,1,1200),Vector2i(2320+x,0))
		save(ROOT+"events/golden_axe.png",framed)
	if args[0] == "samurai":
		save_samurai(args[1])
	elif args[0] == "slice":
		slice_atlases(args[1])
	elif args[0] == "pack":
		pack(args[1])
	if args[0] in ["slice","emblems"]:
		var emblems := Image.load_from_file(args[1].path_join("village_emblems.png"))
		clean_badges(emblems)
		for i in 4:
			save_icon(["king_boss","snail_boss","windmill_boss","freeze"][i],grid(emblems,2,2,i))
	if args[0] in ["slice","emblems","equipment","spirits"]:
		save_badges(args[1])
	if args[0] in ["slice","emblems","equipment","spirits"]:
		save(ROOT+"events/rope_dancer.png",cover(Image.load_from_file(args[1].path_join("rope_event.png")),Vector2i(2560,1200)))
		var cards := Image.load_from_file(args[1].path_join("cards70.png"))
		var names := ["gust","loot_hat","loot_red_cloth","loot_saddle","loot_storm","loot_tongs"]
		for i in names.size():
			var cell := grid(cards,2,3,i)
			save(ROOT+"icons/"+names[i]+".png",cover(cell.get_region(Rect2i(Vector2i.ZERO,cell.get_size()).grow(-4)),Vector2i(250,190)))
		save(ROOT+"icons/tightrope.png",cover(Image.load_from_file(args[1].path_join("rope70.png")),Vector2i(250,190)))
	quit(int(failed))

func clean_badges(sheet: Image) -> void:
	sheet.convert(Image.FORMAT_RGBA8)
	for y in sheet.get_height():
		for x in sheet.get_width():
			if sheet.get_pixel(x,y).a < .32:
				sheet.set_pixel(x,y,Color.TRANSPARENT)

func save_badges(source: String) -> void:
	var sheet := Image.load_from_file(source.path_join("village_badges.png"))
	clean_badges(sheet)
	var ids := ["aim","venom_fangs","containment","cunning","scorch",
		"tailwind","headwind","mounted_fall","snail_shell","bull",
		"buff_hat","buff_mantle","buff_saddle","disarm","magic_circle",
		"painted","donkey_bell","rat_flute","trap","tongs"]
	var xs := [0,307,564,825,1106,1402]
	var ys := [0,310,569,840,1122]
	for i in ids.size():
		var x := i%5
		var y := floori(i/5.0)
		var item := sheet.get_region(Rect2i(xs[x],ys[y],xs[x+1]-xs[x],ys[y+1]-ys[y]))
		if ids[i]!="tongs":
			save_icon(ids[i],item)
	save_tongs(source)
	var eye := Image.create_empty(192,144,false,Image.FORMAT_RGBA8)
	for y in 144:
		for x in 192:
			var v := Vector2(x-96,y-72)
			var arc := 1.0-pow(v.x/96.,2.)
			if absf(v.y)>68.*arc:
				continue
			var c := Color("864731") if v.y<0 else Color("613428")
			if absf(v.y)<48.*arc:
				c = Color("f5dfae")
				if v.length()<47.: c = Color("d98b30") if v.y<0 else Color("f9bc47")
				if v.length()<24.: c = Color("392129")
				if v.distance_to(Vector2(-19,-18))<10.: c = Color("fff3ce")
			eye.set_pixel(x,y,c)
	save_icon("single_eye",eye)


func check(error: Error, label: String) -> bool:
	if error == OK:
		return true
	push_error("%s failed: %s" % [label, error_string(error)])
	failed = true
	return false

func load_atlas(source: String, file: String, expected: Vector2i) -> Image:
	var atlas := Image.load_from_file(source.path_join(file))
	if atlas == null or atlas.get_size() != expected:
		push_error("Unexpected dimensions or missing atlas: " + file)
		failed = true
		return null
	return atlas

func grid(atlas: Image, columns: int, rows: int, index: int) -> Image:
	var size := Vector2(atlas.get_size()) / Vector2(columns, rows)
	@warning_ignore("integer_division")
	var cell := Vector2(index % columns, index / columns)
	var start := Vector2i((cell * size).round())
	var end := Vector2i(((cell + Vector2.ONE) * size).round())
	return atlas.get_region(Rect2i(start, end - start))

# Ignore faint paint flecks when establishing the ground contact and scale.
func prop_crop(image: Image) -> Image:
	var mask := image.duplicate() as Image
	mask.convert(Image.FORMAT_RGBA8)
	for y in mask.get_height():
		for x in mask.get_width():
			if mask.get_pixel(x,y).a < 0.32:
				mask.set_pixel(x,y,Color.TRANSPARENT)
	var bounds := mask.get_used_rect()
	return image.get_region(bounds.grow(2).intersection(Rect2i(Vector2i.ZERO, image.get_size()))) if bounds.has_area() else trimmed(image)

func trimmed(image: Image) -> Image:
	var bounds := image.get_used_rect()
	if bounds.has_area():
		return image.get_region(bounds)
	return image

func cover(image: Image, size: Vector2i, alignment: Vector2 = Vector2(0.5, 0.5)) -> Image:
	var source := Vector2(image.get_size())
	var target := Vector2(size)
	var shrink := minf(source.x / target.x, source.y / target.y)
	var crop := Vector2i((target * shrink).round())
	var start := Vector2i(((source - Vector2(crop)) * alignment).round())
	var result := image.get_region(Rect2i(start, crop))
	result.resize(size.x, size.y, Image.INTERPOLATE_LANCZOS)
	return result

func icon(image: Image, dimension: int) -> Image:
	var copy := trimmed(image)
	var size := Vector2(copy.get_size())
	var scaled := Vector2i((size * ((dimension - 18) / maxf(size.x, size.y))).round())
	copy.convert(Image.FORMAT_RGBA8)
	copy.resize(scaled.x, scaled.y, Image.INTERPOLATE_LANCZOS)
	var square := Image.create_empty(dimension, dimension, false, Image.FORMAT_RGBA8)
	var offset := Vector2i((Vector2(Vector2i(dimension, dimension) - scaled) * 0.5).floor())
	square.blit_rect(copy, Rect2i(Vector2i.ZERO, scaled), offset)
	return square

func outline(image: Image) -> Image:
	var size := image.get_size()
	var result := Image.create_empty(size.x, size.y, false, Image.FORMAT_RGBA8)
	for y in range(3, size.y - 3):
		for x in range(3, size.x - 3):
			var alpha := 0.0
			for offset in [Vector2i.ZERO, Vector2i(3, 0), Vector2i(-3, 0), Vector2i(0, 3),
				Vector2i(0, -3), Vector2i(2, 2), Vector2i(-2, -2), Vector2i(2, -2), Vector2i(-2, 2)]:
				alpha = maxf(alpha, image.get_pixel(x + offset.x, y + offset.y).a)
			result.set_pixel(x, y, Color(1.0, 0.89, 0.64, alpha))
	return result

func save(path: String, image: Image) -> void:
	check(DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(path.get_base_dir())), path.get_base_dir())
	check(image.save_png(path), path)

func save_icon(id: String, image: Image) -> void:
	var portrait := icon(image, 192)
	save(ROOT + "icons/" + id + ".png", portrait)
	if id in ["trap","wine", "sunflowers", "starry_night", "self_portrait", "arles", "donkey_bell", "shepherd_tonic", "stone_broth", "rat_flute"] or id.ends_with("_boss"):
		save(ROOT + "icons/" + id + "_outline.png", outline(portrait))

func save_samurai(source: String) -> void:
	var scene := Image.load_from_file(source.path_join("seven_samurai.png"))
	# Leave the sword elbow inside the 16:9 crop and the supporting hand clear of the options.
	var frame := scene.get_region(Rect2i(162,87,1504,705))
	save(ROOT+"events/seven_samurai.png",cover(frame,Vector2i(2560,1200)))

func save_raid(source: String) -> void:
	var scenes := Image.load_from_file(source.path_join("raid_events.png"))
	var beasts := Image.load_from_file(source.path_join("lion_bull.png"))
	var icons := Image.load_from_file(source.path_join("raid_icons.png"))
	save_samurai(source)
	for i in range(1,3):
		var tile := grid(scenes,1,3,i)
		var scene_id: String = ["seven_samurai","trap","bull"][i]
		save(ROOT+"events/"+scene_id+".png",cover(tile.get_region(Rect2i(Vector2i(0,5),tile.get_size()-Vector2i(0,10))),Vector2i(2560,1200)))
	for i in 4:
		var actor: String = ["lion_bite","lion_claw","lion_roar","bull"][i]
		var badge: String = ["trap","disarm","red_cloth","bull"][i]
		save_actor(actor,prop_crop(grid(beasts,2,2,i)))
		var item := prop_crop(grid(icons,2,2,i))
		save_reward_icon(badge,item)
		if i==0:
			save(ROOT+"icons/trap_outline.png",outline(icon(item,192)))
		if i==2:
			var cloth := Image.create_empty(500,380,false,Image.FORMAT_RGBA8)
			cloth.fill(Color("36212b"))
			item.resize(432,310,Image.INTERPOLATE_LANCZOS)
			cloth.blend_rect(item,Rect2i(0,0,432,310),Vector2i(34,35))
			save(ROOT+"icons/loot_red_cloth.png",cover(cloth,Vector2i(250,190)))

func save_gallery(source: String) -> void:
	var gallery := source.get_base_dir().path_join("van_gogh")
	var painter := Image.load_from_file(source.path_join("roadside_painter.png"))
	save(ROOT+"events/painter.png",cover(painter,Vector2i(2560,1200)))
	# The full canvas occupies the left side. Extend only the dark text field.
	var potatoes := Image.load_from_file(gallery.path_join("potato_eaters.jpg"))
	potatoes.convert(Image.FORMAT_RGB8)
	var w := roundi(1200.0*potatoes.get_width()/potatoes.get_height())
	potatoes.resize(w,1200,Image.INTERPOLATE_LANCZOS)
	var event := Image.create_empty(2560,1200,false,Image.FORMAT_RGB8)
	var shade := Color("11120f")
	event.fill(shade)
	event.blit_rect(potatoes,Rect2i(0,0,w,1200),Vector2i.ZERO)
	for x in range(1110,w):
		var opacity := smoothstep(1110,w,x)
		for y in range(1200):
			event.set_pixel(x,y,event.get_pixel(x,y).lerp(shade,opacity))
	save(ROOT+"events/potato_eaters.png",event)
	for id: String in ["arles","sunflowers","starry_night","self_portrait"]:
		var painting := Image.load_from_file(gallery.path_join(id+(".png" if id=="starry_night" else ".jpg")))
		painting.convert(Image.FORMAT_RGBA8)
		var size := Vector2i((Vector2(painting.get_size())*(344.0/maxi(painting.get_width(),painting.get_height()))).round())
		painting.resize(size.x,size.y,Image.INTERPOLATE_LANCZOS)
		var frame := Image.create_empty(384,384,false,Image.FORMAT_RGBA8)
		var area := Rect2i((Vector2i(384,384)-size)/2,size)
		frame.fill_rect(area.grow(16),Color("321e16"))
		frame.fill_rect(area.grow(12),Color("d4a961"))
		frame.fill_rect(area.grow(7),Color("795123"))
		frame.fill_rect(area.grow(4),Color("f6d097"))
		frame.blit_rect(painting,Rect2i(Vector2i.ZERO,size),area.position)
		save(ROOT+"icons/"+id+"_large.png",frame)
		save_icon(id,frame)
	save_tongs(source)

func save_tongs(source: String) -> void:
	var tongs := prop_crop(Image.load_from_file(source.path_join("warped_tongs.png")))
	var small := icon(tongs,128)
	save(ROOT+"icons/tongs.png",small)
	save(ROOT+"icons/tongs_outline.png",outline(small))
	save(ROOT+"icons/tongs_large.png",icon(tongs,256))

func save_rotor_and_crow(source: String) -> void:
	var sheet := load_atlas(source,"mill_crow.png",Vector2i(1254,1254))
	# Symmetric crop about the central rivet. Both meshes share the axle origin.
	var blades := sheet.get_region(Rect2i(30,4,610,610))
	var hub := prop_crop(sheet.get_region(Rect2i(684,60,488,470)))
	hub.resize(124,124,Image.INTERPOLATE_LANCZOS)
	save_actor("rotor",blades)
	save_actor("rotor_shaft",hub)
	save_actor("crow_ground",prop_crop(sheet.get_region(Rect2i(0,720,647,534))))
	save_actor("crow_launch",prop_crop(sheet.get_region(Rect2i(650,610,604,644))))

# The boss node tints its foreground and outline independently with the act palette.
func save_sigils(source: String) -> void:
	var sheet := Image.load_from_file(source.path_join("village_sigils.png"))
	var names := ["map_snail_boss","map_king_boss","map_windmill_boss","magic_circle"]
	for i in range(4):
		var glyph := prop_crop(grid(sheet,2,2,i))
		glyph.convert(Image.FORMAT_RGBA8)
		for y in glyph.get_height():
			for x in glyph.get_width():
				var alpha := smoothstep(.12,.85,glyph.get_pixel(x,y).a)
				glyph.set_pixel(x,y,Color(1,1,1,alpha))
		if i == 3:
			glyph.resize(180,180,Image.INTERPOLATE_LANCZOS)
			var badge := Image.create_empty(192,192,false,Image.FORMAT_RGBA8)
			for y in 192:
				for x in 192:
					var d := Vector2(x-95.5,y-95.5).length()
					var ink := glyph.get_pixel(x-6,y-6).a if d<90 else 0.0
					var col := Color("301c50").lerp(Color("ffdc85"),ink)
					col.a = 1.0-smoothstep(91,94,d)
					badge.set_pixel(x,y,col)
			save(ROOT+"icons/magic_circle.png",badge)
		else:
			var mark := icon(glyph,350)
			var path: String = ROOT+"icons/"+names[i]
			save(path+".png",mark)
			save(path+"_outline.png",outline(mark))


func slice_atlases(source: String) -> void:
	save_sigils(source)
	var monsters := load_atlas(source, "monsters-revised.png", Vector2i(1254, 1254))
	var events := load_atlas(source, "events.png", Vector2i(1817, 866))
	var more_events_a := load_atlas(source, "events-more-a.png", Vector2i(1774, 887))
	var more_events_b := load_atlas(source, "events-more-b.png", Vector2i(1816, 866))
	var rest := load_atlas(source, "rest-site.png", Vector2i(1672, 941))
	var forge := load_atlas(source, "forge-monsters.png", Vector2i(1774, 887))
	var crow_wing := load_atlas(source, "crow-wing-down.png", Vector2i(1254, 1254))
	var coach := load_atlas(source, "coach-travel.png", Vector2i(1254, 1254))
	var roadside := load_atlas(source, "oil_roadside.png", Vector2i(1254, 1254))
	var map := load_atlas(source, "oil_field.png", Vector2i(887, 1774))
	var icons := Image.load_from_file(source.path_join("icons.png"))
	var props := load_atlas(source, "props.png", Vector2i(2172, 724))
	if icons == null:
		push_error("Missing icon atlas")
		failed = true
	if failed:
		return

	for name in MONSTERS:
		var sprite := monsters.get_region(MONSTERS[name])
		save(ROOT + "monsters/" + name + ".png", trimmed(sprite))
	var forge_poses := {
		"mercenary": Rect2i(0, 0, 440, 442),
		"mercenary_dagger": Rect2i(440, 0, 417, 442),
		"mercenary_attack": Rect2i(857, 0, 480, 442),
		"mercenary_drink": Rect2i(1337, 0, 437, 442),
		"blacksmith": Rect2i(0, 442, 383, 445),
		"blacksmith_coals": Rect2i(383, 442, 513, 445),
		"blacksmith_attack": Rect2i(896, 442, 447, 445),
		"blacksmith_hit": Rect2i(1343, 442, 431, 445)
	}
	for name in forge_poses:
		save(ROOT + "monsters/" + name + ".png", trimmed(forge.get_region(forge_poses[name])))
	save(ROOT + "monsters/crow_wing_down.png", trimmed(crow_wing))
	save(ROOT + "landscapes/chest.png", trimmed(props.get_region(Rect2i(1195, 0, 469, 724))))
	save(ROOT + "landscapes/chest_open.png", trimmed(props.get_region(Rect2i(1664, 0, 508, 724))))

	for i in range(EVENTS.size()):
		var panel := grid(events, 2, 3, i)
		# Keep the subjects to the left of the quiet text area.
		save(ROOT + "events/" + EVENTS[i] + ".png", cover(panel, Vector2i(2560, 1200), Vector2(0.30, 0.5)))
	save_event_atlas(more_events_a, ["coachman", "market", "roadblock", "forge"])
	save_event_atlas(more_events_b, ["well", "beekeeper", "granary", "shrine"])
	var zarathustra := Image.load_from_file(source.path_join("zarathustra.png"))
	var scenes := ["rope_dancer", "shepherd", "donkey_festival"]
	for i in range(scenes.size()):
		var panel := grid(zarathustra, 2, 2, i)
		save(ROOT + "events/" + scenes[i] + ".png", cover(panel, Vector2i(2560, 1200), Vector2(0.5, 0.08)))
	var tales := Image.load_from_file(source.path_join("folktales.png"))
	var tale_names := ["golden_axe", "stone_soup", "piper", "cyclops", "north_wind"]
	for i in range(1, tale_names.size()):
		var panel := grid(tales, 2, 3, i)
		# Discard atlas dividers before resampling so adjacent scenes cannot bleed in.
		panel = panel.get_region(Rect2i(Vector2i(5,5), panel.get_size() - Vector2i(10,10)))
		save(ROOT + "events/" + tale_names[i] + ".png", cover(panel, Vector2i(2560, 1200), Vector2(0.30, 0.5)))

	for name: String in ["square", "battle_forge", "battle_orchard", "battle_tollgate", "battle_mill", "battle_field", "battle_wild"]:
		var path := source.path_join(name + ".png")
		var battle := Image.load_from_file(path)
		if battle == null:
			push_error("Missing battle background: " + path)
			failed = true
			continue
		save(ROOT + "landscapes/" + name + ".png", cover(battle, Vector2i(1920, 900), Vector2(0.5, 0.57)))
	save(ROOT + "landscapes/rest.png", cover(rest, Vector2i(1920, 1080)))
	# Make one continuous map before splitting it. The map displays 1920 × 1080
	# per tile and loads the textures at the game's 2035 × 1440 asset size.
	save(ROOT + "landscapes/map_field.png", map)
	var arch := load_atlas(source, "oil_arch.png", Vector2i(1254, 1254))
	arch.resize(305,305,Image.INTERPOLATE_LANCZOS)
	var hamlet := load_atlas(source, "oil_hamlet.png", Vector2i(1254, 1254))
	var cuts := [[0,320,628,941,1254],[0,277,633,937,1254],[0,266,635,932,1254],[0,311,628,925,1254]]
	var bands := [0,307,617,941,1254]
	for i in range(16):
		var r := i / 4
		var c := i % 4
		var bounds := Rect2i(cuts[r][c],bands[r],cuts[r][c+1]-cuts[r][c],bands[r+1]-bands[r])
		save(ROOT+"landscapes/roadside_%02d.png" % (16+i), prop_crop(arch if i == 10 else hamlet.get_region(bounds)))
	# Tight bounds keep the adjacent cutouts out of each billboard.
	var prop_rows := [0, 320, 643, 945, 1254]
	var cols := [[0,304,643,911,1254],[0,305,621,951,1254],[0,292,624,950,1254],[0,310,622,961,1254]]
	for i in range(16):
		if i == 7:
			var mill := Image.load_from_file(source.path_join("oil_mill_tower.png"))
			mill.resize(336,410,Image.INTERPOLATE_LANCZOS)
			save(ROOT + "landscapes/roadside_07.png",mill)
			continue
		var r := i / 4
		var c := i % 4
		if i == 15:
			r = 2
			c = 3
		var bounds := Rect2i(cols[r][c], prop_rows[r], cols[r][c+1]-cols[r][c], prop_rows[r+1]-prop_rows[r])
		save(ROOT + "landscapes/roadside_%02d.png" % i, prop_crop(roadside.get_region(bounds)))
	map = cover(map, Vector2i(1920, 3888))
	save(ROOT + "landscapes/map_above.png", map.get_region(Rect2i(0, 0, 1920, 324)))
	save(ROOT + "landscapes/map_below.png", map.get_region(Rect2i(0, 3564, 1920, 324)))
	map = map.get_region(Rect2i(0, 324, 1920, 3240))
	map.resize(2035, 4320, Image.INTERPOLATE_LANCZOS)
	var parts := ["map_top", "map_mid", "map_bottom"]
	for i in range(parts.size()):
		save(ROOT + "landscapes/" + parts[i] + ".png", grid(map, 1, parts.size(), i))

	for i in range(ICONS.size()):
		save_icon(ICONS[i], grid(icons, 4, 4, i))
	save_gallery(source)
	save_raid(source)
	save_rotor_and_crow(source)
	var rewards := Image.load_from_file(source.path_join("folk_rewards.png"))
	var loot := Image.load_from_file(source.path_join("loot_cards.png"))
	var card_names := ["dagger", "gland", "scimitar", "shield", "tonic", "javelin", "torch", "pistol", "reload", "lance", "claw", "hammer"]
	var portrait_size := Vector2i(250, 190)
	# The third row is shorter. Exclude the blended pixels at the panel boundaries.
	var columns := [0, 418, 836, 1254]
	var rows := [0, 314, 626, 905, 1254]
	for i in range(card_names.size()):
		@warning_ignore("integer_division")
		var row := i / 3
		var col := i % 3
		var rect := Rect2i(columns[col] + 1, rows[row] + 1, columns[col + 1] - columns[col] - 2, rows[row + 1] - rows[row] - 2)
		save(ROOT + "icons/loot_" + card_names[i] + ".png", cover(loot.get_region(rect), portrait_size))
	save(ROOT + "events/juniper.png", cover(Image.load_from_file(source.path_join("juniper.png")), Vector2i(2560, 1200)))
	save(ROOT + "icons/wind_pearl.png", cover(Image.load_from_file(source.path_join("wind_pearl.png")), portrait_size))
	var enemies := Image.load_from_file(source.path_join("hunters.png"))
	var pain := load_atlas(source, "giant_pain.png", Vector2i(2172,724))
	for i in range(3):
		save(ROOT + "monsters/giant_pain_%d.png" % i, grid(pain,3,1,i))
	var creatures := ["poacher", "large_haystack", "giant", "giant_eye"]
	for i in range(1, creatures.size()):
		var panel := grid(enemies, 2, 2, i)
		for y in range(panel.get_height()):
			for x in range(panel.get_width()):
				var pixel := panel.get_pixel(x, y)
				pixel.a = smoothstep(0.42, 0.8, pixel.a)
				panel.set_pixel(x, y, pixel)
		save(ROOT + "monsters/" + creatures[i] + ".png", trimmed(panel))
	var hunter := load_atlas(source, "masked_poacher.png", Vector2i(1536,1024))
	var hunter_names := ["poacher","poacher_unarmed","poacher_attack","poacher_reload","poacher_hit","poacher_torch"]
	# Align each pose by the midpoint of its boots.
	var centers := [275,756,1304,268,740,1320]
	for i in range(6):
		var frame := Image.create_empty(660,512,false,Image.FORMAT_RGBA8)
		
		var hunter_cuts := [0,530,1000,1536] if i < 3 else [0,520,975,1536]
		var left: int = hunter_cuts[i%3]
		var clip := Rect2i(left,0 if i < 3 else 512,hunter_cuts[i%3+1]-left,512)
		frame.blit_rect(hunter,clip,Vector2i(330+left-centers[i],0))
		save_actor(hunter_names[i],frame)
	var moves := load_atlas(source,"field_moves.png",Vector2i(1254,1254))
	var move_names := ["spearman_raise","spearman_attack","spearman_hit","boar_attack","boar_hit","snake_attack"]
	var areas := [Rect2i(0,0,414,405),Rect2i(425,0,402,405),Rect2i(836,0,418,405),
		Rect2i(0,412,460,394),Rect2i(462,412,356,394),Rect2i(823,412,431,394)]
	for i in range(6):
		save_actor(move_names[i],moves.get_region(areas[i]))
	var smash := load_atlas(source,"giant_moves.png",Vector2i(2172,724))
	for i in range(3):
		save_actor(["giant_raise","giant_attack","giant_hit"][i],grid(smash,3,1,i))
	var powers := Image.load_from_file(source.path_join("aim_and_fangs.png"))
	save_icon("aim", grid(powers, 2, 1, 0))
	save_icon("venom_fangs", grid(powers, 2, 1, 1))
	var spear := trimmed(Image.load_from_file(source.path_join("thrown_spear.png")))
	spear.resize(768, 92, Image.INTERPOLATE_LANCZOS)
	save(ROOT + "monsters/thrown_spear.png", spear)
	var fables := Image.load_from_file(source.path_join("fable_rewards.png"))
	save(ROOT + "icons/tightrope.png", cover(grid(rewards, 2, 2, 0), portrait_size))
	save(ROOT + "icons/gust.png", cover(grid(fables, 2, 2, 1), portrait_size))
	save_reward_icon("donkey_bell", grid(rewards, 2, 2, 1))
	save_reward_icon("shepherd_tonic", grid(rewards, 2, 2, 2))
	save_reward_icon("stone_broth", grid(fables, 2, 2, 2))
	save_reward_icon("rat_flute", grid(fables, 2, 2, 3))
	save_icon("coach_travel", coach.get_region(Rect2i(73, 220, 1099, 847)))
	var king := monsters.get_region(Rect2i(97, 629, 177, 180))
	save_icon("king_boss", king)

	slice_actions(source, "common-actions-revised.png", ["crow", "scarecrow", "thief", "goblin"],
		[438, 872, Vector4i(1329, 1340, 242, 274)], [445, 890, 1340])
	slice_actions(source, "elite-actions-revised.png", ["knight", "horse", "lion", "snail"],
		[445, 878, 1320], [440, 886, 1330])
	slice_actions(source, "boss-actions-revised.png", ["bandit_king", "bandit", "bag", "chest"],
		[Vector4i(455, 519, 172, 224), 902, 1350], [493, 899, 1350])
	# The visible stirrup belongs to the rider so it moves with the boot.
	var mount := load_atlas(source, "barding.png", Vector2i(2172,724))
	save_actor("horse",grid(mount,3,1,0))
	var witch := load_atlas(source,"academy_witch.png",Vector2i(1536,1024))
	for i in range(2):
		var figure := Image.create_empty(1050,1024,false,Image.FORMAT_RGBA8)
		var origin := 318 if i == 0 else 1105
		var region := Rect2i(0 if i==0 else 594,0,654 if i==0 else 942,1024)
		figure.blit_rect(witch,region,Vector2i(525+region.position.x-origin,0))
		for y in range(1024):
			var cut := (595 if y<410 else 677)+525-origin
			for x in range(maxi(0,cut) if i==0 else 0,1050 if i==0 else mini(cut,1050)):
				figure.set_pixel(x,y,Color.TRANSPARENT)
		save_actor("witch" if i==0 else "witch_attack",figure.get_region(Rect2i(192,0,666,1024)) if i==0 else figure)
	var academy := Image.load_from_file(source.path_join("academy_loot.png"))
	var items := ["feather","hat","mantle","saddle","tongs","fireball","ice","storm","scorch"]
	for i in range(items.size()):
		if items[i] == "hat": continue
		var tile := grid(academy,3,3,i)
		var picture := cover(tile.get_region(Rect2i(Vector2i(5,5),tile.get_size()-Vector2i(10,10))),portrait_size)
		save(ROOT + "icons/loot_" + items[i] + ".png",picture)
	save_icon("scorch", Image.load_from_file(source.path_join("scorch.png")))
	# Both poses share a boot baseline. The extended sword shifts the attack crop.
	var rider := load_atlas(source, "mounted_knight.png", Vector2i(1774,887))
	save(ROOT + "monsters/knight.png", rider.get_region(Rect2i(90,40,720,800)))
	save(ROOT + "monsters/knight_attack.png", rider.get_region(Rect2i(810,40,960,800)))
	var fields := load_atlas(source, "field_creatures.png", Vector2i(1254, 1254))
	var field_names := ["boar", "snake", "haystack", "large_haystack"]
	for i in range(4):
		var sprite := grid(fields, 2, 2, i)
		for y in range(sprite.get_height()):
			for x in range(sprite.get_width()):
				if sprite.get_pixel(x,y).a < 0.12:
					sprite.set_pixel(x,y,Color.TRANSPARENT)
		save(ROOT + "monsters/" + field_names[i] + ".png", trimmed(sprite))
	var gremlins := load_atlas(source, "village_gremlins.png", Vector2i(1254, 1254))
	var poses := ["goblin", "goblin_attack", "goblin_hit", "spearman"]
	for i in range(poses.size()):
		# The dagger and spear tips extend past the nominal centre line.
		var split := 569 if i < 2 else 605
		var region := Rect2i(0 if i%2 == 0 else split, 0 if i < 2 else 627, split if i%2 == 0 else 1254-split, 627)
		var pose := gremlins.get_region(region)
		for y in range(pose.get_height()):
			for x in range(pose.get_width()):
				if pose.get_pixel(x,y).a < 0.06:
					pose.set_pixel(x,y,Color.TRANSPARENT)
		save(ROOT + "monsters/" + poses[i] + ".png", trimmed(pose))

func save_reward_icon(id: String, item: Image) -> void:
	for y in range(item.get_height()):
		for x in range(item.get_width()):
			var pixel := item.get_pixel(x, y)
			pixel.a = smoothstep(0.25, 0.8, pixel.a)
			item.set_pixel(x, y, pixel)
	save_icon(id, item)

func save_event_atlas(atlas: Image, names: Array) -> void:
	for i in range(names.size()):
		save(ROOT + "events/" + names[i] + ".png", cover(grid(atlas, 2, 2, i), Vector2i(2560, 1200)))

func slice_actions(source: String, filename: String, names: Array, attack_cuts: Array, hit_cuts: Array) -> void:
	var atlas := load_atlas(source, filename, Vector2i(1774, 887))
	if atlas == null:
		return
	var attack_row := split_row(atlas, 0, 443, [0] + attack_cuts + [atlas.get_width()])
	var hit_row := split_row(atlas, 443, 444, [0] + hit_cuts + [atlas.get_width()])
	for i in range(names.size()):
		var name: String = names[i]
		if name == "chest":
			save(ROOT + "landscapes/chest_glow.png", hit_row[i])
		else:
			save(ROOT + "monsters/" + name + "_attack.png", attack_row[i])
			if name == "knight":
				save(ROOT + "monsters/knight_standing.png", hit_row[i])
				save(ROOT + "monsters/knight_hit.png", attack_row[i])
			else:
				save(ROOT + "monsters/" + name + "_hit.png", hit_row[i])

func cut_x(edge: Variant, row_y: int) -> int:
	if edge is Vector4i:
		return roundi(lerpf(edge.x, edge.y, clampf(inverse_lerp(edge.z, edge.w, row_y), 0.0, 1.0)))
	return edge

func split_row(atlas: Image, top: int, height: int, boundaries: Array) -> Array[Image]:
	var sprites: Array[Image] = []
	for i in range(boundaries.size() - 1):
		var left: Variant = boundaries[i]
		var right: Variant = boundaries[i + 1]
		var start := mini(cut_x(left, 0), cut_x(left, height - 1))
		var end := maxi(cut_x(right, 0), cut_x(right, height - 1))
		var cell := Image.create_empty(end - start, height, false, Image.FORMAT_RGBA8)
		for y in range(height):
			var x := cut_x(left, y)
			var width := cut_x(right, y) - x
			cell.blit_rect(atlas, Rect2i(x, top + y, width, 1), Vector2i(x - start, y))
		sprites.append(trimmed(cell))
	return sprites

func pack(output: String) -> void:
	var packer := PCKPacker.new()
	if not check(packer.pck_start(output), output):
		return
	for folder in ["monsters", "events", "landscapes", "icons"]:
		var directory: String = ROOT + folder
		for file in DirAccess.get_files_at(directory):
			var path := directory.path_join(file)
			if file.ends_with(".tscn") or file.ends_with(".gdshader"):
				check(packer.add_file(path, path), path)
			if file == "village_sunset.png.import" or not file.ends_with(".png.import"):
				continue
			var config := ConfigFile.new()
			if not check(config.load(path), path):
				continue
			check(packer.add_file(path, path), path)
			for imported in config.get_value("deps", "dest_files", []):
				check(packer.add_file(imported, imported), imported)
	for language in ["eng", "zhs"]:
		var keyword_path: String = "res://TalesOfTheSpire/localization/" + language + "/card_keywords.json"
		check(packer.add_file(keyword_path, keyword_path), keyword_path)
	check(packer.flush(), "finish " + output)






func save_actor(id: String, frame: Image) -> void:
	for y in frame.get_height():
		for x in frame.get_width():
			var c := frame.get_pixel(x,y)
			c.a = smoothstep(0.18,0.78,c.a)
			frame.set_pixel(x,y,c)
	save(ROOT + "monsters/" + id + ".png",frame)
