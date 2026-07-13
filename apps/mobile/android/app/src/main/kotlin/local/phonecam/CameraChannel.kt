package local.phonecam

import android.content.Context
import android.os.Build
import android.os.PowerManager
import android.os.BatteryManager
import io.flutter.embedding.engine.plugins.FlutterPlugin
import io.flutter.plugin.common.MethodCall
import io.flutter.plugin.common.MethodChannel

/**
 * Native platform-channel surface for capabilities flutter_webrtc does not expose:
 * thermal status and battery level. Torch/focus/zoom/camera-switch are handled by
 * flutter_webrtc's track APIs on the Dart side (see webrtc_sender.dart); this
 * channel covers the device-health signals the adaptive-quality controller needs.
 */
class CameraChannel(private val context: Context) : FlutterPlugin, MethodChannel.MethodCallHandler {
    private lateinit var channel: MethodChannel

    override fun onAttachedToEngine(binding: FlutterPlugin.FlutterPluginBinding) {
        channel = MethodChannel(binding.binaryMessenger, "phonecam/device")
        channel.setMethodCallHandler(this)
    }

    override fun onDetachedFromEngine(binding: FlutterPlugin.FlutterPluginBinding) {
        channel.setMethodCallHandler(null)
    }

    override fun onMethodCall(call: MethodCall, result: MethodChannel.Result) {
        when (call.method) {
            "thermalStatus" -> result.success(thermalStatus())
            "batteryLevel" -> result.success(batteryLevel())
            "startForegroundService" -> { StreamingService.start(context); result.success(true) }
            "stopForegroundService" -> { StreamingService.stop(context); result.success(true) }
            else -> result.notImplemented()
        }
    }

    private fun thermalStatus(): String {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) return "unknown"
        val pm = context.getSystemService(Context.POWER_SERVICE) as PowerManager
        return when (pm.currentThermalStatus) {
            PowerManager.THERMAL_STATUS_NONE -> "nominal"
            PowerManager.THERMAL_STATUS_LIGHT, PowerManager.THERMAL_STATUS_MODERATE -> "fair"
            PowerManager.THERMAL_STATUS_SEVERE, PowerManager.THERMAL_STATUS_CRITICAL -> "serious"
            else -> "critical"
        }
    }

    private fun batteryLevel(): Int {
        val bm = context.getSystemService(Context.BATTERY_SERVICE) as BatteryManager
        return bm.getIntProperty(BatteryManager.BATTERY_PROPERTY_CAPACITY)
    }
}
