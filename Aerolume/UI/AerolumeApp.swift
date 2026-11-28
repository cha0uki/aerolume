import SwiftUI

@main
struct AerolumeApp: App {
    var body: some Scene {
        WindowGroup {
            #if os(iOS)
            ContentView()
                .preferredColorScheme(.dark)
                .statusBarHidden(true)
                .persistentSystemOverlays(.hidden)
            #else
            ContentView().preferredColorScheme(.dark)
            #endif
        }
    }
}
