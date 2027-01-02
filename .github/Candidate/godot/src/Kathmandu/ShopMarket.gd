extends RefCounted
const Kit := preload("res://src/Kathmandu/ShopKit.gd")
## Working bays viewed across the public aisle. Feet and goods share the same supports.
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const OAK := "935d3f"
const DARK := "493129"
const STEEL := "b6c4c6"
const BRASS := "cc9f52"
const INK := "273537"
const TILE := .006
# Reposition the existing local light towards the working side. No additional lights.
const LIGHTS := {"books":"fff3d6", "craft":"ffcb8b", "produce":"e8f7ff",
    "textile":"fff0d2", "tailor":"fff8e8", "butcher":"d9f3ff"}
const CABINETS := [-1.75,-.56,.56,1.75]
const CRATES := [-1.75,-1.108,-.554,0.,.554,1.108,1.75]
const JOINTS := {"books":CABINETS,"craft":CABINETS,"produce":CRATES,
    "textile":CABINETS,"tailor":CABINETS,"butcher":CABINETS}
const GLASS_FRONT := .869
const GLASS_SIZE := Vector2(1.026,.772)
var stock := Stock.new()

func furnish(frame, k, trade: String, layout: int) -> void:
    match trade:
        "books":
            _bookshop(frame,k,layout)
        "produce":
            _greens(frame,k,layout)
        "craft":
            _gallery(frame,k,layout)
        "textile","tailor","butcher":
            var a := (layout-1)*1.12
            var b := ((layout+1)%3-1)*1.12
            var c := ((layout+2)%3-1)*1.12
            match trade:
                "textile":
                    _cloth(frame,k,a,b,c,layout)
                "tailor":
                    _tailor(frame,k,a,b,c,layout)
                "butcher":
                    _cold_case(frame,k,a,layout)
                    _weigh(frame,k,b,layout)
                    _cold_case(frame,k,c,layout+3)

# Three low modular platforms. The visitor can walk up to the comparison
# mat between the shawls, beside the hanging rail or behind the swatch desk.
func _cloth(f,k,a: float,b: float,c: float,layout: int) -> void:
    var dye: String = ["873442","2c6662","4f4775"][layout]
    for x in [a,b,c]:
        var sample: bool = x == b
        var height: float = [.31,.528,.792][layout]
        var edge := .493 if sample else .976 if x == a else .826
        var depth := edge+.214
        var z := edge-depth*.5
        var p := Vector3(x,height,z)
        f.box(Vector3(x,height*.5-.039,z),Vector3(1.057,height-.09,depth-.043),DARK,"wood")
        f.box(p-Vector3.UP*.07,Vector3(1.104,.028,depth),OAK,"wood")
        f.box(p-Vector3.UP*.028,Vector3(1.087,.056,depth-.01),dye,"fabric")
        for i in 2:
            k.box(Vector3(x,height-.016-i*.022,edge-.003),Vector3(1.084,.008,.005),"efb267","fabric")
        if sample:
            _swatches(f,k,x,height,layout)
        else:
            for i in 3:
                stock.put(k,"shawl_fold",Vector3(x+(i-1)*.339,height,edge-.163),0,layout+i+(3 if x==c else 0))
            for i in 7:
                stock.put(k,"bolt_roll",Vector3(x+(i-3)*.144,height,edge-.692),90,i+layout)
        if layout == 2 and x == c:
            _bolts(f,k,x,height)
        else:
            _shawls(f,k,x,layout+int(x*4)+7)
    f.box(Vector3(b,2.412,-.106),Vector3(1.084,.22,.484),dye,"wood")
    k.imprint(Vector3(b,2.416,.14),Vector2(1.012,0.199),Kit.Print.DHAKA)
    k.box(Vector3(b,2.284,.088),Vector3(.94,.036,.053),LIGHTS.textile,"light")

func _swatches(f,k,x: float,height: float,layout: int) -> void:
    var p := Vector3(x,height,.153)
    # Six overlapping leaves, sewn together at a brass binding.
    f.box(p+Vector3(0,.009,-.048),Vector3(.898,.018,.424),"efe1c7","paper")
    for i in 6:
        var colour: String = Stock.CLOTH[(i+layout)%7]
        var q := p+Vector3(-.344+i*.14,.02+i*.004,.028)
        k.box(q,Vector3(.181,.004,.408),colour,"fabric")
        for j in 12:
            k.box(q+Vector3(-.079+.014*j,0,.217),Vector3(.004,.003,.026),colour,"fabric")
    k.box(p+Vector3(0,.037,-.172),Vector3(.911,.057,.052),BRASS,"brass")
    for sign_x in [-1,1]:
        k.tube(p+Vector3(sign_x*.409,.067,-.172),Vector3(.017,.006,.017),DARK,"metal")

func _shawls(f,k,x: float,seed_: int) -> void:
    var p := Vector3(x,2.155,-.062)
    for s in [-1,1]:
        var end := p+Vector3(s*.518,0,0)
        f.rod(end,end-Vector3.BACK*.285,.036,OAK,"wood")
        f.oval(end,Vector3(.064,.064,.064),BRASS,"brass")
    f.rod(p-Vector3.RIGHT*.536,p+Vector3.RIGHT*.536,.024,BRASS,"brass")
    for i in 3:
        stock.put(k,"shawl_hang",p+Vector3.RIGHT*(i-1)*.336,0,i+seed_,.89)

func _bolts(f,k,x: float,y: float) -> void:
    for s in [-1,1]:
        f.box(Vector3(x+s*.526,1.587,-.017),Vector3(.036,1.59,.368),DARK,"wood")
    for row in 4:
        var top := y+.249+.433*row
        f.box(Vector3(x,top-.018,-.017),Vector3(1.047,.036,.358),OAK,"wood")
        if row < 3:
            for i in 12:
                stock.put(k,"bolt_flat",Vector3(x+(i-5.5)*.083,top,-.013),0,i+row*3)

# Dress form and cutting bench, curtain and pressing station, or side-by-side
# treadles. Use the recessed table for measuring or laying out cloth.
func _tailor(f,k,a: float,b: float,c: float,layout: int) -> void:
    _machine(f,k,c,layout)
    if layout == 2:
        _machine(f,k,a,0)
    else:
        _fitting(f,k,a,layout)
    _bench(f,b,.882,.508)
    f.box(Vector3(b,.886,.158),Vector3(1.048,.008,.624),"2e5c56","fabric")
    for i in 41:
        var tick := .049 if i%5 == 0 else .028
        k.box(Vector3(b+(i-20)*.025,.891,.462-tick*.5),Vector3(.003,.002,tick),"e8d2a2","paint")
    stock.put(k,"iron",Vector3(b+.331,.89,.031),0,layout)
    stock.put(k,"tape",Vector3(b-.423,.89,.345),0)
    stock.put(k,"scissors",Vector3(b+.177,.89,.305),72)
    stock.put(k,"buttons",Vector3(b-.291,.89,.03))
    f.box(Vector3(b,1.781,-.289),Vector3(1.056,1.018,.116),"683c2f","wood")
    k.imprint(Vector3(b,2.178,-.225),Vector2(0.956,0.18),Kit.Print.TAILOR)
    for row in 3:
        var y := 1.336+row*.248
        f.box(Vector3(b,y-.016,-.119),Vector3(1.031,.032,.224),OAK,"wood")
        for i in 10:
            stock.put(k,"cone",Vector3(b+(i-4.5)*.097,y,-.103),0,i+row*2,1.31)
    f.box(Vector3(b,2.323,-.012),Vector3(1.077,.066,.664),DARK,"wood")
    k.box(Vector3(b,2.268,.261),Vector3(.985,.044,.055),LIGHTS.tailor,"light")

func _bench(f,x: float,y: float,edge: float) -> void:
    var depth := edge+.218
    var h := y-.058-TILE
    f.box(Vector3(x,y-.029,edge-depth*.5),Vector3(1.103,.058,depth),OAK,"wood")
    for s in [-1,1]:
        var leg := Vector3(x+s*.462,TILE+h*.5,edge-depth*.5)
        for z in [-.254,.254]:
            f.box(leg+Vector3.BACK*z,Vector3(.065,h,.057),INK,"metal")
        f.box(Vector3(leg.x,.064,leg.z),Vector3(.063,.074,.556),INK,"metal")

func _machine(f,k,x: float,variant: int) -> void:
    _bench(f,x,.792,.569)
    stock.put(k,"sewing",Vector3(x-.054,.7965,.141),0,variant,1.05)
    stock.put(k,"cone",Vector3(x+.389,.792,.121),0,variant,1.18)
    stock.put(k,"scissors",Vector3(x+.19,.792,.424),63)
    for i in 5:
        stock.put(k,"thread",Vector3(x-.369+i*.066,.792,.452),0,i+variant,1.3)
    # Treadle suspended from a cross shaft. The near stool sits clear of it.
    f.rod(Vector3(x-.462,.159,.106),Vector3(x+.462,.159,.106),.031,INK,"metal")
    f.box(Vector3(x,.182,.106),Vector3(.373,.026,.276),INK,"metal",Vector3(.117,0,0))
    for j in 9:
        k.box(Vector3(x+(j-4)*.039,.196,.106),Vector3(.015,.008,.269),STEEL,"metal",Vector3(.117,0,0))
    var p := Vector3(x-.077,TILE,.836)
    for s in [-1,1]:
        for t in [-1,1]:
            f.rod(p+Vector3(.126*s,.424,.122*t),p+Vector3(.156*s,.007,.15*t),.035,STEEL,"metal")
    f.tube(p+Vector3.UP*.443,Vector3(.414,.058,.414),DARK,"wood")
    f.tube(p+Vector3.UP*.481,Vector3(.405,.04,.405),"813631","fabric")
    for side in [-1,1]:
        f.rod(Vector3(x+side*.406,1.58,-.344),Vector3(x+side*.406,1.58,.248),.025,INK,"metal")
    f.box(Vector3(x,1.58,.266),Vector3(.94,.067,.08),INK,"metal")
    k.box(Vector3(x,1.537,.264),Vector3(.903,.019,.057),LIGHTS.tailor,"light")

func _fitting(f,k,x: float,layout: int) -> void:
    var edge := .964 if layout else .816
    f.box(Vector3(x,.067,edge-.504),Vector3(1.081,.122,1.008),DARK,"wood")
    f.box(Vector3(x,.14,edge-.504),Vector3(1.094,.024,1.008),"997348","fabric")
    stock.put(k,"dummy",Vector3(x,.152,.259),-15,layout,1.11)
    if layout == 1:
        for side in [-1,1]:
            var end := Vector3(x+side*.494,2.274,.767)
            f.rod(end,end-Vector3.BACK*1.11,.035,BRASS,"brass")
            for i in 6:
                var at := end-Vector3(side*(.019+i*.041),0,0)
                f.tube(at-Vector3.UP*1.025,Vector3(.068,2.05,.111),"6f3951" if i%2 else "903c55","fabric")
                k.rod(at,at+Vector3.BACK*.051,.014,BRASS,"brass")
        f.rod(Vector3(x-.53,2.274,.767),Vector3(x+.53,2.274,.767),.036,BRASS,"brass")
    else:
        for i in 6:
            stock.put(k,"bolt_roll",Vector3(x+(i-2.5)*.153,.152,.669),90,i,.59)

# Tall, close-packed stacks interrupted by a projecting bank of flat files.
# Map pockets step down towards the aisle, with a retaining rail on each row.
func _bookshop(f,k,layout: int) -> void:
    f.box(Vector3(0,1.23,-.218),Vector3(3.38,2.448,.055),DARK,"wood")
    f.box(Vector3(0,2.432,.067),Vector3(3.45,.072,.635),OAK,"wood")
    for j in 4:
        f.box(Vector3((j-1.5)*1.12,1.201,.046),Vector3(.043,2.39,.473),DARK,"wood")
    for bay in 3:
        var x := (bay-1)*1.12
        var maps := bay == (layout+1)%3
        var depth := .99 if maps else .53
        var lip := depth-.185
        f.box(Vector3(x,.242,lip-depth*.5),Vector3(1.075,.472,depth),DARK,"wood")
        for drawer in 3:
            var p := Vector3(x,.094+.15*drawer,lip)
            k.box(p+Vector3.BACK*.012,Vector3(1.05,.138,.024),OAK,"wood")
            k.box(p+Vector3.BACK*.027,Vector3(.14,.054,.006),BRASS,"brass")
            k.box(p+Vector3.BACK*.031,Vector3(.115,.035,.003),"f7e3b1","paper")
            for side in [-1,1]:
                k.box(p+Vector3(side*.36,0,.048),Vector3(.16,.026,.048),BRASS,"brass")
        for row in 6:
            var y := .51+.31*row
            var edge := lip if row == 0 else .275
            f.box(Vector3(x,y-.016,(edge-.185)*.5),Vector3(1.075,.032,edge+.185),OAK,"wood")
            if maps and row < 3:
                _maps(f,k,x,y,row,layout)
            else:
                for col in 2:
                    var slot := bay*17+row*2+col+layout*5
                    var cover := slot%4 == 1
                    var good := "book_thick" if slot%3 == 0 else "book"
                    var size := .91+.04*(slot%5)
                    stock.fill(k,good,Vector3(x-.265+.53*col,y,.046),Vector2(.51,.31),
                        {"turn":-90 if cover else 0,"size":size,"i":slot,"deep":1,
                        "loose_turn":0.,"gap":.002,"lack":.0,"loose":.001})
        f.box(Vector3(x,2.321,.26),Vector3(1.075,.155,.054),"583731","wood")
        # Rotate the headings with the stock. The map stand moves one bay
        # each time, and the two remaining sections must stay distinct.
        var heading: String = ["Nepal", "TREK MAPS", "Fiction"][(bay + 3 - layout) % 3]
        k.label(Vector3(x,2.32,.292),heading,.078,"ffe2a1",Kit.Lettering.SERIF,.99)
        f.box(Vector3(x,2.388,.332),Vector3(1.01,.016,.043),LIGHTS.books,"light")

func _maps(f,k,x: float,y: float,row: int,layout: int) -> void:
    var z := .724-.163*row
    var h := .51+row*.158
    # The pocket rises from the file top. The wall shelf behind it is still stocked.
    if row > 0:
        f.box(Vector3(x,.51+(h-.51)*.5,z-.036),Vector3(1.04,h-.51,.163),OAK,"wood")
    f.box(Vector3(x,h+.112,z-.096),Vector3(1.04,.224,.022),DARK,"wood")
    for j in 7:
        stock.put(k,"map_folded",Vector3(x+(j-3)*.144,h,z-.073),0,j+layout+row)
    k.box(Vector3(x,h+.052,z-.048),Vector3(1.04,.024,.018),BRASS,"brass")
    for side in [-1,1]:
        k.box(Vector3(x+side*.51,h+.05,z-.066),Vector3(.02,.10,.055),OAK,"wood")
    for j in 5:
        stock.put(k,"book",Vector3(x+(j-2)*.20,y,.024),-90,layout+row*5+j)

# Two banks of brassware flank a recessed demonstration table. The mallets
# and brocade pads belong to the bowl model. Keep the masks on separate pegs.
func _gallery(f,k,layout: int) -> void:
    var felt: String = ["862637","215460","963d25"][layout]
    f.box(Vector3(0,1.239,-.225),Vector3(3.4,2.466,.054),DARK,"wood")
    f.box(Vector3(0,2.443,.072),Vector3(3.46,.072,.556),felt,"wood")
    for side in [-1,1]:
        var x: float = side*1.12
        var reach := .81 if layout == 0 or side == 2*layout-3 else .56
        f.box(Vector3(x,.207,(reach-.19)*.5),Vector3(1.10,.402,reach+.19),DARK,"wood")
        for j in 7:
            k.box(Vector3(x+(j-3)*.144,.205,reach+.01),Vector3(.13,.313,.02),OAK,"wood")
        for row in 4:
            var y := .45+row*.319
            var edge := reach if row == 0 else .422 if row == 1 else .233
            var p := Vector3(x,y,(edge-.19)*.5)
            f.box(p-Vector3.UP*.024,Vector3(1.10,.036,edge+.19),OAK,"wood")
            f.box(p-Vector3.UP*.003,Vector3(1.10,.006,edge+.19),felt,"fabric")
            f.box(Vector3(x,y-.019,edge+.004),Vector3(1.10,.019,.008),BRASS,"brass")
            var count := 3 if row < 2 else 4
            for j in count:
                var at := Vector3(x+(j-(count-1)*.5)*(1.064/count),y,edge-.19)
                stock.put(k,"bowl_sing",at,8*(j-1),row+j+layout,1.54-.15*row+.055*(j%2))
            if row < 2:
                for j in 5:
                    stock.put(k,"bowl_plain",Vector3(x+(j-2)*.204,y,-.069),0,0,1.16)
        for s in [-1,1]:
            f.box(Vector3(x+s*.531,1.406,-.164),Vector3(.038,2.,.057),BRASS,"brass")
        for j in 3:
            var at := Vector3(x+(j-1)*.336,2.19,-.056)
            k.rod(at,at-Vector3.BACK*.145,.018,BRASS,"brass")
            stock.put(k,Stock.MASKS[(j+layout+int(side)+4)%4],at,0,0,1.47)
        f.box(Vector3(x,2.394,.206),Vector3(.92,.026,.052),LIGHTS.craft,"light")
    # A suspended gong over a single large bowl, with room to step in.
    f.box(Vector3(0,.361,.074),Vector3(1.035,.71,.532),OAK,"wood")
    f.box(Vector3(0,.736,.089),Vector3(1.077,.04,.572),felt,"fabric")
    stock.put(k,"bowl_sing",Vector3(0,.756,.115),12,layout,2.51)
    for s in [-1,1]:
        k.rod(Vector3(s*.18,2.41,.01),Vector3(s*.18,1.986,.01),.014,felt,"fabric")
    for ring in [[.815,.048,BRASS],[.725,.062,"875731"],[.681,.076,BRASS],[.226,.094,"815331"]]:
        f.tube(Vector3(0,1.65,.01),Vector3(ring[0],ring[1],ring[0]),ring[2],"brass",Vector3(PI/2,0,0))
    k.oval(Vector3(0,1.65,.057),Vector3(.176,.075,.176),BRASS,"brass",Vector3(PI/2,0,0))

# Low, cloth-covered Asan display with an inset weigh station. Keep the
# slatted boxes and woven trays separate so the piled goods sit on the bases.
func _greens(f,k,layout: int) -> void:
    var tarp: String = ["316b93","24766c","385978"][layout]
    # Keep the coarse crops in the deep crates and loose round fruit on
    # the shallow trays. Reuse a batch for the portion at the scale.
    var stand: int = [0,4,2][layout]
    var crates := [5,14,6,9] # Cauliflower, aubergines, cabbage, greens.
    var trays := [3,0,2,4] # Oranges, tomatoes, onions, apples.
    for lane in 6:
        var x := (lane-2.5)*.554
        var slot := (lane+layout-(2 if lane>stand else 0))%4
        var scale := lane == stand
        var weigh := scale or lane == stand+1
        var edge := .487 if weigh else 1.048 if (lane+layout)%3 else .929
        for row in 2:
            if weigh and row == 1:
                continue
            var back := -.198 if row == 0 else .363
            var lip := .355 if row == 0 and not weigh else edge
            var depth := lip-back
            var y := .844 if weigh else .664 if row == 0 else .305
            var p := Vector3(x,y,(lip+back)*.5)
            f.box(Vector3(x,(y-.014+TILE)*.5,p.z),Vector3(.548,y-.014-TILE,depth),DARK,"wood")
            f.box(p-Vector3.UP*.007,Vector3(.552,.014,depth),tarp,"fabric")
            f.box(Vector3(x,y-.091,lip+.005),Vector3(.548,.175,.01),tarp,"fabric")
            for fold in 5:
                k.box(Vector3(x+(fold-2)*.107,y-.092,lip+.012),Vector3(.012,.166,.007),"427996","fabric")
            if scale:
                stock.put(k,"scale",p,0,layout,1.4)
            elif weigh:
                stock.put(k,"nanglo",p)
                k.heap(trays[layout],p+Vector3.UP*.008,Vector2(.43,.43),.144,true)
            elif row == 0:
                stock.slats(k,p,.526,.146,.53)
                k.heap(crates[slot],p+Vector3.UP*.012,Vector2(.48,.48),.24)
            else:
                stock.put(k,"nanglo",p)
                k.heap(trays[slot],p+Vector3.UP*.008,Vector2(.43,.43),.184,true)
    # Bracketed sunshade, rolled hem and lamps suspended below the canvas.
    for x in [-1.59,1.59]:
        f.box(Vector3(x,2.142,-.32),Vector3(.067,.637,.06),INK,"metal")
        f.rod(Vector3(x,2.42,-.298),Vector3(x,2.196,1.034),.038,INK,"metal")
        f.rod(Vector3(x,1.854,-.298),Vector3(x,2.234,.81),.03,INK,"metal")
    for j in 13:
        var x := (j-6)*.26
        var c := "bb5536" if j%2 else "f0bc5a"
        f.box(Vector3(x,2.33,.373),Vector3(.26,.025,1.35),c,"fabric",Vector3(.166,0,0))
        f.box(Vector3(x,2.134,1.036),Vector3(.26,.17,.02),c,"fabric")
    f.rod(Vector3(-1.698,2.05,1.035),Vector3(1.698,2.05,1.035),.037,tarp,"fabric")
    for x in [-.916,.916]:
        k.rod(Vector3(x,2.326,.398),Vector3(x,2.011,.398),.013,INK,"rubber")
        k.tube(Vector3(x,2.018,.398),Vector3(.21,.056,.21),INK,"metal")
        k.oval(Vector3(x,1.947,.398),Vector3(.117,.132,.117),LIGHTS.produce,"light")
    f.box(Vector3(0,1.68,-.26),Vector3(2.68,.38,.179),"245b49","wood")
    k.imprint(Vector3(0,1.68,-.163),Vector2(2.49,0.345),Kit.Print.PRODUCE+layout)

# Two separate glazed cases or a continuous pair beside the scale.
# Each pan sits on its own washable shelf. The chop tray is built into
# the good, while the poultry and sausages use inset steel trays here.
func _cold_case(f,k,x: float,variant: int) -> void:
    var trim := "327071" if variant < 3 else "7e3735"
    f.box(Vector3(x,.253,.29),Vector3(1.083,.494,1.108),STEEL,"metal")
    f.box(Vector3(x,.364,.854),Vector3(1.078,.205,.023),trim,"metal")
    k.imprint(Vector3(x,.366,.869),Vector2(1.014,0.181),Kit.Print.CHICKEN if variant < 3 else Kit.Print.CHOPS)
    for j in 14:
        k.box(Vector3(x+(j-6.5)*.059,.141,.856),Vector3(.026,.117,.024),INK,"rubber")
    f.box(Vector3(x,.527,.299),Vector3(1.104,.054,1.165),trim,"metal")
    f.box(Vector3(x,1.378,.299),Vector3(1.104,.104,1.165),STEEL,"metal")
    f.box(Vector3(x,.94,-.21),Vector3(1.077,.772,.051),STEEL,"metal")
    for s in [-1,1]:
        for z in [-.164,.85]:
            f.box(Vector3(x+s*.532,.94,z),Vector3(.041,.772,.051),trim,"metal")
    for row in 3:
        var y := .577+row*.254
        var edge := .817-row*.072
        f.box(Vector3(x,y-.0115,(edge-.18)*.5),Vector3(1.025,.023,edge+.18),STEEL,"metal")
        for side in [-1,1]:
            f.box(Vector3(x+side*.518,y-.017,.344),Vector3(.023,.039,1.012),trim,"metal")
        k.box(Vector3(x,y-.013,edge+.005),Vector3(1.005,.026,.009),trim,"metal")
        k.box(Vector3(x,y+.216,edge-.109),Vector3(.966,.032,.042),LIGHTS.butcher,"light")
        for j in 2:
            var p := Vector3(x+(j-.5)*.494,y,edge-.351)
            if variant >= 3 and row != variant%3:
                stock.put(k,"cuts",p+Vector3.UP*.025,0,row+j,1.1)
            else:
                _tray(f,k,p,variant>=3)
            stock.price(k,p+Vector3(.106,0,.319),row*2+j+variant)
    f.box(Vector3(x,1.923,-.295),Vector3(1.091,.965,.106),"958f86","plaster")
    for i in 6:
        for j in 5:
            k.box(Vector3(x+(i-2.5)*.181,1.537+j*.19,-.234),Vector3(.177,.186,.016),
                trim if j == 3 else "e4ece2","tile")

func _tray(f,k,p: Vector3,links: bool) -> void:
    f.box(p+Vector3.UP*.008,Vector3(.473,.016,.558),"95a4a6","metal")
    for s in [-1,1]:
        f.box(p+Vector3(.233*s,.027,0),Vector3(.009,.026,.558),STEEL,"metal")
        f.box(p+Vector3(0,.027,s*.275),Vector3(.465,.026,.009),STEEL,"metal")
    if links:
        for i in 3:
            k.thing("sausages",p+Vector3((i-1)*.15,.03,-.206),Vector3(-PI/2,0,0),0,"ffffff",1.,.9)
    else:
        for i in 2:
            stock.put(k,"chicken",p+Vector3((i-.5)*.219,.014,.028),0,i,.99)

func _weigh(f,k,x: float,layout: int) -> void:
    var edge := .514 if layout < 2 else .606
    var mid := (edge-.209)*.5
    f.box(Vector3(x,.434,mid),Vector3(1.061,.856,edge+.16),INK,"metal")
    f.box(Vector3(x,.892,mid),Vector3(1.097,.06,edge+.209),STEEL,"metal")
    for i in 3:
        var p := Vector3(x,.185+.259*i,edge-.018)
        k.box(p,Vector3(1.022,.242,.014),"859598","metal")
        k.box(p+Vector3(0,.061,.029),Vector3(.302,.03,.05),STEEL,"metal")
    stock.put(k,"scale",Vector3(x-.279,.922,.171),0,layout,1.24)
    # A roll of wrapping paper with a straight tear bar and a taped parcel.
    var roll := Vector3(x+.26,1.118,-.056)
    for s in [-1,1]:
        var end := roll+Vector3(s*.201,0,0)
        f.rod(end,end-Vector3.UP*.196,.026,INK,"metal")
    f.rod(roll-Vector3.RIGHT*.231,roll+Vector3.RIGHT*.231,.033,STEEL,"metal")
    for s in [-1,1]:
        var hinge := roll+Vector3(s*.213,0,0)
        k.rod(hinge,hinge+Vector3(0,-.125,.124),.017,STEEL,"metal")
    k.tube(roll,Vector3(.171,.373,.171),"efeade","paper",Vector3(0,0,PI/2))
    k.box(roll+Vector3(0,-.053,.106),Vector3(.367,.16,.006),"fff8dc","paper",Vector3(-.31,0,0))
    k.box(roll+Vector3(0,-.125,.124),Vector3(.452,.016,.017),STEEL,"metal")
    if layout == 2:
        f.box(Vector3(x+.261,.994,.397),Vector3(.456,.144,.372),"557a78","metal")
        k.box(Vector3(x+.261,1.116,.397),Vector3(.349,.1,.247),"e2d3b9","paper")
        k.box(Vector3(x+.261,1.117,.397),Vector3(.054,.102,.25),"925238","paper")
    else:
        for j in 3:
            stock.put(k,"poly_bag",Vector3(x+.106+.155*j,.922,.331),0,j+layout)
    f.box(Vector3(x,1.782,-.234),Vector3(1.056,.317,.226),"26494b","paint")
    k.imprint(Vector3(x,1.786,-.117),Vector2(0.984,0.28),Kit.Print.WRAP+layout)
    k.box(Vector3(x,1.599,-.153),Vector3(.958,.049,.063),LIGHTS.butcher,"light")
