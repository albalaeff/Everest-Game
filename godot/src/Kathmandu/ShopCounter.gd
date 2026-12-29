extends RefCounted
## Expedition counters. Local origin is on the floor below the till line.
## All three keep the 4.94 x .94 m footprint, 1.02 m top and clear staff side.
const Kit := preload("res://src/Kathmandu/ShopKit.gd")
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const OAK := "915131"
const WALNUT := "50342b"
const BRASS := "d1a05b"
const STEEL := "b2c4c6"
const NAVY := "25465d"
const JADE := "246053"
var stock := Stock.new()

func build(k: Kit, d: Kit, trade: String) -> void:
    var oxygen := trade == "oxygen"
    var top := STEEL if oxygen else ("693c2b" if trade == "trek" else "b57948")
    var body := NAVY if oxygen else WALNUT
    var finish := "metal" if oxygen else "wood"
    k.box(Vector3(0,.068,0),Vector3(4.76,.122,.79),"322d2a","rubber")
    k.box(Vector3(0,.532,-.223),Vector3(4.88,.83,.446),body,finish)
    k.box(Vector3(0,.983,0),Vector3(4.94,.074,.94),top,finish)
    k.box(Vector3(0,.527,.224),Vector3(2.04,.843,.448),body,finish)
    for side in [-1,1]:
        k.box(Vector3(side*2.416,.53,.226),Vector3(.069,.84,.454),body,finish)
    match trade:
        "trek":
            _gear(k,d)
        "oxygen":
            _parts(k,d)
        "kirana":
            _spices(k,d)

# A slatted timber face with bright end rails. Each side holds two kit shelves.
func _gear(k: Kit, d: Kit) -> void:
    for i in 15:
        k.box(Vector3((i-7)*.133,.524,.46),Vector3(.124,.825,.036),
            OAK if i%3 else "73472e","wood")
    for side in [-1,1]:
        var x: float = side*1.70
        for post in [1.025,2.41]:
            k.box(Vector3(side*post,.535,.454),Vector3(.063,.833,.047),"94362e","metal")
        for row in 2:
            var h := .208+row*.382
            k.box(Vector3(x,h-.027,.215),Vector3(1.364,.054,.43),OAK,"wood")
            k.box(Vector3(x,h-.021,.437),Vector3(1.36,.023,.014),BRASS,"brass")
            stock.fill(d,"helmet" if row else "headlamp",Vector3(x,h,.218),Vector2(1.236,.372),
                {"deep":1,"i":row+1+side,"gap":.035,"loose_turn":0.,"lack":0.})
        k.box(Vector3(x,.936,.339),Vector3(1.283,.023,.058),"ffdda8","light")
    k.box(Vector3(0,.273,.483),Vector3(1.926,.021,.011),BRASS,"brass")

# Two recessed equipment bays above a run of vented lockers, with a rubber toe rail.
func _parts(k: Kit, d: Kit) -> void:
    k.box(Vector3(0,.713,.462),Vector3(2.02,.452,.032),"e0e3dd","metal")
    k.box(Vector3(0,.164,.454),Vector3(4.891,.102,.042),"192f3a","rubber")
    for i in 6:
        var x := (i-2.5)*.806
        k.box(Vector3(x,.345,.231),Vector3(.788,.27,.458),"42677b","metal")
        for j in 4:
            d.box(Vector3(x-.185,.287+j*.039,.464),Vector3(.265,.014,.009),"192f3a","metal")
        d.box(Vector3(x+.206,.376,.465),Vector3(.134,.081,.018),STEEL,"metal")
        d.box(Vector3(x+.206,.386,.476),Vector3(.095,.03,.008),NAVY,"rubber")
    for side in [-1,1]:
        var x: float = side*1.70
        k.box(Vector3(x,.495,.226),Vector3(1.366,.048,.452),STEEL,"metal")
        k.box(Vector3(x,.525,.223),Vector3(1.35,.012,.433),NAVY,"rubber")
        for j in 2:
            stock.put(d,"case_hard",Vector3(x+(j-.5)*.58,.531,.217),0,j+1+side)
        k.box(Vector3(x,.933,.36),Vector3(1.30,.027,.058),"d9f3ff","light")

# A painted bank of small drawers with brass pulls and two ranks of pickle jars.
func _spices(k: Kit, d: Kit) -> void:
    k.box(Vector3(0,.703,.461),Vector3(2.026,.484,.033),JADE,"wood")
    for i in 12:
        var x := (i-5.5)*.401
        k.box(Vector3(x,.265,.225),Vector3(.39,.292,.45),
            "377665" if i%3 else JADE,"wood")
        d.box(Vector3(x,.317,.456),Vector3(.127,.063,.013),BRASS,"brass")
        d.box(Vector3(x,.317,.464),Vector3(.107,.046,.005),"ead5aa","paper")
        d.rod(Vector3(x,.214,.449),Vector3(x,.214,.485),.026,BRASS,"brass")
        d.oval(Vector3(x,.214,.484),Vector3(.052,.052,.029),BRASS,"brass")
    k.box(Vector3(0,.438,.45),Vector3(2.045,.05,.036),OAK,"wood")
    for side in [-1,1]:
        var x: float = side*1.70
        for row in 2:
            var h := .453+row*.269
            k.box(Vector3(x,h-.021,.214),Vector3(1.37,.042,.428),OAK,"wood")
            stock.fill(d,"jar_label" if row else "jar_big",Vector3(x,h,.232),Vector2(1.244,.32),
                {"each":2,"i":4+side+row,"deep":1,"gap":.018,"loose_turn":0.,"lack":0.})
            k.rod(Vector3(x-.69,h+.043,.437),Vector3(x+.69,h+.043,.437),.019,BRASS,"brass")
