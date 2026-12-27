using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace Orchideskit.Tests;

public sealed partial class ArchitectureTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string SourceDir = Path.Combine(RepoRoot, "src", "Orchideskit");

    [Fact]
    public void DomainTypesStayPureAndPlatformIndependent()
    {
        var orchidSource = File.ReadAllText(Path.Combine(SourceDir, "Orchid.cs"));
        string[] forbiddenTokens =
        [
            "Avalonia",
            "Microsoft.Data.Sqlite",
            "System.Data",
            "System.IO",
            "DateTime.Now",
            "DateTime.Today",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow"
        ];

        foreach (var token in forbiddenTokens)
            Assert.DoesNotContain(token, orchidSource, StringComparison.Ordinal);

        Type[] domainTypes = [typeof(Orchid), typeof(HistoryEntry), typeof(ArchiveEntry), typeof(DivisionOrigin), typeof(Classification)];
        foreach (var type in domainTypes)
        {
            AssertNoForbiddenTypeReferences(type, ["Avalonia", "Microsoft.Data.Sqlite", "System.Data"]);
        }
    }

    [Fact]
    public void DomainRecordsRemainImmutable()
    {
        Type[] records = [typeof(Orchid), typeof(HistoryEntry), typeof(ArchiveEntry), typeof(DivisionOrigin), typeof(WindowPlacement)];
        foreach (var record in records)
        {
            foreach (var property in record.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.SetMethod is not { IsPublic: true } setter)
                    continue;
                var isInitOnly = setter.ReturnParameter.GetRequiredCustomModifiers()
                    .Any(modifier => modifier.FullName == "System.Runtime.CompilerServices.IsExternalInit");
                Assert.True(isInitOnly, $"{record.Name}.{property.Name} must be read-only or init-only.");
            }
        }
    }

    [Fact]
    public void OnlyOrchidStoreReferencesSqlite()
    {
        var nonStoreFiles = Directory.GetFiles(SourceDir, "*.cs")
            .Where(path => !Path.GetFileName(path).StartsWith("OrchidStore", StringComparison.Ordinal));
        foreach (var file in nonStoreFiles)
        {
            var content = File.ReadAllText(file);
            var name = Path.GetFileName(file);
            Assert.False(content.Contains("Microsoft.Data.Sqlite", StringComparison.Ordinal),
                $"{name} must not import Microsoft.Data.Sqlite; keep SQLite inside OrchidStore.");
            Assert.False(content.Contains("SqliteConnection", StringComparison.Ordinal),
                $"{name} must not construct SqliteConnection directly.");
            Assert.False(content.Contains("SqliteCommand", StringComparison.Ordinal),
                $"{name} must not construct SqliteCommand directly.");
        }

        var appAssembly = typeof(Orchid).Assembly;
        foreach (var type in appAssembly.GetTypes())
        {
            if (type == typeof(OrchidStore) || type.DeclaringType == typeof(OrchidStore))
                continue;
            AssertNoForbiddenTypeReferences(type, ["Microsoft.Data.Sqlite"]);
        }
    }

    [Fact]
    public void SourceFilesAvoidAotUnsafeReflectionAndUnscopedJson()
    {
        foreach (var file in Directory.GetFiles(SourceDir, "*.cs"))
        {
            var content = File.ReadAllText(file);
            var name = Path.GetFileName(file);
            Assert.False(content.Contains("Assembly.Load", StringComparison.Ordinal), $"{name} uses Assembly.Load.");
            Assert.False(content.Contains("Activator.CreateInstance", StringComparison.Ordinal), $"{name} uses Activator.CreateInstance.");
            Assert.False(content.Contains("Type.GetType", StringComparison.Ordinal), $"{name} uses Type.GetType.");
            Assert.False(GenericJsonDeserializePattern().IsMatch(content),
                $"{name} uses reflection-based JsonSerializer.Deserialize<T>; pass a JsonSerializerContext.");
        }
    }

    [Fact]
    public void BuildConfigurationEnforcesAotCompiledBindingsAndLockedRestores()
    {
        var csproj = File.ReadAllText(Path.Combine(SourceDir, "Orchideskit.csproj"));
        Assert.Contains("<PublishAot>true</PublishAot>", csproj);
        Assert.Contains("<Nullable>enable</Nullable>", csproj);
        Assert.Contains("<AvaloniaUseCompiledBindingsByDefault>true</AvaloniaUseCompiledBindingsByDefault>", csproj);

        var props = File.ReadAllText(Path.Combine(RepoRoot, "Directory.Build.props"));
        Assert.Contains("<RestoreLockedMode>true</RestoreLockedMode>", props);
        Assert.Contains("<TreatWarningsAsErrors>true</TreatWarningsAsErrors>", props);
        Assert.Contains("<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>", props);
        Assert.Contains("<NuGetAudit>true</NuGetAudit>", props);
    }

    private static void AssertNoForbiddenTypeReferences(Type type, string[] forbiddenPrefixes)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var field in type.GetFields(flags))
            AssertTypeAllowed(type, field.Name, field.FieldType, forbiddenPrefixes);
        foreach (var prop in type.GetProperties(flags))
            AssertTypeAllowed(type, prop.Name, prop.PropertyType, forbiddenPrefixes);
        foreach (var method in type.GetMethods(flags))
        {
            AssertTypeAllowed(type, method.Name, method.ReturnType, forbiddenPrefixes);
            foreach (var parameter in method.GetParameters())
                AssertTypeAllowed(type, $"{method.Name}({parameter.Name})", parameter.ParameterType, forbiddenPrefixes);
        }
    }

    private static void AssertTypeAllowed(Type owner, string member, Type referenced, string[] forbiddenPrefixes)
    {
        var fullName = referenced.FullName ?? referenced.Name;
        foreach (var prefix in forbiddenPrefixes)
            Assert.False(fullName.StartsWith(prefix, StringComparison.Ordinal),
                $"{owner.Name}.{member} references forbidden namespace type {fullName}.");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Orchideskit.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Could not locate repository root containing Orchideskit.slnx.");
    }

    [GeneratedRegex(@"JsonSerializer\.Deserialize\s*<", RegexOptions.CultureInvariant)]
    private static partial Regex GenericJsonDeserializePattern();
}
