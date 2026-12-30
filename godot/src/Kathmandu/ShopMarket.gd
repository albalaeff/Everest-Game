extends RefCounted
## Working bays viewed across the public aisle. Feet and goods share the same supports.
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const OAK := "935d3f"
const DARK := "493129"
const STEEL := "b6c4c6"
const BRASS := "cc9f52"
const INK := "273537"
const TILE := .006
# Reposition the existing local light towards the working side. No additional lights.
const LIGHTS := {"books":"fff3d6", "craft":"ffcb8b", "produce":"e8f7ff"}
const CABINETS := [-1.75,-.56,.56,1.75]
const CRATES := [-1.75,-1.108,-.554,0.,.554,1.108,1.75]
const JOINTS := {"books":CABINETS,"craft":CABINETS,"produce":CRATES}
var stock := Stock.new()

func build(k, trade: String, layout: int) -> void:
    match trade:
        "textile":
            _cloth(k,layout)
        "mithai", "butcher":
            _case(k,trade,layout)

func furnish(frame, k, trade: String, layout: int) -> void:
    match trade:
        "books":
            _bookshop(frame,k,layout)
        "produce":
            _greens(frame,k,layout)
        "craft":
            _gallery(frame,k,layout)

func _cloth(k, layout: int) -> void:
    var sign_x := .93 if layout == 1 else -.93
    k.box(Vector3(0,.084,.28),Vector3(3.41,.156,1.04),DARK,"wood")
    k.box(Vector3(0,.171,.28),Vector3(3.46,.036,1.07),OAK,"wood")
    k.box(Vector3(0,.243,.28),Vector3(3.32,.108,1.02),"c3a778","fabric")
    for stripe in [-.8,-.72,.72,.8]:
        k.box(Vector3(stripe,.299,.28),Vector3(.026,.005,1.02),"913d33","fabric")
    var cloth_y := .297
    for direction in [-1,1]:
        for j in 5:
            stock.put(k,"bolt_roll",Vector3(1.47*direction+(j%2)*.12-.06,cloth_y+(j/2)*.105,.3+(.02 if j==4 else 0.)),90,layout+j)
    k.rod(Vector3(-1.68,2.38,-.025),Vector3(1.68,2.38,-.025),.044,"c69857","brass")
    for x in [-1.62,1.62]:
        k.rod(Vector3(x,2.38,-.247),Vector3(x,2.38,-.025),.04,DARK,"wood")
    stock.rail(k,"shawl_hang",Vector3(0,2.37,.0),2.95,11,28,layout)
    for i in 3:
        stock.shelf(k,"textile",Vector3(sign_x*(1.-.6*i),cloth_y,.36),layout+i)
    for j in 4:
        stock.put(k,"shawl_fold",Vector3(-sign_x*(.9-.13*j),cloth_y+.002+j*.006,.42-.05*(j%2)),24*j-30,layout+j,1.15)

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
        k.label(Vector3(x,2.32,.292),"TREK MAPS" if maps else "NEPAL" if bay == 0 else "FICTION",.078,"ffe2a1")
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
    k.label(Vector3(0,1.68,-.163),"ताजा तरकारी",.161,"fff1c2")

func _case(k, trade: String, layout: int) -> void:
    var sweet := trade == "mithai"
    var trim := "ad7644" if sweet else "427173"
    var levels := 3 if sweet else 2
    var height := .59+levels*.295
    var center := (layout-1)*.205
    k.box(Vector3(center,.292,.235),Vector3(2.93,.576,.912),STEEL,"metal")
    k.box(Vector3(center,.405,.702),Vector3(2.90,.232,.038),trim,"metal")
    k.label(Vector3(center,.406,.724),"FRESH MITHAI" if sweet else "CHILLED",.092,"faf0d7")
    for i in 12:
        k.box(Vector3(center-.541+i*.098,.153,.701),Vector3(.043,.112,.021),"2a3336","rubber")
    for row in levels:
        var up := .59+row*.295
        k.box(Vector3(center,up-.016,.232),Vector3(2.942,.032,.913),trim,"metal")
        for i in 5:
            var p := Vector3(center+(i-2)*.567,up,.36)
            if sweet:
                k.thing("tray_"+["laddu","jalebi","barfi","rasgulla","peda","samosa","barfi"][(i*2+row*3+layout)%7],p,Vector3.ZERO,0,"ffffff",1.,1.5)
            else:
                var what: String = ["cuts","chicken","cuts","sausages","cuts"][(i+row*2+layout)%5]
                if what == "sausages":
                    # Coils laid flat on a tray.
                    stock.put(k,"tray_steel",p)
                    for n in 3:
                        k.thing("sausages",p+Vector3(-.12+n*.12,.035,-.2),Vector3(-PI/2,0,0),0,"ffffff",1.,.8)
                elif what == "chicken":
                    stock.put(k,"tray_steel",p,0,0,1.05)
                    for n in 2:
                        stock.put(k,"chicken",p+Vector3(-.1+n*.2,.007,0),6-12*n,n,.88)
                else:
                    stock.put(k,"cuts",p,0,i)
            stock.price(k,p+Vector3(.16,0,.285),i+row*2,0)
    k.box(Vector3(center,height,.23),Vector3(2.962,.063,.952),STEEL,"metal")
    for corner in [-1,1]:
        for edge in [-.18,.672]:
            k.box(Vector3(center+corner*1.448,(height+.59)*.5,edge),Vector3(.04,height-.59,.039),trim,"metal")
    k.box(Vector3(center,height-.052,.492),Vector3(2.74,.026,.067),"ffebbe" if sweet else "cfe4ed","light")
    k.box(Vector3(center,1.956,-.192),Vector3(2.66,.47,.057),trim)
    k.label(Vector3(center,1.96,-.153),"LADDU     •     BARFI     •     PEDA" if sweet else "ORDER      /      WEIGH      /      WRAP",.099,"fff4d2")
