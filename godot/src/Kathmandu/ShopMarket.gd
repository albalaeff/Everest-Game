extends RefCounted
## Working bays viewed across the public aisle. Feet and goods share the same supports.
const Stock := preload("res://src/Kathmandu/ShopStock.gd")
const OAK := "935d3f"
const DARK := "493129"
const STEEL := "b6c4c6"
const CLOTH := Stock.CLOTH
var stock := Stock.new()

func build(k, trade: String, layout: int) -> void:
    match trade:
        "textile", "craft":
            _cloth(k,trade,layout)
        "produce", "books":
            _steps(k,trade,layout)
        "mithai", "butcher":
            _case(k,trade,layout)

func _cloth(k, trade: String, layout: int) -> void:
    # Rolled stock can be compared on the low padded platform. Hang woven
    # runners as merchandise. No sacred image is treated as a sample.
    var sign_x := .93 if layout == 1 else -.93
    var crafts := trade == "craft"
    k.box(Vector3(0,.084,.28),Vector3(3.41,.156,1.04),DARK,"wood")
    k.box(Vector3(0,.171,.28),Vector3(3.46,.036,1.07),OAK,"wood")
    var cloth_y := .189
    if not crafts:
        k.box(Vector3(0,.243,.28),Vector3(3.32,.108,1.02),"c3a778","fabric")
        for stripe in [-.8,-.72,.72,.8]:
            k.box(Vector3(stripe,.299,.28),Vector3(.026,.005,1.02),"913d33","fabric")
        cloth_y = .297
        for direction in [-1,1]:
            k.tube(Vector3(1.48*direction,.412,.234),Vector3(.23,.77,.23),CLOTH[layout],"fabric",Vector3(PI/2,0,0))
    k.rod(Vector3(-1.68,2.38,-.025),Vector3(1.68,2.38,-.025),.044,"c69857","brass")
    for x in [-1.62,1.62]:
        k.rod(Vector3(x,2.38,-.247),Vector3(x,2.38,-.025),.04,DARK,"wood")
    var count := 3 if crafts else 6
    var spacing := 3.06/count
    for i in count:
        var x := (i-(count-1)*.5)*spacing
        var h := 1.12+.135*((i+layout)%4)
        var shade: String = CLOTH[(layout+2*i)%7]
        k.box(Vector3(x,2.39-h*.5,-.025),Vector3(spacing-.04,h,.045),shade,"fabric")
        for dy in [.055,.172,h-.10]:
            k.box(Vector3(x,2.39-h+dy,0),Vector3(spacing-.041,.036,.008),"e0b15f","fabric")
        for j in 9:
            k.rod(Vector3(x+(j-4)*spacing*.1,2.39-h,.004),Vector3(x+(j-4)*spacing*.1,2.31-h,.004),.012,shade,"fabric")
        if crafts:
            for j in 3:
                var size := .48-.121*j
                k.box(Vector3(x,2.45-h*.5,.008+.01*j),Vector3(size,size,.009),["c29c58","315856","9e3231"][j],"fabric",Vector3(0,0,PI/4))
    if crafts:
        for i in 5:
            var h := .16+.097*((i+layout)%3)
            var p := Vector3((i-2)*.628,cloth_y,.386)
            k.tube(p+Vector3.UP*h*.5,Vector3(.57,h,.57),DARK,"wood")
            k.tube(p+Vector3.UP*(h-.012),Vector3(.581,.019,.581),"c89c55","brass")
            stock.shelf(k,trade,p+Vector3.UP*h,i)
    else:
        for i in 3:
            stock.shelf(k,trade,Vector3(sign_x*(1.-.6*i),cloth_y,.36),layout+i)
        k.box(Vector3(-sign_x,cloth_y+.009,.27),Vector3(.59,.018,.95),CLOTH[layout+2],"fabric")

func _steps(k, trade: String, layout: int) -> void:
    var books := trade == "books"
    var heading := "BOOKS     /     FIELD GUIDES" if books else "TODAY’S MARKET"
    var high := 2.01 if books else 1.59
    for x in [-1.57,1.57]:
        k.box(Vector3(x,high*.5,-.172),Vector3(.068,high,.085),DARK,"wood")
    k.box(Vector3(0,high,-.124),Vector3(3.34,.31,.06),"385c54" if not books else "803532","wood")
    k.label(Vector3(0,high,-.087),heading,.099,"f6e8c1")
    for row in 3:
        var y := (.44 if books else .34)+row*(.41 if books else .27)
        var z := .872-.43*row
        var w := 2.72 if row == layout else 3.34
        var offset := .288 if row == layout and layout == 1 else -.288 if row == layout else 0.
        k.box(Vector3(offset,y*.5,z),Vector3(w,y,.427),OAK if not books else DARK,"wood")
        k.box(Vector3(offset,y-.014,z),Vector3(w+.052,.028,.429),"bf8e57","wood")
        var count := 5 if row == layout else 6
        for j in count:
            var p := Vector3(offset+(j-(count-1)*.5)*.54,y,z)
            if (j+layout)%5 == 0 and row == 1:
                continue
            stock.shelf(k,trade,p,layout+row*2+j)
            if books and (j+row+layout)%2:
                k.box(p+Vector3(0,.116,.163),Vector3(.184,.232,.043),CLOTH[j],"paper")
                k.box(p+Vector3(0,.177,.186),Vector3(.153,.041,.004),"e2dbc8","paper")
            if j%2 == row%2:
                k.box(p+Vector3(0,-.05,.222),Vector3(.126,.061,.012),"f5dca8","paper")
    if not books:
        for j in 13:
            var x := (j-6)*.261
            var c := "d9ad50" if j%2 else "8a3830"
            k.box(Vector3(x,2.06,.27),Vector3(.26,.021,1.03),c,"fabric",Vector3(.2,0,0))
            k.box(Vector3(x,1.881,.773),Vector3(.26,.167,.019),c,"fabric")
        for x in [-1.59,1.59]:
            k.rod(Vector3(x,2.14,-.24),Vector3(x,1.95,.77),.036,DARK,"metal")
            k.rod(Vector3(x,1.95,.77),Vector3(x,2.53,-.24),.023,DARK,"metal")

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
            stock.shelf(k,trade,Vector3(center+(i-2)*.567,up,.406),i+row+layout)
    k.box(Vector3(center,height,.23),Vector3(2.962,.063,.952),STEEL,"metal")
    for corner in [-1,1]:
        for edge in [-.18,.672]:
            k.box(Vector3(center+corner*1.448,(height+.59)*.5,edge),Vector3(.04,height-.59,.039),trim,"metal")
    k.box(Vector3(center,height-.052,.492),Vector3(2.74,.026,.067),"ffebbe" if sweet else "cfe4ed","light")
    k.box(Vector3(center,1.956,-.192),Vector3(2.66,.47,.057),trim,"metal")
    k.label(Vector3(center,1.96,-.153),"LADDU     •     BARFI     •     PEDA" if sweet else "ORDER      /      WEIGH      /      WRAP",.099,"fff4d2")
