import Flutter
import Foundation
import AVFoundation
import UIKit

/// Native platform-channel surface for iOS-specific signals the adaptive-quality
/// controller needs (thermal state, battery) and for observing AVCaptureSession
/// interruptions (phone call, Control Center, another app grabbing the camera).
/// Torch/zoom/camera-switch are driven by flutter_webrtc on the Dart side.
class CameraChannel: NSObject {
    private let channel: FlutterMethodChannel

    init(messenger: FlutterBinaryMessenger) {
        channel = FlutterMethodChannel(name: "phonecam/device", binaryMessenger: messenger)
        super.init()
        channel.setMethodCallHandler(handle)
        UIDevice.current.isBatteryMonitoringEnabled = true
        NotificationCenter.default.addObserver(
            self, selector: #selector(interrupted(_:)),
            name: .AVCaptureSessionWasInterrupted, object: nil)
        NotificationCenter.default.addObserver(
            self, selector: #selector(interruptionEnded(_:)),
            name: .AVCaptureSessionInterruptionEnded, object: nil)
    }

    private func handle(_ call: FlutterMethodCall, _ result: @escaping FlutterResult) {
        switch call.method {
        case "thermalStatus": result(thermalStatus())
        case "batteryLevel": result(Int(UIDevice.current.batteryLevel * 100))
        default: result(FlutterMethodNotImplemented)
        }
    }

    private func thermalStatus() -> String {
        switch ProcessInfo.processInfo.thermalState {
        case .nominal: return "nominal"
        case .fair: return "fair"
        case .serious: return "serious"
        case .critical: return "critical"
        @unknown default: return "unknown"
        }
    }

    @objc private func interrupted(_ n: Notification) {
        channel.invokeMethod("captureInterrupted", arguments: nil)
    }

    @objc private func interruptionEnded(_ n: Notification) {
        channel.invokeMethod("captureResumed", arguments: nil)
    }
}
