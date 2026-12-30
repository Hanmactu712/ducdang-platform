import 'package:equatable/equatable.dart';
import 'package:flutter/foundation.dart' show kDebugMode;
import 'package:meta/meta.dart';

/// 3-state Vietnamese MoIT (Bộ Công Thương) compliance mode.
///
enum MoitComplianceMode {
  /// MoIT footer and validation skipped (e.g. internal admin portals).
  notRequired,

  /// All legal entity fields & 7 disclosures required; official seal omitted.
  pendingReview,

  /// All fields, 7 disclosures, and `https://online.gov.vn/...` URL required; seal shown.
  approved,
}

/// The 7 mandatory Vietnamese e-commerce disclosure document types.
///
enum DisclosureType {
  /// General terms of use (`/legal/terms`).
  generalTerms('/legal/terms', 'General Terms'),

  /// Payment methods & policy (`/legal/payment`).
  paymentPolicy('/legal/payment', 'Payment Policy'),

  /// Service delivery policy (`/legal/delivery`).
  deliveryPolicy('/legal/delivery', 'Delivery Policy'),

  /// Refund & return policy (`/legal/refund`).
  refundAndReturnPolicy('/legal/refund', 'Refund & Return Policy'),

  /// Warranty & complaints resolution (`/legal/warranty-complaints`).
  warrantyAndComplaints('/legal/warranty-complaints', 'Warranty & Complaints'),

  /// Data privacy policy (`/legal/privacy`).
  privacyPolicy('/legal/privacy', 'Privacy Policy'),

  /// Contact, business hours & escalation (`/legal/contact`).
  contactInformation('/legal/contact', 'Contact Information');

  const DisclosureType(this.routePath, this.defaultTitle);

  /// Public route path bypassing auth/2FA/deletion/inactivity guards.
  final String routePath;

  /// Fallback English title.
  final String defaultTitle;
}

/// Legal entity metadata rendered inside the MoIT footer and disclosure screens.
///
@immutable
class LegalEntityProfile extends Equatable {
  /// Creates a [LegalEntityProfile].
  const LegalEntityProfile({
    this.legalName = '',
    this.enterpriseCode = '',
    this.issuedDate = '',
    this.issuingAuthority = '',
    this.registeredAddress = '',
    this.legalRepresentative,
    this.hotline = '',
    this.supportEmail = '',
    this.moitVerificationUrl,
    this.copyrightHolder = '',
    this.businessHours = 'Mon–Fri, 09:00–18:00 (ICT)',
    this.disputeResolutionTimeline = 'Within 7 business days',
  });

  /// Registered corporate legal name.
  final String legalName;

  /// Enterprise registration / tax code (`MST`).
  final String enterpriseCode;

  /// License issue date string.
  final String issuedDate;

  /// Issuing registration authority.
  final String issuingAuthority;

  /// Registered headquarters address.
  final String registeredAddress;

  /// Optional legal representative name.
  final String? legalRepresentative;

  /// Public support hotline.
  final String hotline;

  /// Public support email address.
  final String supportEmail;

  /// Official `https://online.gov.vn/...` registry URL (required in `approved`).
  final Uri? moitVerificationUrl;

  /// Copyright owner notice.
  final String copyrightHolder;

  /// Business operating hours shown in Contact Information disclosure.
  final String businessHours;

  /// Dispute resolution SLA shown in Contact Information disclosure.
  final String disputeResolutionTimeline;

  @override
  List<Object?> get props => [
        legalName,
        enterpriseCode,
        issuedDate,
        issuingAuthority,
        registeredAddress,
        legalRepresentative,
        hotline,
        supportEmail,
        moitVerificationUrl,
        copyrightHolder,
        businessHours,
        disputeResolutionTimeline,
      ];
}

/// Immutable disclosure document rendered strictly as sanitized Markdown.
///
@immutable
class PolicyDocument extends Equatable {
  /// Creates a [PolicyDocument].
  const PolicyDocument({
    required this.type,
    required this.localeCode,
    required this.title,
    required this.version,
    required this.effectiveDateIso,
    required this.markdownBody,
    this.isStoreSafeVariant = false,
    this.needsLegalReview = false,
  });

  /// Disclosure category.
  final DisclosureType type;

  /// Language code (`vi` or `en`).
  final String localeCode;

  /// Document display heading.
  final String title;

  /// Version identifier.
  final String version;

  /// Effective date in ISO format (`YYYY-MM-DD`).
  final String effectiveDateIso;

  /// Sanitized Markdown body.
  final String markdownBody;

  /// Whether this document omits third-party gateway branding/fiat pricing/Web steering.
  final bool isStoreSafeVariant;

  /// Marks baseline templates requiring formal legal sign-off before production.
  final bool needsLegalReview;

  @override
  List<Object?> get props => [
        type,
        localeCode,
        title,
        version,
        effectiveDateIso,
        markdownBody,
        isStoreSafeVariant,
        needsLegalReview,
      ];
}

/// Thrown when required MoIT entity fields, verification URLs, or disclosures fail validation.
///
class MoitConfigValidationException implements Exception {
  /// Creates a [MoitConfigValidationException].
  const MoitConfigValidationException(this.missingOrInvalidFields);

  /// Field-level failure descriptions.
  final List<String> missingOrInvalidFields;

  @override
  String toString() =>
      'MoitConfigValidationException(${missingOrInvalidFields.join('; ')})';
}

/// Validates [LegalEntityProfile] and disclosure availability against [MoitComplianceMode].
///
abstract final class MoitConfigValidator {
  /// Throws [MoitConfigValidationException] when configuration violates [mode].
  static void validate({
    required MoitComplianceMode mode,
    required LegalEntityProfile entity,
    required Set<DisclosureType> availableDisclosures,
    bool isDebugBuild = kDebugMode,
  }) {
    if (mode == MoitComplianceMode.notRequired) return;

    final errors = <String>[];
    if (entity.legalName.trim().isEmpty) errors.add('legalName');
    if (entity.enterpriseCode.trim().isEmpty) errors.add('enterpriseCode');
    if (entity.issuedDate.trim().isEmpty) errors.add('issuedDate');
    if (entity.issuingAuthority.trim().isEmpty) errors.add('issuingAuthority');
    if (entity.registeredAddress.trim().isEmpty) {
      errors.add('registeredAddress');
    }
    if (entity.hotline.trim().isEmpty) errors.add('hotline');
    if (entity.supportEmail.trim().isEmpty) errors.add('supportEmail');
    if (entity.copyrightHolder.trim().isEmpty) errors.add('copyrightHolder');

    for (final disclosure in DisclosureType.values) {
      if (!availableDisclosures.contains(disclosure)) {
        errors.add('disclosure:${disclosure.name}');
      }
    }

    if (mode == MoitComplianceMode.approved) {
      final url = entity.moitVerificationUrl;
      if (url == null ||
          url.scheme.toLowerCase() != 'https' ||
          !(url.host.toLowerCase() == 'online.gov.vn' ||
              url.host.toLowerCase().endsWith('.online.gov.vn'))) {
        errors.add('moitVerificationUrl (must be https://online.gov.vn/...)');
      }
    }

    if (errors.isNotEmpty) {
      throw MoitConfigValidationException(List<String>.unmodifiable(errors));
    }
  }
}

/// Abstract loader returning localized disclosure documents.
///
abstract interface class PolicyDocumentProvider {
  /// Loads the disclosure document for [type], honoring [localeCode] and [storeSafeMobile].
  Future<PolicyDocument> loadDocument(
    DisclosureType type, {
    required String localeCode,
    bool storeSafeMobile = false,
  });
}
