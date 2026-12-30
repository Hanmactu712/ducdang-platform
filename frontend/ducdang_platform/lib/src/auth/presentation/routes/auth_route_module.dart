import 'package:flutter/widgets.dart';
import '../../../../core.dart';

/// Declarative route module contributing auth and 2FA screens to host routers.
///
class AuthRouteModule implements PlatformRouteModule {
  /// Creates an [AuthRouteModule].
  const AuthRouteModule({
    required this.loginBuilder,
    this.registerBuilder,
    this.passwordResetBuilder,
    this.verifyEmailBuilder,
    this.mfaChallengeBuilder,
    this.mfaEnrollBuilder,
    this.mfaManageBuilder,
    this.loginPath = '/login',
    this.registerPath = '/register',
    this.passwordResetPath = '/forgot-password',
    this.verifyEmailPath = '/verify-email',
    this.mfaChallengePath = '/mfa/challenge',
    this.mfaEnrollPath = '/mfa/enroll',
    this.mfaManagePath = '/settings/security/mfa',
  });

  /// Sign-in screen builder.
  final WidgetBuilder loginBuilder;

  /// Optional registration screen builder.
  final WidgetBuilder? registerBuilder;

  /// Optional password reset screen builder.
  final WidgetBuilder? passwordResetBuilder;

  /// Optional email verification gate builder.
  final WidgetBuilder? verifyEmailBuilder;

  /// Optional MFA challenge builder.
  final WidgetBuilder? mfaChallengeBuilder;

  /// Optional MFA enrollment builder.
  final WidgetBuilder? mfaEnrollBuilder;

  /// Optional MFA management builder.
  final WidgetBuilder? mfaManageBuilder;

  /// Login route path.
  final String loginPath;

  /// Registration route path.
  final String registerPath;

  /// Password reset route path.
  final String passwordResetPath;

  /// Email verification gate route path.
  final String verifyEmailPath;

  /// MFA challenge route path.
  final String mfaChallengePath;

  /// MFA enrollment route path.
  final String mfaEnrollPath;

  /// MFA management route path.
  final String mfaManagePath;

  @override
  List<PlatformRouteDefinition> get routes => [
        PlatformRouteDefinition(
          path: loginPath,
          name: 'auth_login',
          pageBuilder: (context, _) => loginBuilder(context),
        ),
        if (registerBuilder != null)
          PlatformRouteDefinition(
            path: registerPath,
            name: 'auth_register',
            pageBuilder: (context, _) => registerBuilder!(context),
          ),
        if (passwordResetBuilder != null)
          PlatformRouteDefinition(
            path: passwordResetPath,
            name: 'auth_password_reset',
            pageBuilder: (context, _) => passwordResetBuilder!(context),
          ),
        if (verifyEmailBuilder != null)
          PlatformRouteDefinition(
            path: verifyEmailPath,
            name: 'auth_verify_email',
            pageBuilder: (context, _) => verifyEmailBuilder!(context),
          ),
        if (mfaChallengeBuilder != null)
          PlatformRouteDefinition(
            path: mfaChallengePath,
            name: 'auth_mfa_challenge',
            pageBuilder: (context, _) => mfaChallengeBuilder!(context),
          ),
        if (mfaEnrollBuilder != null)
          PlatformRouteDefinition(
            path: mfaEnrollPath,
            name: 'auth_mfa_enroll',
            pageBuilder: (context, _) => mfaEnrollBuilder!(context),
          ),
        if (mfaManageBuilder != null)
          PlatformRouteDefinition(
            path: mfaManagePath,
            name: 'auth_mfa_manage',
            pageBuilder: (context, _) => mfaManageBuilder!(context),
          ),
      ];
}
