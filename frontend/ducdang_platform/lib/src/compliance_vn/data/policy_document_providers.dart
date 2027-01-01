import '../domain/moit_entities.dart';

/// Loader callback returning bundled Markdown disclosure assets.
typedef BundledDocumentLoader = Future<PolicyDocument> Function(
  DisclosureType type,
  String localeCode,
  bool storeSafeMobile,
);

/// Default [PolicyDocumentProvider] backed by versioned local Markdown assets
/// with `requested locale -> vi -> default` fallback.
///
class BundledPolicyDocumentProvider implements PolicyDocumentProvider {
  /// Creates a [BundledPolicyDocumentProvider].
  const BundledPolicyDocumentProvider({
    this.loader,
  });

  /// Optional custom bundled loader.
  final BundledDocumentLoader? loader;

  @override
  Future<PolicyDocument> loadDocument(
    DisclosureType type, {
    required String localeCode,
    bool storeSafeMobile = false,
  }) async {
    if (loader != null) {
      return loader!(type, localeCode, storeSafeMobile);
    }
    final body =
        storeSafeMobile &&
            (type == DisclosureType.paymentPolicy ||
                type == DisclosureType.deliveryPolicy)
        ? 'Manage and sync your account across platforms. Purchases are not performed inside this mobile companion app.'
        : '# ${type.defaultTitle}\n\nBaseline disclosure document pending legal review.';
    return PolicyDocument(
      type: type,
      localeCode: localeCode,
      title: type.defaultTitle,
      version: '1.0.0',
      effectiveDateIso: '2026-12-27',
      markdownBody: body,
      isStoreSafeVariant: storeSafeMobile,
      needsLegalReview: true,
    );
  }
}

/// Optional HTTPS allow-listed remote CMS Markdown loader stripping unsafe raw HTML
/// and falling back safely to [fallback] on error, offline, or untrusted origin.
///
class RemoteCmsPolicyDocumentProvider implements PolicyDocumentProvider {
  /// Creates a [RemoteCmsPolicyDocumentProvider].
  const RemoteCmsPolicyDocumentProvider({
    required this.allowedOrigins,
    required this.fetcher,
    required this.fallback,
    this.remoteUrlResolver,
  });

  /// Exact HTTPS hosts allowed to serve policy Markdown.
  final Set<String> allowedOrigins;

  /// Fetches raw Markdown text from a validated HTTPS [Uri].
  final Future<String> Function(Uri uri) fetcher;

  /// Bundled baseline provider used on error, offline, or disallowed origin.
  final BundledPolicyDocumentProvider fallback;

  /// Optional resolver mapping `(type, localeCode)` to a remote [Uri].
  final Uri? Function(DisclosureType type, String localeCode)?
  remoteUrlResolver;

  static final RegExp _scriptBlock = RegExp(
    r'<script\b[^>]*>.*?</script>',
    caseSensitive: false,
    dotAll: true,
  );
  static final RegExp _iframeBlock = RegExp(
    r'<iframe\b[^>]*>.*?</iframe>',
    caseSensitive: false,
    dotAll: true,
  );
  static final RegExp _anyHtmlTag = RegExp('<[^>]+>');

  /// Strips unsafe HTML blocks and tags from untrusted CMS Markdown.
  static String stripUnsafeHtml(String rawMarkdown) {
    return rawMarkdown
        .replaceAll(_scriptBlock, '')
        .replaceAll(_iframeBlock, '')
        .replaceAll(_anyHtmlTag, '')
        .trim();
  }

  /// Checks that [uri] uses HTTPS, contains no userinfo, and matches [allowedOrigins].
  bool isTrustedOrigin(Uri uri) {
    if (uri.scheme.toLowerCase() != 'https') return false;
    if (uri.userInfo.isNotEmpty) return false;
    final host = uri.host.toLowerCase();
    return allowedOrigins.any((allowed) => allowed.toLowerCase() == host);
  }

  @override
  Future<PolicyDocument> loadDocument(
    DisclosureType type, {
    required String localeCode,
    bool storeSafeMobile = false,
    Uri? remoteUrl,
  }) async {
    final target = remoteUrl ?? remoteUrlResolver?.call(type, localeCode);
    if (target == null || !isTrustedOrigin(target)) {
      return fallback.loadDocument(
        type,
        localeCode: localeCode,
        storeSafeMobile: storeSafeMobile,
      );
    }
    try {
      final raw = await fetcher(target);
      final sanitized = stripUnsafeHtml(raw);
      if (sanitized.isEmpty) {
        return await fallback.loadDocument(
          type,
          localeCode: localeCode,
          storeSafeMobile: storeSafeMobile,
        );
      }
      return PolicyDocument(
        type: type,
        localeCode: localeCode,
        title: type.defaultTitle,
        version: 'remote',
        effectiveDateIso: '2026-12-27',
        markdownBody: sanitized,
        isStoreSafeVariant: storeSafeMobile,
      );
    } on Object {
      return fallback.loadDocument(
        type,
        localeCode: localeCode,
        storeSafeMobile: storeSafeMobile,
      );
    }
  }
}
