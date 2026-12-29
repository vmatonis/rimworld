// Optional macOS-only source for the original vector artwork. Release PNGs are checked in.
import AppKit

func color(_ rgb: Int, _ alpha: CGFloat = 1) -> NSColor {
    NSColor(srgbRed: CGFloat(rgb >> 16)/255, green: CGFloat((rgb >> 8) & 255)/255,
            blue: CGFloat(rgb & 255)/255, alpha: alpha)
}
let teal = color(0x7ce2cf), paper = color(0xf0f5f5), orange = color(0xffb478), dark = color(0x101a25)
func render(_ w: Int, _ h: Int, _ name: String, _ draw: () -> Void) throws {
    let image = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: w, pixelsHigh: h, bitsPerSample: 8,
        samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: image)!
    draw()
    NSGraphicsContext.restoreGraphicsState()
    try image.representation(using: .png, properties: [:])!.write(to: URL(fileURLWithPath: name))
}
func line(_ pts: [(CGFloat,CGFloat)], _ ink: NSColor, _ thickness: CGFloat) {
    let p = NSBezierPath()
    p.move(to: NSPoint(x: pts[0].0, y: pts[0].1))
    for (x,y) in pts.dropFirst() { p.line(to: NSPoint(x: x, y: y)) }
    ink.setStroke()
    p.lineWidth = thickness
    p.lineCapStyle = .round
    p.lineJoinStyle = .round
    p.stroke()
}
func ring(_ x: CGFloat, _ y: CGFloat, _ r: CGFloat, _ ink: NSColor, _ width: CGFloat = 1) {
    let p = NSBezierPath(ovalIn: NSRect(x:x-r, y:y-r, width:2*r, height:2*r))
    ink.setStroke()
    p.lineWidth = width
    p.stroke()
}
func dot(_ x: CGFloat, _ y: CGFloat, _ r: CGFloat, _ ink: NSColor) {
    ink.setFill()
    NSBezierPath(ovalIn: NSRect(x:x-r, y:y-r, width:2*r, height:2*r)).fill()
}
@discardableResult func label(_ s: String, _ x: CGFloat, _ y: CGFloat, _ size: CGFloat, _ ink: NSColor, _ mono: Bool = false, _ kern: CGFloat = 0) -> CGFloat {
    let font = mono ? NSFont.monospacedSystemFont(ofSize: size, weight:.semibold) :
        NSFont.systemFont(ofSize: size, weight: size > 50 ? .bold : .medium)
    let a: [NSAttributedString.Key: Any] = [.font:font,.foregroundColor:ink,.kern:kern]
    s.draw(at: NSPoint(x:x, y:y), withAttributes:a)
    return s.size(withAttributes:a).width
}
func symbol(_ x: CGFloat, _ y: CGFloat, _ s: CGFloat) {
    NSGraphicsContext.saveGraphicsState()
    let c = NSGraphicsContext.current!.cgContext
    c.translateBy(x:x,y:y)
    c.scaleBy(x:s,y:s)
    line([(81,-81),(147,-147)], paper, 35)
    dot(0, 0, 116, dark)
    ring(0,0,111,teal,23)
    line([(-51,40),(-10,0),(-51,-40)],paper,19)
    line([(14,-40),(55,-40)],orange,18)
    NSGraphicsContext.restoreGraphicsState()
}
try render(128,128,"Textures/RimPalette/Mark.png") { symbol(55,73,0.42) }
try render(1280,720,"About/Preview.png") {
    let rect = NSRect(x:0,y:0,width:1280,height:720)
    NSGradient(starting: color(0x101a25), ending: color(0x19373f))!.draw(in: rect, angle: 14)
    var seed: UInt32 = 53173
    func rand() -> CGFloat {
        seed = seed &* 1664525 &+ 1013904223
        return CGFloat(seed)/4294967296
    }
    for _ in 0..<450 {
        let x = rand()*1280, y = rand()*720
        if x > 720 || y < 190 || y > 510 { dot(x,y,rand()*1.4,color(0xe0ffff,0.12+rand()*0.48)) }
    }
    let x: CGFloat = 964, y: CGFloat = 388
    for r: CGFloat in [194, 218, 303, 402] { ring(x,y,r,color(0x8cdbd6,0.19)) }
    for n in 0..<96 {
        let a = CGFloat(n) * .pi/48, r: CGFloat = n % 8 == 0 ? 204 : 211
        line([(x+cos(a)*r,y+sin(a)*r),(x+cos(a)*218,y+sin(a)*218)],color(0x94ebdc,0.45),1)
    }
    for (a,r) in [(2.15,303.0), (0.58,218.0), (4.55,194.0), (5.94,303.0)] {
        dot(x+cos(a)*r,y+sin(a)*r,6,orange)
    }
    // Layered mountain silhouettes under an orbital reticle.
    for i in 0..<4 {
        let p = NSBezierPath()
        p.move(to: .zero)
        for x in stride(from:0, through:1296, by:16) {
            let h = 104 - CGFloat(i*24) + 34*sin(CGFloat(x)/104 + CGFloat(i)) + rand()*16
            p.line(to:NSPoint(x:CGFloat(x),y:h))
        }
        p.line(to:NSPoint(x:1280,y:0))
        p.close()
        color([0x245057,0x193b46,0x142b36,0x0c1923][i]).setFill()
        p.fill()
    }
    symbol(x,y,1.14)
    line([(86,494),(132,494)], orange, 4)
    label("RIMWORLD  /  1.7", 151,481,21,orange,true,3)
    let w = label("Rim",80,330,108,paper,false,-4)
    label("Palette",80+w,330,108,teal,false,-4)
    label("Search your colony. Run commands.",86,278,32,paper)
    var pos: CGFloat = 87
    for word in ["⌘ / Ctrl","Shift","P"] {
        let width: CGFloat = word == "P" ? 48 : word == "Shift" ? 91 : 122
        let p = NSBezierPath(roundedRect:NSRect(x:pos,y:190,width:width,height:46), xRadius:7,yRadius:7)
        color(0x8cdbd6,0.16).setFill()
        p.fill()
        color(0x8cdbd6,0.5).setStroke()
        p.stroke()
        label(word,pos+14,200,21,teal,true)
        pos += width+12
    }
}
