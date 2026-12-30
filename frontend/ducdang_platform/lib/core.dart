/// Public API barrel for `ducdang_platform/core.dart`.
///
library;

export 'package:flutter_bloc/flutter_bloc.dart' show EventTransformer;

// Config
export 'src/core/config/auth_build_config.dart';
export 'src/core/config/environment_config.dart';
export 'src/core/config/service_endpoints_config.dart';

// Logging & Monitoring
export 'src/core/logging/console_log_sink.dart';
export 'src/core/logging/console_monitoring_sink.dart';
export 'src/core/logging/http_otlp_monitoring_sink.dart';
export 'src/core/logging/log_entry.dart';
export 'src/core/logging/log_sink.dart';
export 'src/core/logging/monitoring_event.dart';
export 'src/core/logging/monitoring_facade.dart';
export 'src/core/logging/monitoring_sink.dart';
export 'src/core/logging/pii_sanitizer.dart';
export 'src/core/logging/platform_bloc_observer.dart';
export 'src/core/logging/platform_logger.dart';
export 'src/core/logging/platform_navigation_observer.dart';
export 'src/core/logging/ring_buffer_log_sink.dart';
export 'src/core/logging/ring_buffer_monitoring_sink.dart';

// Media & Export
export 'src/core/media/media_export_service.dart';
export 'src/core/media/media_export_service_impl.dart';
export 'src/core/media/media_payload.dart';

// Network & Contracts
export 'src/core/network/api_client.dart';
export 'src/core/network/auth_interceptor.dart';
export 'src/core/network/client_platform.dart';
export 'src/core/network/connectivity_restored_monitor.dart';
export 'src/core/network/contracts/paged_result.dart';
export 'src/core/network/contracts/problem_details.dart';
export 'src/core/network/graphql/platform_graphql_client.dart';
export 'src/core/network/graphql/platform_graphql_exception.dart';
export 'src/core/network/resource_syncing_retry_interceptor.dart';
export 'src/core/network/secure_transport_policy.dart';
export 'src/core/network/session_lifecycle_notifier.dart';
export 'src/core/network/sse_event.dart';
export 'src/core/network/telemetry_interceptor.dart';
export 'src/core/network/token_metadata.dart';
export 'src/core/network/token_refresher.dart';

// Performance
export 'src/core/performance/startup_clock_bridge.dart';
export 'src/core/performance/startup_interactive_marker.dart';
export 'src/core/performance/startup_performance_tracker.dart';

// Platform
export 'src/core/platform/platform_clipboard_service.dart';

// Policy
export 'src/core/policy/store_compliance_policy.dart';

// Routing
export 'src/core/routing/deferred_deep_link_store.dart';
export 'src/core/routing/deferred_route_gate.dart';
export 'src/core/routing/platform_route_definition.dart';
export 'src/core/routing/platform_route_module.dart';
export 'src/core/routing/platform_router_factory.dart';
export 'src/core/routing/redirect_safety_policy.dart';
export 'src/core/routing/route_param_validator.dart';
export 'src/core/routing/stream_listenable_adapter.dart';

// State primitives
export 'src/core/state/async_view_state.dart';
export 'src/core/state/cancellable_operation_token.dart';
export 'src/core/state/managed_resource_mixin.dart';
export 'src/core/state/safe_bloc.dart';
export 'src/core/state/safe_cubit.dart';

// Storage & Vault
export 'src/core/storage/in_memory_secure_storage_vault.dart';
export 'src/core/storage/preferences_service.dart';
export 'src/core/storage/secure_storage_vault.dart';
export 'src/core/storage/token_storage.dart';
export 'src/core/storage/vault_key_migration_helper.dart';

// Utils
export 'src/core/utils/app_exception.dart';
export 'src/core/utils/bloc_event_transformers.dart';
export 'src/core/utils/clock_provider.dart';
export 'src/core/utils/debouncer.dart';
export 'src/core/utils/idempotency_key.dart';
export 'src/core/utils/result.dart';
export 'src/core/utils/trace_context_generator.dart';
