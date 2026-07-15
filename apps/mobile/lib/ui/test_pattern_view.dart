import 'package:flutter/material.dart';

import '../media/simulator_test_media_source.dart';

/// Renders the animated iOS-Simulator test pattern: "PhoneCam / iOS Simulator",
/// resolution, FPS, frame number, current clock, and a moving coloured shape.
/// Driven by the same [SimulatorTestMediaSource] frame stream the WebRTC pipeline
/// consumes, so what you see is what would be encoded once the native capturer is
/// wired on macOS (see docs/IOS_MAC_TODO.md).
class TestPatternView extends StatelessWidget {
  final SimulatorTestMediaSource source;
  const TestPatternView({super.key, required this.source});

  @override
  Widget build(BuildContext context) {
    return StreamBuilder<TestFrame>(
      stream: source.frames,
      builder: (context, snapshot) {
        final frame = snapshot.data;
        return AspectRatio(
          aspectRatio: (frame?.width ?? 16) / (frame?.height ?? 9),
          child: CustomPaint(
            painter: _TestPatternPainter(frame),
            child: const SizedBox.expand(),
          ),
        );
      },
    );
  }
}

class _TestPatternPainter extends CustomPainter {
  final TestFrame? frame;
  _TestPatternPainter(this.frame);

  @override
  void paint(Canvas canvas, Size size) {
    final bg = Paint()..color = const Color(0xFF12151C);
    canvas.drawRect(Offset.zero & size, bg);

    final f = frame;
    // Moving coloured band (proves the frame is live).
    final phase = f?.phase ?? 0;
    final bandY = size.height * phase;
    final band = Paint()
      ..shader = LinearGradient(
        colors: [
          const Color(0xFF4C8DFF).withValues(alpha: 0.0),
          const Color(0xFF4C8DFF)
        ],
      ).createShader(Rect.fromLTWH(0, bandY - 30, size.width, 60));
    canvas.drawRect(Rect.fromLTWH(0, bandY - 30, size.width, 60), band);

    // Moving circle.
    final cx = size.width * (0.5 + 0.4 * (phase * 2 - 1));
    canvas.drawCircle(Offset(cx, size.height * 0.5), 16,
        Paint()..color = const Color(0xFF3ECF8E));

    final now = f?.timestamp ?? DateTime.now();
    final lines = <String>[
      'PhoneCam',
      'iOS Simulator Test Mode',
      if (f != null) '${f.width}x${f.height}  @${f.fps} fps',
      if (f != null) 'frame #${f.frameNumber}',
      '${now.hour.toString().padLeft(2, '0')}:'
          '${now.minute.toString().padLeft(2, '0')}:'
          '${now.second.toString().padLeft(2, '0')}.'
          '${(now.millisecond ~/ 100)}',
    ];
    double y = 16;
    for (var i = 0; i < lines.length; i++) {
      final tp = TextPainter(
        text: TextSpan(
          text: lines[i],
          style: TextStyle(
            color: const Color(0xFFE6E9F0),
            fontSize: i == 0 ? 22 : 13,
            fontWeight: i == 0 ? FontWeight.bold : FontWeight.normal,
          ),
        ),
        textDirection: TextDirection.ltr,
      )..layout(maxWidth: size.width - 24);
      tp.paint(canvas, Offset(12, y));
      y += tp.height + 4;
    }
  }

  @override
  bool shouldRepaint(_TestPatternPainter old) =>
      old.frame?.frameNumber != frame?.frameNumber;
}
