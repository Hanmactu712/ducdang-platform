import 'package:flutter_markdown_plus/flutter_markdown_plus.dart';
import 'package:material_ui/material_ui.dart';

import '../domain/moit_entities.dart';

/// Public disclosure screen rendering sanitized Markdown strictly without raw HTML.
///
class PolicyDisclosureView extends StatelessWidget {
  /// Creates a [PolicyDisclosureView].
  const PolicyDisclosureView({
    required this.document,
    this.entity,
    super.key,
  });

  /// Loaded sanitized disclosure document.
  final PolicyDocument document;

  /// Optional entity metadata rendered on [DisclosureType.contactInformation].
  final LegalEntityProfile? entity;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: Text(document.title)),
      body: ListView(
        padding: const EdgeInsets.all(20),
        children: [
          MarkdownBody(data: document.markdownBody),
          if (document.type == DisclosureType.contactInformation &&
              entity != null) ...[
            const Divider(height: 32),
            Text('Hotline: ${entity!.hotline}'),
            Text('Email: ${entity!.supportEmail}'),
            Text('Business hours: ${entity!.businessHours}'),
            Text('Dispute resolution: ${entity!.disputeResolutionTimeline}'),
          ],
        ],
      ),
    );
  }
}
