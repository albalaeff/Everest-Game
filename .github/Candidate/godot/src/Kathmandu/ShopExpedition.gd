extends RefCounted
## Side bays of the three expedition shops. The frame stays with the room
## shell. Tools, goods and small fittings share the stock visibility range.
## Local +Z points into the aisle, X runs along the wall.
const Kit := preload("res://src/Kathmandu/ShopKit.gd")
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const WALNUT := "573528"
const OAK := "a96741"
const STEEL := "aebaba"
const INK := "252931"
const IVORY := "f3e7c9"
const BLUE := "2c536b"
var stock := Stock.new()

func build(frame: Kit, detail: Kit, trade: String, layout: int) -> void:
    match trade:
        "trek":
            _fitting(frame,detail,layout)
        "oxygen":
            _returns(frame,detail,layout)
        "kirana":
            _grain(frame,detail,layout)

# The same ledge definition places the fascia and the stock at the finished height.
func _ledge(k: Kit, centre: Vector3, width: float, depth: float, colour: String, finish := "wood") -> void:
    k.box(centre-Vector3.UP*.023,Vector3(width,.046,depth),colour,finish)
    k.box(centre+Vector3(0,-.025,depth*.5+.005),Vector3(width,.012,.01),
        STEEL if finish == "metal" else "c99550","metal" if finish == "metal" else "brass")

func _fitting(k: Kit, d: Kit, layout: int) -> void:
    k.box(Vector3(0,1.17,-.27),Vector3(3.46,2.32,.055),WALNUT,"wood")
    for j in 26:
        k.box(Vector3((j-12.5)*.132,1.15,-.23),Vector3(.118,2.22,.025),
            "925034" if j%4 else "80462f","wood")
    # Four modules, two together for the seat, the rest for paired boots.
    var start: int = [1,0,2][layout]
    var seat := (start-1)*.84
    for j in 4:
        var x := (j-1.5)*.84
        if j == start or j == start+1:
            continue
        for edge in [-1,1]:
            k.box(Vector3(x+edge*.404,1.02,.025),Vector3(.031,2.025,.48),WALNUT,"wood")
        for row in 5:
            var p := Vector3(x,.155+row*.39,.03)
            _ledge(k,p,.780,.47,OAK)
            for pair in 2:
                if row == 2 and j == (start+2)%4 and pair == 1:
                    continue
                stock.put(d,"boots",p+Vector3((pair-.5)*.36,0,.01),4.-8.*pair,j+row+pair)
            d.box(p+Vector3(0,-.022,.244),Vector3(.095,.034,.007),IVORY,"paper")
            d.box(p+Vector3(0,-.022,.249),Vector3(.057,.008,.003),INK,"paint")
    _ledge(k,Vector3(0,2.055,.025),3.43,.49,WALNUT)
    k.box(Vector3(0,2.19,.23),Vector3(3.43,.27,.077),"953828","paint")
    k.imprint(Vector3(0,2.19,.273),Vector2(1.836,0.245),Kit.Print.FITTING+layout)
    # A pair off the shelf, a stitched cushion and a foot-length guide by the seat.
    for edge in [-1,1]:
        k.box(Vector3(seat+edge*.69,.194,.205),Vector3(.107,.375,.656),WALNUT,"wood")
    _ledge(k,Vector3(seat,.41,.205),1.61,.70,WALNUT)
    k.box(Vector3(seat,.451,.205),Vector3(1.56,.082,.65),"79322a","fabric")
    for j in 17:
        d.box(Vector3(seat+(j-8)*.087,.451,.532),Vector3(.054,.005,.004),"c7a47c","fabric")
    var guide := Vector3(seat-.47,.492,.22)
    d.box(guide+Vector3.UP*.011,Vector3(.227,.022,.51),"cca077","wood")
    d.box(guide+Vector3(0,.044,-.236),Vector3(.227,.046,.023),WALNUT,"wood")
    for j in 18:
        d.box(guide+Vector3(-.072,.023,-.16+j*.022),Vector3(.046 if j%4 else .076,.002,.004),INK)
    stock.put(d,"boots",Vector3(seat+.49,.492,.23),-11,layout+2)
    _ledge(k,Vector3(seat,1.27,.025),1.61,.494,OAK)
    for edge in [-1,1]:
        var brace := Vector3(seat+edge*.696,1.225,-.25)
        k.rod(brace-Vector3.UP*.21,brace+Vector3.BACK*.368,.032,WALNUT,"wood")
    for i in 3:
        stock.put(d,"backpack",Vector3(seat+(i-1)*.505,1.27,.021),6.-6.*i,i+layout)
    k.box(Vector3(seat,1.213,.18),Vector3(1.40,.022,.043),"ffd6a2","light")

func _returns(k: Kit, d: Kit, layout: int) -> void:
    # One lower service ledge interrupts the two steel return cages.
    for slot in 3:
        var x := (slot-1)*1.13
        k.box(Vector3(x,1.033,-.27),Vector3(1.121,2.05,.048),"8da5ac","metal")
        if slot == layout:
            _service(k,d,x)
            continue
        for side in [-1,1]:
            for z in [-.223,.258]:
                k.box(Vector3(x+side*.538,1.035,z),Vector3(.04,2.055,.04),BLUE,"metal")
            k.rod(Vector3(x+side*.538,.13,-.22),Vector3(x+side*.538,1.96,.25),.021,STEEL,"metal")
        for row in 2:
            var p := Vector3(x,.252+.818*row,.013)
            _ledge(k,p,1.038,.456,BLUE,"metal")
            k.box(p+Vector3.UP*.007,Vector3(1.02,.014,.433),INK,"rubber")
            for i in 6:
                var at := p+Vector3((i-2.5)*.164,.014,.066)
                # Leave a return space empty in each row.
                if i != (slot+row*2+layout)%6:
                    stock.put(d,"cylinder",at,4.*(i%3-1),slot+row+i/3)
                d.box(at+Vector3(0,-.038,.175),Vector3(.102,.037,.007),IVORY,"paper")
                for mark in 3:
                    d.box(at+Vector3(-.025+mark*.014,-.038,.180),
                        Vector3(.005,.019 if (mark+i)%2 else .012,.003),INK)
            for height in [.103,.35]:
                k.rod(p+Vector3(-.54,height,.231),p+Vector3(.54,height,.231),.022,STEEL,"metal")
                for i in 5:
                    d.rod(p+Vector3((i-2)*.164,height,-.262),p+Vector3((i-2)*.164,height,.231),.013,STEEL,"metal")
        k.box(Vector3(x,1.93,.277),Vector3(1.10,.22,.026),BLUE,"metal")
        k.imprint(Vector3(x,1.93,.293),Vector2(1.031,0.199),Kit.Print.RETURNS+slot)

func _service(k: Kit, d: Kit, x: float) -> void:
    k.box(Vector3(x,.437,.10),Vector3(1.058,.86,.62),BLUE,"metal")
    for row in 4:
        var p := Vector3(x,.18+row*.183,.423)
        k.box(p,Vector3(.979,.168,.026),"53798a","metal")
        d.box(p+Vector3(0,.017,.031),Vector3(.262,.028,.04),STEEL,"metal")
        d.box(p+Vector3(-.351,0,.016),Vector3(.128,.048,.005),IVORY,"paper")
    _ledge(k,Vector3(x,.906,.112),1.111,.718,STEEL,"metal")
    k.box(Vector3(x,.914,.112),Vector3(.995,.016,.615),INK,"rubber")
    stock.put(d,"case_hard",Vector3(x-.247,.922,.095),0,1)
    for i in 3:
        stock.put(d,"regulator",Vector3(x+.104+i*.148,.922,.191),-12.+i*9.)
    _ledge(k,Vector3(x,1.59,-.014),1.094,.466,BLUE,"metal")
    for i in 2:
        stock.put(d,"case_hard",Vector3(x-.245+i*.49,1.59,-.021),0,i)
    k.box(Vector3(x,1.525,.133),Vector3(.951,.038,.074),"cef1ff","light")
    d.box(Vector3(x-.253,1.308,-.239),Vector3(.246,.32,.014),IVORY,"paper")
    for j in 8:
        d.box(Vector3(x-.254,1.41-j*.026,-.228),Vector3(.192-.018*(j%3),.004,.004),BLUE)

func _grain(k: Kit, d: Kit, layout: int) -> void:
    # Higher at the wall. Set the scoops into the grain, clear of the folded rim.
    k.box(Vector3(0,1.20,-.284),Vector3(3.43,2.386,.04),"276253","wood")
    # The two neighbourhood rooms give up a pair of bins to a recessed
    # weighing desk. Keep all twelve bins at the full-size expedition shop.
    var weigh: int = [2,1,-1][layout]
    if weigh >= 0:
        var x := (weigh-1)*1.098
        k.box(Vector3(x,.405,.049),Vector3(1.06,.79,.571),WALNUT,"wood")
        _ledge(k,Vector3(x,.836,.058),1.09,.623,OAK)
        for j in 3:
            var front := Vector3(x,.156+j*.25,.343)
            k.box(front,Vector3(1.022,.227,.022),"805034","wood")
            d.box(front+Vector3(0,.027,.025),Vector3(.18,.022,.036),"c49658","brass")
        stock.put(d,"scale",Vector3(x-.196,.836,.066),0,layout)
        stock.put(d,"rice_bag",Vector3(x+.25,.836,.071),0,layout,.71)
    for row in 2:
        var z := .024+.563*row
        var high := .66-.384*row
        if weigh < 0:
            k.box(Vector3(0,(high-.04)*.5,z),Vector3(3.35,high-.055,.541),WALNUT,"wood")
            _ledge(k,Vector3(0,high,z),3.43,.562,OAK)
        else:
            for column in 3:
                if column != weigh:
                    var x := (column-1)*1.098
                    k.box(Vector3(x,(high-.04)*.5,z),Vector3(1.07,high-.055,.541),WALNUT,"wood")
                    _ledge(k,Vector3(x,high,z),1.096,.562,OAK)
        for i in 6:
            if i/2 == weigh:
                continue
            var p := Vector3((i-2.5)*.549,high,z)
            var kind := i+3*row+layout
            stock.put(d,"sack_jute",p,90.*(kind%4),kind)
            if (i+row+layout)%3 != 0:
                d.thing("scoop",p+Vector3(.036,Kit.bounds("sack_jute").end.y-.054,.021),
                    Vector3(.39,2.33+i*.26,0))
            d.box(p+Vector3(0,-.051,.287),Vector3(.137,.079,.009),IVORY,"paper")
            for mark in 3:
                d.box(p+Vector3(-.013,-.032-mark*.018,.293),Vector3(.072-.013*((mark+i)%3),.006,.003),"553525")
    for j in 17:
        if weigh >= 0 and absf((j-8)*.193-(weigh-1)*1.098) < .59:
            continue
        k.box(Vector3((j-8)*.193,.115,.859),Vector3(.166,.201,.016),"95593c","wood")
    for edge in [-1,1]:
        k.box(Vector3(edge*1.703,1.128,-.068),Vector3(.042,2.24,.392),WALNUT,"wood")
    _ledge(k,Vector3(0,1.355,-.042),3.36,.446,OAK)
    # Keep the centre open under the Nepali fascia. Hang packets on either side.
    for j in 18:
        stock.put(d,"jar_big",Vector3((j-8.5)*.178,1.355,-.047),j*13,(j/3)+layout)
    k.box(Vector3(0,2.17,-.115),Vector3(1.461,.258,.30),"155443","wood")
    k.imprint(Vector3(0,2.17,.039),Vector2(1.365,0.218),Kit.Print.RICE)
    for edge in [-1,1]:
        var x: float = edge*1.224
        k.rod(Vector3(x-.423,2.32,.078),Vector3(x+.423,2.32,.078),.021,"d6a25c","brass")
        for end in [-1,1]:
            var post: float = x+end*.407
            k.rod(Vector3(post,2.32,-.266),Vector3(post,2.32,.078),.021,STEEL,"metal")
        for j in 9:
            stock.put(d,"sachets",Vector3(x+(j-4)*.088,2.32,.078),0,j/2+layout)

# The space to the right of the order sheet varies with the shop house.
# Keep both the electrical box and the seller's working position clear.
static func reserve_width(trade: String, half: float) -> float:
    var width := minf(1.72,half-2.73)
    return width if width >= .64 and trade in ["trek","oxygen","kirana"] else 0.

static func reserve_centre(width: float) -> Vector3:
    return Vector3(2.08+width*.5,1.54,-7.504)

func reserve(k: Kit, trade: String, layout: int, width: float) -> void:
    var p := reserve_centre(width)
    var inside := width-.088
    var colour := BLUE if trade=="oxygen" else WALNUT
    var finish := "metal" if trade=="oxygen" else "wood"
    k.box(p+Vector3(0,0,-.251),Vector3(width,.984,.064),colour,finish)
    for side in [-1,1]:
        k.box(p+Vector3((width-.044)*.5*side,0,0),Vector3(.044,.984,.478),colour,finish)
    var levels := [1.10,2.032]
    var line := ["backpack"]
    if trade == "kirana":
        levels = [1.10,1.417,1.705,2.032]
        line = ["jar_big","jar_label","jar_label"]
    elif trade == "oxygen":
        levels = [1.10,1.755,2.032]
        line = ["cylinder","regulator"]
        for y in [1.22,1.468]:
            k.box(Vector3(p.x,y,-7.365),Vector3(inside,.039,.022),STEEL,"metal")
    for row in levels.size():
        var top := Vector3(p.x,levels[row],p.z)
        k.box(top+Vector3(0,-.024,.01),Vector3(inside,.048,.459),colour,finish)
        k.box(top+Vector3(0,-.023,.24),Vector3(inside-.018,.013,.005),"dca85a","brass")
        if row == line.size():
            break
        var good: String = line[row]
        var size := 1.18 if good=="jar_label" else (1.09 if good=="jar_big" else 1.)
        var bounds := Kit.bounds(good)
        var pitch := maxf(bounds.size.x*size+.025,.158)
        var count := floori(inside/pitch)
        var centre := bounds.get_center()
        var foot := Vector3(centre.x,bounds.position.y,centre.z)
        for i in count:
            var x := inside*((i+.5)/count-.5)
            stock.put(k,good,top+Vector3(x,0,0)-foot*size,0,i+row*3+layout,size)
