import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

export interface PlatformVersions {
  backend: string;
  frontend: string;
}

declare const data: PlatformVersions;
export { data };

export default {
  load(): PlatformVersions {
    const here = path.dirname(fileURLToPath(import.meta.url));
    const root = path.resolve(here, '..');
    const csproj = fs.readFileSync(
      path.join(root, 'backend/src/DucDang.Platform/DucDang.Platform.csproj'),
      'utf8',
    );
    const pubspec = fs.readFileSync(
      path.join(root, 'frontend/ducdang_platform/pubspec.yaml'),
      'utf8',
    );
    const backend = /<Version>([^<]+)<\/Version>/.exec(csproj)?.[1]?.trim() ?? '0.0.0-dev';
    const frontend = /^version:\s*([^\s#]+)/m.exec(pubspec)?.[1]?.trim() ?? '0.0.0-dev';
    return { backend, frontend };
  },
};
