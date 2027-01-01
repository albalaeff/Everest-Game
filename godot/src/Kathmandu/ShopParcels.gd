extends RefCounted
## Labeled stock for the end of the counter and the spare bays of the facing wall.
## Numbers are front/back pairs in tools/goods/labels.py. All dimensions in metres.
const EDITIONS := {
    "trek":[0], "oxygen":[1], "kirana":[2,22], "craft":[3], "momo":[5], "tea":[6,23],
    "textile":[8], "pharmacy":[9], "mobile":[10], "barber":[11], "tailor":[12],
    "butcher":[13], "produce":[14], "mithai":[15], "books":[16,18], "pottery":[17],
    "lokta":[18,16], "khaja":[19], "leaf":[4,7,23], "utensils":[20], "cafe":[21]
}
const FOIL := [2,5,6,13,14,19,21,22,23]
const EDGE := "cc9d52"
const WALNUT := "5f3829"
const IVORY := "f1deae"

static func _pack(k, trade: String, index: int, p: Vector3, turn: float, size: float) -> void:
    var editions: Array = EDITIONS[trade]
    var ink: int = editions[index % editions.size()]
    var model := "gusset_pouch" if ink in FOIL else "folded_carton"
    k.thing(model,p,Vector3(0,turn,0),ink,IVORY,1.,size)

# Edge-bound two-level shop display. Each row sits on its own solid step.
# The hand-off tray moves in x [-.169,.421]. Never place goods in its path.
static func counter(k, trade: String, layout: int, half: float) -> void:
    var count := clampi(floori((half-.765)/.181),1,6)
    var w := count*.181
    var p := Vector3(-half+.045+w*.5,1.02,-5.525)
    var rise := .114 if layout != 1 else .143
    k.box(p+Vector3(0,.012,0),Vector3(w,.024,.36),WALNUT,"wood")
    k.box(p+Vector3(0,.024+rise*.5,-.081),Vector3(w-.008,rise,.178),WALNUT,"wood")
    k.box(p+Vector3(0,.017,.181),Vector3(w-.014,.004,.003),EDGE,"brass")
    k.box(p+Vector3(0,rise+.013,.009),Vector3(w-.015,.006,.003),EDGE,"brass")
    for side in [-1,1]:
        var x: float = side*(w*.5-.005)
        k.box(p+Vector3(x,.036,.094),Vector3(.01,.024,.17),EDGE,"brass")
        k.box(p+Vector3(x,rise+.035,-.081),Vector3(.01,.022,.175),EDGE,"brass")
    for i in count:
        var x := .181*(i-(count-1)*.5)
        _pack(k,trade,layout+i,p+Vector3(x,.024+rise,-.075),0.,1.08)
        if i%4 != 3:
            _pack(k,trade,layout+i+1,p+Vector3(x,.024,.093),.095*sin(i+layout+.7),.96)

# Three standing boxes or foil pouches on a wooden shelf, with a lip and
# a decorative inset. Leave the price channel and the neighbouring slot clear.
static func shelf(k, trade: String, p: Vector3, slot: int) -> void:
    var depth := .12 if slot%2 else .077
    k.box(p+Vector3(0,depth*.5,.012),Vector3(.503,depth,.253),WALNUT,"wood")
    k.box(p+Vector3(0,depth-.016,.14),Vector3(.486,.021,.006),IVORY,"paper")
    for i in 3:
        var x := (i-1)*.16
        k.box(p+Vector3(x,depth-.016,.144),Vector3(.106,.005,.003),EDGE,"brass")
        _pack(k,trade,slot+i,p+Vector3(x,depth,.041),.04*(1-i),1.03)
