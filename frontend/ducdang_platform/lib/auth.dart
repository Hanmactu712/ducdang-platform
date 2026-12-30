/// Public API barrel for `ducdang_platform/auth.dart`.
///
library;

export 'src/auth/data/datasources/firebase_auth_datasource.dart';
export 'src/auth/domain/entities/auth_entities.dart';
export 'src/auth/domain/repositories/auth_repository.dart';
export 'src/auth/domain/services/auth_guard_evaluator.dart';
export 'src/auth/domain/services/token_refresh_coordinator.dart';
export 'src/auth/presentation/cubits/auth_cubit.dart';
export 'src/auth/presentation/cubits/mfa_cubit.dart';
export 'src/auth/presentation/routes/auth_route_module.dart';
export 'src/auth/presentation/views/email_verification_gate_view.dart';
export 'src/auth/presentation/views/login_view.dart';
export 'src/auth/presentation/views/mfa_challenge_view.dart';
export 'src/auth/presentation/views/mfa_enrollment_view.dart';
export 'src/auth/presentation/views/mfa_management_view.dart';
export 'src/auth/presentation/views/password_reset_view.dart';
export 'src/auth/presentation/views/register_view.dart';
export 'src/auth/presentation/widgets/account_linking_sheet.dart';
export 'src/auth/presentation/widgets/auth_provider_button_stack.dart';
export 'src/auth/presentation/widgets/mfa_factor_picker.dart';
export 'src/auth/presentation/widgets/pending_deletion_banner.dart';
export 'src/auth/presentation/widgets/reauth_dialog.dart';
export 'src/auth/presentation/widgets/session_expired_dialog.dart';
export 'src/auth/presentation/widgets/session_verification_banner.dart';
