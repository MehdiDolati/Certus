using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Certus.CoverageVerifier;

internal static class Program
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    private static int Main(string[] args)
    {
        try
        {
            return args switch
            {
                ["inventory", var root, var profile, var output] => Inventory(Path.GetFullPath(root), profile, output),
                ["verify", var manifest, var output] => Verify(manifest, output),
                _ => Usage()
            };
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JsonException or
            ArgumentException or UnauthorizedAccessException or BadImageFormatException)
        {
            Console.Error.WriteLine($"Invalid scoped evidence: {error.Message}");
            return 2;
        }
    }

    private static int Inventory(string root, string profile, string output)
    {
        PinnedCoverlet.ValidateScopedProfile(profile, ScopedCoverageVerifier.Modules);
        var inventory = new JsonObject();
        var failures = new List<string>();
        foreach (var module in ScopedCoverageVerifier.Modules)
        {
            var name = Path.GetFileNameWithoutExtension(module);
            var dll = Path.Combine(root, "src", name, "bin", "Release", "net10.0", module);
            try
            {
                var json = ProbeInventory.Create(dll, Path.ChangeExtension(dll, ".pdb"), root, profile);
                var prepared = JsonNode.Parse(json)!.AsObject();
                if (prepared.Count != 1 || prepared[module] is not { } native)
                    throw new InvalidDataException($"Inventory preparation did not return exactly {module}.");
                inventory.Add(module, native.DeepClone());
            }
            catch (Exception error) when (error is IOException or InvalidDataException or BadImageFormatException)
            {
                failures.Add(error.Message);
            }
        }
        if (failures.Count != 0)
            throw new InvalidDataException(string.Join(Environment.NewLine + Environment.NewLine, failures));

        WriteNew(output, inventory);
        Console.WriteLine($"Audited independent zero-hit inventory: {output}");
        return 0;
    }

    private static int Verify(string path, string output)
    {
        using var document = StrictJson.Parse(File.ReadAllText(path), "coverage manifest");
        CheckForDuplicateKeys(document.RootElement);
        var manifest = document.RootElement.Deserialize<CoverageManifest>(Json) ?? throw new InvalidDataException("Missing coverage manifest.");
        if (manifest.Suites.Any(suite => suite is null) || manifest.Build.Modules.Values.Any(module => module is null))
            throw new InvalidDataException("Null module or suite in coverage manifest.");
        ScopedCoverageVerifier.ValidateBuild(manifest.Build);
        ScopedCoverageVerifier.CheckArtifact(manifest.Inventory, "audited inventory");
        ScopedCoverageVerifier.CheckArtifact(manifest.Exceptions, "reviewed exception ledger");
        var inventory = File.ReadAllText(manifest.Inventory.Path);
        foreach (var module in manifest.Build.Modules.Values)
            ProbeInventory.Audit(module.Dll.Path, module.Pdb.Path, manifest.Build.SourceRoot, inventory);

        var result = ScopedCoverageVerifier.Verify(manifest.Build, manifest.Inventory, manifest.Suites, manifest.Exceptions.Path);
        var manifestSha256 = ScopedCoverageVerifier.Hash(path);
        WriteNew(output, new
        {
            status = result.Passed ? "passed" : "uncovered",
            manifestSha256,
            manifest.Build.Revision,
            manifest.Build.SdkVersion,
            manifest.Build.CollectorVersion,
            profileSha256 = manifest.Build.Profile.Sha256,
            inventorySha256 = manifest.Inventory.Sha256,
            exceptionsSha256 = manifest.Exceptions.Sha256,
            result.Suites,
            result.AppliedExceptions,
            result.Layers
        });
        foreach (var (module, layer) in result.Layers)
        {
            Console.WriteLine($"{module}: raw {Count(layer.RawLines)} lines, {Count(layer.RawBranches)} branches; " +
                $"adjusted {Count(layer.AdjustedLines)} lines, {Count(layer.AdjustedBranches)} branches.");
        }
        Console.WriteLine($"Scoped verification {(result.Passed ? "passed" : "blocked by uncovered points")}: {output}");
        return result.Passed ? 0 : 1;
    }

    private static string Count(CoverageCount count) => $"{count.Hits}/{count.Total}";

    private static void CheckForDuplicateKeys(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in StrictJson.Properties(element, "coverage manifest"))
                CheckForDuplicateKeys(property.Value);
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
                CheckForDuplicateKeys(item);
        }
    }

    private static void WriteNew<T>(string path, T value)
    {
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        JsonSerializer.Serialize(file, value, Json);
    }

    private static int Usage()
    {
        Console.Error.WriteLine("Usage: Certus.CoverageVerifier inventory <repository-root> <profile> <output-json>");
        Console.Error.WriteLine("       Certus.CoverageVerifier verify <manifest-json> <result-json>");
        return 2;
    }
}
