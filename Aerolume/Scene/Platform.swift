import SceneKit
import CoreGraphics
import CoreText
#if os(iOS)
import UIKit
typealias PColor = UIColor
typealias PBezierPath = UIBezierPath
#else
import AppKit
typealias PColor = NSColor
typealias PBezierPath = NSBezierPath
#endif

extension PColor {
    convenience init(hex: UInt32, alpha: CGFloat = 1) {
        self.init(red: CGFloat((hex >> 16) & 0xFF) / 255, green: CGFloat((hex >> 8) & 0xFF) / 255,
                  blue: CGFloat(hex & 0xFF) / 255, alpha: alpha)
    }
}

/// Closed polygon path, portable between UIKit and AppKit.
func polygonPath(_ points: [CGPoint]) -> PBezierPath {
    let path = PBezierPath()
    guard let first = points.first else { return path }
    path.move(to: first)
    for p in points.dropFirst() {
        #if os(iOS)
        path.addLine(to: p)
        #else
        path.line(to: p)
        #endif
    }
    path.close()
    return path
}

/// Draws into an offscreen RGBA bitmap and returns it as a CGImage (usable as SceneKit material contents).
func makeImage(width: Int, height: Int, _ draw: (CGContext) -> Void) -> CGImage? {
    guard let ctx = CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0,
                              space: CGColorSpaceCreateDeviceRGB(),
                              bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue) else { return nil }
    // Flip so (0,0) is the top-left, like an image.
    ctx.translateBy(x: 0, y: CGFloat(height))
    ctx.scaleBy(x: 1, y: -1)
    draw(ctx)
    return ctx.makeImage()
}

/// Draws centred text with CoreText in an already-flipped (top-left origin) context.
func drawText(_ text: String, in ctx: CGContext, center: CGPoint, fontSize: CGFloat, color: CGColor) {
    let font = CTFontCreateWithName("Helvetica-Bold" as CFString, fontSize, nil)
    let attrs: [NSAttributedString.Key: Any] = [
        NSAttributedString.Key(kCTFontAttributeName as String): font,
        NSAttributedString.Key(kCTForegroundColorAttributeName as String): color,
    ]
    let line = CTLineCreateWithAttributedString(NSAttributedString(string: text, attributes: attrs))
    let bounds = CTLineGetBoundsWithOptions(line, .useGlyphPathBounds)
    ctx.saveGState()
    // Undo the flip locally so glyphs are upright.
    ctx.translateBy(x: center.x - bounds.midX, y: center.y + bounds.midY)
    ctx.scaleBy(x: 1, y: -1)
    ctx.textPosition = .zero
    CTLineDraw(line, ctx)
    ctx.restoreGState()
}

func material(_ color: PColor, emission: PColor? = nil, constant: Bool = false, doubleSided: Bool = false) -> SCNMaterial {
    let m = SCNMaterial()
    m.diffuse.contents = color
    if let e = emission { m.emission.contents = e }
    m.lightingModel = constant ? .constant : .blinn
    m.specular.contents = PColor(white: 0.25, alpha: 1)
    m.isDoubleSided = doubleSided
    return m
}
