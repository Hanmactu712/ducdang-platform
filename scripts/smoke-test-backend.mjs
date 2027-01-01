import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

function parseArg(args, flag, fallback) {
  const idx = args.indexOf(flag);
  return idx !== -1 && args[idx + 1] ? args[idx + 1] : fallback;
}

function readBackendVersion(rootDir) {
  const csproj = fs.readFileSync(
    path.join(rootDir, 'backend', 'src', 'DucDang.Platform', 'DucDang.Platform.csproj'),
    'utf8',
  );
  const match = /<Version>([^<]+)<\/Version>/.exec(csproj);
  if (!match) {
    throw new Error('Could not find <Version> in backend/src/DucDang.Platform/DucDang.Platform.csproj');
  }
  return match[1].trim();
}

const startMs = Date.now();
const args = process.argv.slice(2);
const scriptDir = path.dirname(new URL(import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
const repoRoot = path.resolve(scriptDir, '..');
const feedDir = path.resolve(parseArg(args, '--feed', path.join(repoRoot, 'artifacts', 'nupkg')));
const version = parseArg(args, '--version', null) ?? readBackendVersion(repoRoot);

if (!fs.existsSync(feedDir)) {
  console.error(`Local NuGet feed directory not found: ${feedDir}`);
  process.exit(1);
}

const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'ddp-backend-smoke-'));
try {
  fs.writeFileSync(path.join(tmpDir, 'nuget.config'), `<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local-feed" value="${feedDir}" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
`);

  fs.writeFileSync(path.join(tmpDir, 'SmokeConsumer.csproj'), `<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="DucDang.Platform" Version="${version}" />
  </ItemGroup>
</Project>
`);

  fs.writeFileSync(path.join(tmpDir, 'Program.cs'), `using System.Net;
using System.Net.Http;
using DucDang.Platform.Hosting.Hosting;
using DucDang.Platform.Hosting.Observability;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    EnvironmentName = "Testing"
});
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.AddPlatformHost("smoke-consumer", p =>
{
    p.IncludeFirebaseJwksHealthCheck = false;
    p.EnableFastEndpoints = false;
});

var app = builder.Build();
app.UsePlatformHost();
app.MapPlatformMetricsEndpoint();

await app.StartAsync();
try
{
    var address = app.Urls.Single();
    using var client = new HttpClient();
    var response = await client.GetAsync(address + "/health/live");
    if (response.StatusCode != HttpStatusCode.OK)
    {
        Console.Error.WriteLine($"Expected 200 OK from /health/live, got {(int)response.StatusCode}");
        Environment.ExitCode = 1;
    }
    else
    {
        Console.WriteLine($"Smoke consumer /health/live returned 200 OK on {address}");
    }
}
finally
{
    await app.StopAsync();
}
`);

  console.log(`[backend-smoke] Restoring and building clean external consumer with DucDang.Platform ${version}...`);
  execFileSync('dotnet', ['run', '-c', 'Release'], { cwd: tmpDir, stdio: 'inherit' });

  const elapsedSec = ((Date.now() - startMs) / 1000).toFixed(2);
  console.log(`Backend consumer smoke test passed in ${elapsedSec}s.`);
  if (Number(elapsedSec) >= 600) {
    console.error(`Exceeded SC-062-03 600s limit (${elapsedSec}s)`);
    process.exit(1);
  }
} finally {
  fs.rmSync(tmpDir, { recursive: true, force: true });
}
