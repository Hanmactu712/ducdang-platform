import 'dart:async';

import 'package:cupertino_ui/cupertino_ui.dart'
    show GlobalCupertinoLocalizations;
import 'package:flutter/foundation.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_localizations/flutter_localizations.dart'
    show GlobalWidgetsLocalizations;
import 'package:intl/intl.dart' as intl;
import 'package:material_ui/material_ui.dart' show GlobalMaterialLocalizations;

import 'ducdang_platform_localizations_en.dart';
import 'ducdang_platform_localizations_vi.dart';

// ignore_for_file: type=lint

/// Callers can lookup localized strings with an instance of DucDangPlatformLocalizations
/// returned by `DucDangPlatformLocalizations.of(context)`.
///
/// Applications need to include `DucDangPlatformLocalizations.delegate()` in their app's
/// `localizationDelegates` list, and the locales they support in the app's
/// `supportedLocales` list. For example:
///
/// ```dart
/// import 'l10n/ducdang_platform_localizations.dart';
///
/// return MaterialApp(
///   localizationsDelegates: DucDangPlatformLocalizations.localizationsDelegates,
///   supportedLocales: DucDangPlatformLocalizations.supportedLocales,
///   home: MyApplicationHome(),
/// );
/// ```
///
/// ## Update pubspec.yaml
///
/// Please make sure to update your pubspec.yaml to include the following
/// packages:
///
/// ```yaml
/// dependencies:
///   # Internationalization support.
///   flutter_localizations:
///     sdk: flutter
///   intl: any # Use the pinned version from flutter_localizations
///
///   # Rest of dependencies
/// ```
///
/// ## iOS Applications
///
/// iOS applications define key application metadata, including supported
/// locales, in an Info.plist file that is built into the application bundle.
/// To configure the locales supported by your app, you’ll need to edit this
/// file.
///
/// First, open your project’s ios/Runner.xcworkspace Xcode workspace file.
/// Then, in the Project Navigator, open the Info.plist file under the Runner
/// project’s Runner folder.
///
/// Next, select the Information Property List item, select Add Item from the
/// Editor menu, then select Localizations from the pop-up menu.
///
/// Select and expand the newly-created Localizations item then, for each
/// locale your application supports, add a new item and select the locale
/// you wish to add from the pop-up menu in the Value field. This list should
/// be consistent with the languages listed in the DucDangPlatformLocalizations.supportedLocales
/// property.
abstract class DucDangPlatformLocalizations {
  DucDangPlatformLocalizations(String locale)
    : localeName = intl.Intl.canonicalizedLocale(locale.toString());

  final String localeName;

  static DucDangPlatformLocalizations of(BuildContext context) {
    return Localizations.of<DucDangPlatformLocalizations>(
      context,
      DucDangPlatformLocalizations,
    )!;
  }

  static const LocalizationsDelegate<DucDangPlatformLocalizations> delegate =
      _DucDangPlatformLocalizationsDelegate();

  /// A list of this localizations delegate along with the default localizations
  /// delegates.
  ///
  /// Returns a list of localizations delegates containing this delegate along with
  /// GlobalMaterialLocalizations.delegate, GlobalCupertinoLocalizations.delegate,
  /// and GlobalWidgetsLocalizations.delegate.
  ///
  /// Additional delegates can be added by appending to this list in
  /// MaterialApp. This list does not have to be used at all if a custom list
  /// of delegates is preferred or required.
  static const List<LocalizationsDelegate<dynamic>> localizationsDelegates =
      <LocalizationsDelegate<dynamic>>[
        delegate,
        GlobalMaterialLocalizations.delegate,
        GlobalCupertinoLocalizations.delegate,
        GlobalWidgetsLocalizations.delegate,
      ];

  /// A list of this localizations delegate's supported locales.
  static const List<Locale> supportedLocales = <Locale>[
    Locale('en'),
    Locale('vi'),
  ];

  /// No description provided for @authSignInTitle.
  ///
  /// In en, this message translates to:
  /// **'Sign In'**
  String get authSignInTitle;

  /// No description provided for @authRegisterTitle.
  ///
  /// In en, this message translates to:
  /// **'Create Account'**
  String get authRegisterTitle;

  /// No description provided for @authResetPasswordTitle.
  ///
  /// In en, this message translates to:
  /// **'Reset Password'**
  String get authResetPasswordTitle;

  /// No description provided for @authEmailLabel.
  ///
  /// In en, this message translates to:
  /// **'Email'**
  String get authEmailLabel;

  /// No description provided for @authPasswordLabel.
  ///
  /// In en, this message translates to:
  /// **'Password'**
  String get authPasswordLabel;

  /// No description provided for @authVerifyEmailTitle.
  ///
  /// In en, this message translates to:
  /// **'Verify your email'**
  String get authVerifyEmailTitle;

  /// No description provided for @authMfaEnrollTitle.
  ///
  /// In en, this message translates to:
  /// **'Set up 2FA'**
  String get authMfaEnrollTitle;

  /// No description provided for @authMfaChallengeTitle.
  ///
  /// In en, this message translates to:
  /// **'Two-factor verification'**
  String get authMfaChallengeTitle;

  /// No description provided for @authMfaCodeLabel.
  ///
  /// In en, this message translates to:
  /// **'6-digit code'**
  String get authMfaCodeLabel;

  /// No description provided for @authSmsRecaptchaBlockedMessage.
  ///
  /// In en, this message translates to:
  /// **'SMS verification was blocked by your browser policy or content blocker. Use an authenticator app or allow reCAPTCHA.'**
  String get authSmsRecaptchaBlockedMessage;

  /// No description provided for @authLostDeviceSupportLabel.
  ///
  /// In en, this message translates to:
  /// **'Lost your authenticator? Contact support'**
  String get authLostDeviceSupportLabel;

  /// No description provided for @complianceLegalHubTitle.
  ///
  /// In en, this message translates to:
  /// **'Legal & Information'**
  String get complianceLegalHubTitle;

  /// No description provided for @complianceMoitPendingNotice.
  ///
  /// In en, this message translates to:
  /// **'Business registration and e-commerce notification are pending review.'**
  String get complianceMoitPendingNotice;

  /// No description provided for @complianceMoitVerifiedLabel.
  ///
  /// In en, this message translates to:
  /// **'Verified with the Ministry of Industry and Trade'**
  String get complianceMoitVerifiedLabel;

  /// No description provided for @complianceTermsTitle.
  ///
  /// In en, this message translates to:
  /// **'General Terms of Service'**
  String get complianceTermsTitle;

  /// No description provided for @compliancePaymentPolicyTitle.
  ///
  /// In en, this message translates to:
  /// **'Payment Policy'**
  String get compliancePaymentPolicyTitle;

  /// No description provided for @complianceDeliveryPolicyTitle.
  ///
  /// In en, this message translates to:
  /// **'Service Delivery Policy'**
  String get complianceDeliveryPolicyTitle;

  /// No description provided for @complianceRefundPolicyTitle.
  ///
  /// In en, this message translates to:
  /// **'Refund & Return Policy'**
  String get complianceRefundPolicyTitle;

  /// No description provided for @complianceWarrantyPolicyTitle.
  ///
  /// In en, this message translates to:
  /// **'Warranty & Complaints Resolution'**
  String get complianceWarrantyPolicyTitle;

  /// No description provided for @compliancePrivacyPolicyTitle.
  ///
  /// In en, this message translates to:
  /// **'Privacy Policy'**
  String get compliancePrivacyPolicyTitle;

  /// No description provided for @complianceContactTitle.
  ///
  /// In en, this message translates to:
  /// **'Contact Information'**
  String get complianceContactTitle;

  /// No description provided for @designAppearanceTitle.
  ///
  /// In en, this message translates to:
  /// **'Appearance'**
  String get designAppearanceTitle;

  /// No description provided for @designThemeModeSystem.
  ///
  /// In en, this message translates to:
  /// **'System'**
  String get designThemeModeSystem;

  /// No description provided for @designThemeModeLight.
  ///
  /// In en, this message translates to:
  /// **'Light'**
  String get designThemeModeLight;

  /// No description provided for @designThemeModeDark.
  ///
  /// In en, this message translates to:
  /// **'Dark'**
  String get designThemeModeDark;

  /// No description provided for @designLanguageTitle.
  ///
  /// In en, this message translates to:
  /// **'Language'**
  String get designLanguageTitle;

  /// No description provided for @designLanguageEnglish.
  ///
  /// In en, this message translates to:
  /// **'English'**
  String get designLanguageEnglish;

  /// No description provided for @designLanguageVietnamese.
  ///
  /// In en, this message translates to:
  /// **'Tiếng Việt'**
  String get designLanguageVietnamese;

  /// No description provided for @designRetryAction.
  ///
  /// In en, this message translates to:
  /// **'Retry'**
  String get designRetryAction;

  /// No description provided for @designEmptyStateTitle.
  ///
  /// In en, this message translates to:
  /// **'Nothing here yet'**
  String get designEmptyStateTitle;

  /// No description provided for @designErrorStateTitle.
  ///
  /// In en, this message translates to:
  /// **'Something went wrong'**
  String get designErrorStateTitle;

  /// No description provided for @designCopyAction.
  ///
  /// In en, this message translates to:
  /// **'Copy'**
  String get designCopyAction;

  /// No description provided for @designCopiedMessage.
  ///
  /// In en, this message translates to:
  /// **'Copied to clipboard'**
  String get designCopiedMessage;

  /// No description provided for @designCancelAction.
  ///
  /// In en, this message translates to:
  /// **'Cancel'**
  String get designCancelAction;

  /// No description provided for @designConfirmAction.
  ///
  /// In en, this message translates to:
  /// **'Confirm'**
  String get designConfirmAction;

  /// No description provided for @designSearchHint.
  ///
  /// In en, this message translates to:
  /// **'Search'**
  String get designSearchHint;

  /// No description provided for @notificationsNotificationsTitle.
  ///
  /// In en, this message translates to:
  /// **'Notifications'**
  String get notificationsNotificationsTitle;

  /// No description provided for @notificationsPreferencesTitle.
  ///
  /// In en, this message translates to:
  /// **'Notification Preferences'**
  String get notificationsPreferencesTitle;

  /// No description provided for @notificationsConnectedDevicesTitle.
  ///
  /// In en, this message translates to:
  /// **'Connected Devices'**
  String get notificationsConnectedDevicesTitle;

  /// No description provided for @notificationsMandatoryBadge.
  ///
  /// In en, this message translates to:
  /// **'Required'**
  String get notificationsMandatoryBadge;

  /// No description provided for @notificationsMarkAllRead.
  ///
  /// In en, this message translates to:
  /// **'Mark all read'**
  String get notificationsMarkAllRead;

  /// No description provided for @paymentsCheckoutTitle.
  ///
  /// In en, this message translates to:
  /// **'Checkout'**
  String get paymentsCheckoutTitle;

  /// No description provided for @paymentsReviewStepTitle.
  ///
  /// In en, this message translates to:
  /// **'Review Order'**
  String get paymentsReviewStepTitle;

  /// No description provided for @paymentsTermsConsentLabel.
  ///
  /// In en, this message translates to:
  /// **'I agree to the General Terms, Payment Policy, Delivery Policy, and Refund Policy.'**
  String get paymentsTermsConsentLabel;

  /// No description provided for @paymentsSubmitOrderLabel.
  ///
  /// In en, this message translates to:
  /// **'Place Order'**
  String get paymentsSubmitOrderLabel;

  /// No description provided for @paymentsExportReceiptLabel.
  ///
  /// In en, this message translates to:
  /// **'Export Receipt'**
  String get paymentsExportReceiptLabel;

  /// No description provided for @paymentsRestorePurchasesLabel.
  ///
  /// In en, this message translates to:
  /// **'Restore Purchases'**
  String get paymentsRestorePurchasesLabel;

  /// No description provided for @securityUnlockTitle.
  ///
  /// In en, this message translates to:
  /// **'Unlock to continue'**
  String get securityUnlockTitle;

  /// No description provided for @securityUnlockAction.
  ///
  /// In en, this message translates to:
  /// **'Unlock'**
  String get securityUnlockAction;

  /// No description provided for @securitySignOutAction.
  ///
  /// In en, this message translates to:
  /// **'Sign out'**
  String get securitySignOutAction;
}

class _DucDangPlatformLocalizationsDelegate
    extends LocalizationsDelegate<DucDangPlatformLocalizations> {
  const _DucDangPlatformLocalizationsDelegate();

  @override
  Future<DucDangPlatformLocalizations> load(Locale locale) {
    return SynchronousFuture<DucDangPlatformLocalizations>(
      lookupDucDangPlatformLocalizations(locale),
    );
  }

  @override
  bool isSupported(Locale locale) =>
      <String>['en', 'vi'].contains(locale.languageCode);

  @override
  bool shouldReload(_DucDangPlatformLocalizationsDelegate old) => false;
}

DucDangPlatformLocalizations lookupDucDangPlatformLocalizations(Locale locale) {
  // Lookup logic when only language code is specified.
  switch (locale.languageCode) {
    case 'en':
      return DucDangPlatformLocalizationsEn();
    case 'vi':
      return DucDangPlatformLocalizationsVi();
  }

  throw FlutterError(
    'DucDangPlatformLocalizations.delegate failed to load unsupported locale "$locale". This is likely '
    'an issue with the localizations generation tool. Please file an issue '
    'on GitHub with a reproducible sample app and the gen-l10n configuration '
    'that was used.',
  );
}
