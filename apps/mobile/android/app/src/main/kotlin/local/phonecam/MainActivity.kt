package local.phonecam

import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine

/**
 * Host activity. Registers the native CameraChannel (thermal/battery signals and
 * foreground-service control) and keeps the default Flutter plugin registration.
 */
class MainActivity : FlutterActivity() {
    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        flutterEngine.plugins.add(CameraChannel(applicationContext))
    }
}
