import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

function parseArg(args, flag, fallback) {
  const idx = args.indexOf(flag);
  return idx !== -1 && args[idx + 1] ? args[idx + 1] : fallback;
}

const isWin = process.platform === 'win32';
const flutterCmd = isWin ? 'flutter.bat' : 'flutter';

function runFlutter(cwd, flutterArgs) {
  if (isWin) {
    execFileSync('cmd.exe', ['/c', flutterCmd, ...flutterArgs], { cwd, stdio: 'inherit' });
  } else {
    execFileSync(flutterCmd, flutterArgs, { cwd, stdio: 'inherit' });
  }
}

function runSmokeMode(mode, packageDir, repoRoot) {
  const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), `ddp-fe-smoke-${mode}-`));
  try {
    const depBlock = mode === 'path'
      ? `  ducdang_platform:\n    path: "${packageDir.replaceAll('\\', '/')}"`
      : `  ducdang_platform:\n    git:\n      url: "${('file://' + repoRoot.replaceAll('\\', '/')).replace(/^file:\/\/([A-Za-z]:)/, 'file:///$1')}"\n      path: frontend/ducdang_platform\n      ref: HEAD`;

    fs.writeFileSync(path.join(tmpDir, 'pubspec.yaml'), `name: smoke_consumer
description: Clean external consumer smoke test for ducdang_platform (${mode} mode).
publish_to: "none"
version: 0.0.1

environment:
  sdk: ">=3.13.0 <4.0.0"
  flutter: ">=3.47.0"

dependencies:
  cupertino_ui: ^1.1.8
  flutter:
    sdk: flutter
  flutter_localizations:
    sdk: flutter
  material_ui: ^1.14.0
${depBlock}

dev_dependencies:
  flutter_test:
    sdk: flutter
`);

    fs.mkdirSync(path.join(tmpDir, 'lib'), { recursive: true });
    fs.writeFileSync(path.join(tmpDir, 'lib', 'main.dart'), `import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  final sink = FirebaseCrashlyticsMonitoringSink(isWebOverride: true);
  sink.addBreadcrumb('smoke-init');
  defaultSystemClock();
  runApp(const MaterialApp(home: Scaffold(body: Text('smoke'))));
}
`);

    fs.mkdirSync(path.join(tmpDir, 'test'), { recursive: true });
    fs.writeFileSync(path.join(tmpDir, 'test', 'smoke_test.dart'), `import 'package:cupertino_ui/cupertino_ui.dart'
    show GlobalCupertinoLocalizations;
import 'package:ducdang_platform/ducdang_platform.dart';
import 'package:flutter_localizations/flutter_localizations.dart'
    show GlobalWidgetsLocalizations;
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  testWidgets('falls back to English without DucDangPlatformLocalizations.delegate', (tester) async {
    late String title;
    await tester.pumpWidget(
      MaterialApp(
        home: Builder(
          builder: (context) {
            title = resolveDucDangPlatformLocalizations(context).authSignInTitle;
            return Text(title);
          },
        ),
      ),
    );
    expect(title, isNotEmpty);
    expect(find.text(title), findsOneWidget);
  });

  testWidgets('renders Vietnamese when DucDangPlatformLocalizations.delegate is registered', (tester) async {
    late String title;
    await tester.pumpWidget(
      MaterialApp(
        locale: const Locale('vi'),
        localizationsDelegates: const [
          DucDangPlatformLocalizations.delegate,
          GlobalMaterialLocalizations.delegate,
          GlobalWidgetsLocalizations.delegate,
          GlobalCupertinoLocalizations.delegate,
        ],
        supportedLocales: DucDangPlatformLocalizations.supportedLocales,
        home: Builder(
          builder: (context) {
            title = resolveDucDangPlatformLocalizations(context).authSignInTitle;
            return Text(title);
          },
        ),
      ),
    );
    expect(title, 'Đăng nhập');
    expect(find.text('Đăng nhập'), findsOneWidget);
  });
}
`);

    console.log(`[frontend-smoke:${mode}] Running pub get, analyze, and widget tests...`);
    runFlutter(tmpDir, ['pub', 'get']);
    runFlutter(tmpDir, ['analyze']);
    runFlutter(tmpDir, ['test']);
  } finally {
    fs.rmSync(tmpDir, { recursive: true, force: true });
  }
}

const startMs = Date.now();
const args = process.argv.slice(2);
const scriptDir = path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
const repoRoot = path.resolve(scriptDir, '..');
const packageDir = path.resolve(parseArg(args, '--package-dir', path.join(repoRoot, 'frontend', 'ducdang_platform')));
const mode = parseArg(args, '--mode', 'both');

if (mode === 'path' || mode === 'both') {
  runSmokeMode('path', packageDir, repoRoot);
}
if (mode === 'git' || mode === 'both') {
  runSmokeMode('git', packageDir, repoRoot);
}

const elapsedSec = ((Date.now() - startMs) / 1000).toFixed(2);
console.log(`Frontend consumer smoke test passed (${mode}) in ${elapsedSec}s.`);
if (Number(elapsedSec) >= 600) {
  console.error(`Exceeded SC-062-03 600s limit (${elapsedSec}s)`);
  process.exit(1);
}
