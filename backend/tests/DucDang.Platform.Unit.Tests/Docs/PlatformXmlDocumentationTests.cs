using System.Xml.Linq;

namespace DucDang.Platform.Unit.Tests.Docs;

/// <summary>
/// Structural XML documentation gate validating compiled <c>DucDang.Platform.xml</c> for
/// non-empty summaries, key-type remarks, and zero forbidden legacy tokens.
/// </summary>
public sealed class PlatformXmlDocumentationTests
{
    private const string AssemblyName = "DucDang.Platform";

    [Fact]
    public void CompiledXmlDocumentation_ContainsSummariesRemarksAndZeroForbiddenTokens()
    {
        var baseDir = AppContext.BaseDirectory;
        var xmlPath = Path.Combine(baseDir, $"{AssemblyName}.xml");
        File.Exists(xmlPath).Should().BeTrue($"Compiled XML docs must exist at {xmlPath}.");

        var xmlRaw = File.ReadAllText(xmlPath);
        // Construct forbidden tokens dynamically so this test file never self-triggers isolation scanning.
        var forbiddenBrand = string.Concat("ai", "fora");
        var forbiddenTrace = string.Concat("@", "trace");
        xmlRaw.Contains(forbiddenBrand, StringComparison.OrdinalIgnoreCase)
            .Should().BeFalse("Compiled XML documentation must not contain legacy product brand tokens.");
        xmlRaw.Contains(forbiddenTrace, StringComparison.OrdinalIgnoreCase)
            .Should().BeFalse("Compiled XML documentation must not contain internal trace annotations.");

        var doc = XDocument.Parse(xmlRaw);
        var members = doc.Root?.Element("members")?.Elements("member").ToList() ?? [];
        members.Should().NotBeEmpty($"{AssemblyName}.xml must document public API members.");

        var missingSummary = new List<string>();
        foreach (var member in members)
        {
            var name = member.Attribute("name")?.Value ?? "(unnamed)";
            var remarksText = string.Concat(member.Elements("remarks").Select(r => r.Value));
            if (name.StartsWith("T:System.Text.RegularExpressions.Generated.", StringComparison.Ordinal)
                || name.StartsWith("F:System.Text.RegularExpressions.Generated.", StringComparison.Ordinal)
                || name.StartsWith("M:System.Text.RegularExpressions.Generated.", StringComparison.Ordinal)
                || (remarksText.Contains("Pattern:", StringComparison.Ordinal)
                    && remarksText.Contains("Explanation:", StringComparison.Ordinal)))
            {
                continue;
            }

            var summary = member.Element("summary")?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(summary) && member.Element("inheritdoc") is null)
            {
                missingSummary.Add(name);
            }
        }

        missingSummary.Should().BeEmpty($"Members missing <summary>: {string.Join(", ", missingSummary.Take(10))}");

        var byName = members.ToDictionary(m => m.Attribute("name")?.Value ?? string.Empty, m => m);
        var asm = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(a => string.Equals(a.GetName().Name, AssemblyName, StringComparison.Ordinal))
            ?? System.Reflection.Assembly.LoadFrom(Path.Combine(baseDir, $"{AssemblyName}.dll"));

        var keyTypes = asm.GetExportedTypes()
            .Where(t => t.IsInterface
                || t.Name.EndsWith("Options", StringComparison.Ordinal)
                || t.Name.EndsWith("ErrorCodes", StringComparison.Ordinal)
                || t.Name is "AggregateRoot`1" or "Entity`1" or "ValueObject");

        var missingRemarks = new List<string>();
        foreach (var type in keyTypes)
        {
            var docKey = "T:" + type.FullName;
            if (!byName.TryGetValue(docKey, out var elem)
                || string.IsNullOrWhiteSpace(elem.Element("remarks")?.Value))
            {
                missingRemarks.Add(docKey);
            }
        }

        missingRemarks.Should().BeEmpty($"Key types missing <remarks>: {string.Join(", ", missingRemarks)}");
    }
}
