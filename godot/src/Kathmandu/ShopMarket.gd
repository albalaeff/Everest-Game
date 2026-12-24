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
            for j in 5:
                stock.put(k,"bolt_roll",Vector3(1.47*direction+(j%2)*.12-.06,cloth_y+(j/2)*.105,.3+(.02 if j==4 else 0.)),90,layout+j)
    k.rod(Vector3(-1.68,2.38,-.025),Vector3(1.68,2.38,-.025),.044,"c69857","brass")
    for x in [-1.62,1.62]:
        k.rod(Vector3(x,2.38,-.247),Vector3(x,2.38,-.025),.04,DARK,"wood")
    if crafts:
        # Festival masks between woven runners.
        stock.rail(k,"shawl_hang",Vector3(0,2.37,-.02),2.95,4,0,layout)
        for i in 3:
            for row in 2:
                var x := (i-1)*.984
                k.rod(Vector3(x,2.36-row*.37,-.03),Vector3(x,2.2-row*.37,-.01),.003,DARK,"fabric")
                stock.put(k,Stock.MASKS[(i*2+row+layout)%4],Vector3(x,2.2-row*.37,-.03),0,0,1.35)
    else:
        stock.rail(k,"shawl_hang",Vector3(0,2.37,.0),2.95,11,28,layout)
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
        # Shawls opened for a customer, one over another.
        for j in 4:
            stock.put(k,"shawl_fold",Vector3(-sign_x*(.9-.13*j),cloth_y+.002+j*.006,.42-.05*(j%2)),24*j-30,layout+j,1.15)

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
            if j%2 == row%2:
                stock.price(k,p+Vector3(.19,0,.192),j+row*3,-6)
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
