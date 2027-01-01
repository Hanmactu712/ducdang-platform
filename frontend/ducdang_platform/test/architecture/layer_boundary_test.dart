import 'dart:io';

import 'package:ducdang_platform/src/observability_firebase/firebase_crashlytics_delegate_stub.dart'
    as stub;
import 'package:flutter_test/flutter_test.dart';

void main() {
  final libDir = Directory('lib');

  List<File> allDartFiles(Directory dir) => dir
      .listSync(recursive: true)
      .whereType<File>()
      .where((f) => f.path.endsWith('.dart'))
      .toList();

  test('firebase_crashlytics is imported only in firebase_crashlytics_delegate_io.dart', () {
    final offenders = <String>[];
    for (final file in allDartFiles(libDir)) {
      final rel = file.path.replaceAll(r'\', '/');
      if (file.readAsStringSync().contains('package:firebase_crashlytics/') &&
          rel !=
              'lib/src/observability_firebase/firebase_crashlytics_delegate_io.dart') {
        offenders.add(rel);
      }
    }
    expect(offenders, isEmpty);
  });

  test('in_app_purchase is imported only in store_kit_play_iap_adapter_io.dart', () {
    final offenders = <String>[];
    for (final file in allDartFiles(libDir)) {
      final rel = file.path.replaceAll(r'\', '/');
      if (file.readAsStringSync().contains('package:in_app_purchase/') &&
          rel !=
              'lib/src/payments/data/iap/store_kit_play_iap_adapter_io.dart') {
        offenders.add(rel);
      }
    }
    expect(offenders, isEmpty);
  });

  test('lib contains zero legacy platform_*/app_* imports or pruned unused dependencies', () {
    const prunedPackages = <String>[
      'package:firebase_core/',
      'package:google_sign_in/',
      'package:flutter_facebook_auth/',
      'package:firebase_messaging/',
      'package:flutter_local_notifications/',
      'package:local_auth/',
      'package:flutter_form_builder/',
      'package:form_builder_validators/',
      'package:graphql_flutter/',
      'package:super_clipboard/',
      'package:platform_',
      'package:app_',
    ];
    final offenders = <String>[];
    for (final file in allDartFiles(libDir)) {
      final rel = file.path.replaceAll(r'\', '/');
      final text = file.readAsStringSync();
      for (final banned in prunedPackages) {
        if (text.contains(banned)) {
          offenders.add('$rel -> $banned');
        }
      }
    }
    expect(offenders, isEmpty);
  });

  test(
    'Clean Architecture layer rules: domain and presentation stay isolated',
    () {
      final offenders = <String>[];
      for (final file in allDartFiles(libDir)) {
        final rel = file.path.replaceAll(r'\', '/');
        final lines = file.readAsLinesSync();
        final imports = lines
            .where((l) => l.trimLeft().startsWith('import '))
            .toList();

        if (rel.contains('/domain/')) {
          for (final imp in imports) {
            if (imp.contains('package:flutter/material.dart') ||
                imp.contains('package:flutter/cupertino.dart') ||
                imp.contains('package:flutter/widgets.dart') ||
                imp.contains('package:material_ui/') ||
                imp.contains('package:cupertino_ui/') ||
                imp.contains('/data/')) {
              offenders.add('$rel -> $imp');
            }
          }
        }
        if (rel.contains('/presentation/')) {
          for (final imp in imports) {
            if (imp.contains('/data/')) {
              offenders.add('$rel -> $imp');
            }
          }
        }
      }
      expect(offenders, isEmpty);
    },
  );

  test('FirebaseCrashlyticsDelegate stub no-ops cleanly', () async {
    final delegate = stub.FirebaseCrashlyticsDelegate()
      ..log('test')
      ..setUserIdentifier('u1');
    await delegate.recordError(StateError('stub'), StackTrace.empty);
  });
}
