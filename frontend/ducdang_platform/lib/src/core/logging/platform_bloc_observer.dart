import 'package:flutter_bloc/flutter_bloc.dart';

import 'platform_logger.dart';

/// [BlocObserver] emitting sanitized state transition and error diagnostics
/// through [PlatformLogger].
///
class PlatformBlocObserver extends BlocObserver {
  /// Creates a [PlatformBlocObserver].
  const PlatformBlocObserver({required this.logger});

  /// Logger sink receiving bloc lifecycle diagnostics.
  final PlatformLogger logger;

  @override
  void onTransition(
    Bloc<dynamic, dynamic> bloc,
    Transition<dynamic, dynamic> transition,
  ) {
    super.onTransition(bloc, transition);
    logger.trace(
      'Bloc transition ${bloc.runtimeType}',
      attributes: <String, Object?>{
        'bloc': bloc.runtimeType.toString(),
        'event': transition.event.runtimeType.toString(),
        'nextState': transition.nextState.runtimeType.toString(),
      },
    );
  }

  @override
  void onChange(BlocBase<dynamic> bloc, Change<dynamic> change) {
    super.onChange(bloc, change);
    logger.trace(
      'Cubit change ${bloc.runtimeType}',
      attributes: <String, Object?>{
        'cubit': bloc.runtimeType.toString(),
        'nextState': change.nextState.runtimeType.toString(),
      },
    );
  }

  @override
  void onError(BlocBase<dynamic> bloc, Object error, StackTrace stackTrace) {
    logger.error(
      'Bloc error in ${bloc.runtimeType}',
      error: error,
      stackTrace: stackTrace,
      attributes: <String, Object?>{
        'bloc': bloc.runtimeType.toString(),
      },
    );
    super.onError(bloc, error, stackTrace);
  }
}
