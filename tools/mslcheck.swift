import Foundation
import Metal
guard let data = FileManager.default.contents(atPath: CommandLine.arguments[1]), let src = String(data: data, encoding: .utf8) else { print("read fail"); exit(2) }
guard let dev = MTLCreateSystemDefaultDevice() else { print("no device"); exit(3) }
print("device:", dev.name)
do {
    let lib = try dev.makeLibrary(source: src, options: nil)
    print("OK functions:", lib.functionNames.sorted())
} catch { print("ERROR:", error); exit(1) }
