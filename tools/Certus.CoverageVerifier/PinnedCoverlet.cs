using System.Reflection;
using System.Reflection.PortableExecutable;
using System.Xml;
using System.Xml.Linq;

namespace Certus.CoverageVerifier;

// The collector bundles its engine as internal APIs. Keep access to those APIs in this adapter.
internal static class PinnedCoverlet
{
    private const string CoreVersion = "6.0.4.1+90b21079d4";
    private static Assembly Core => typeof(Coverlet.Core.Helpers.SystemConsole).Assembly;

    internal static string Create(string dllPath, string pdbPath, string sourceRoot, string profilePath)
    {
        if (!Directory.Exists(sourceRoot))
            throw new DirectoryNotFoundException($"The coverage source root does not exist: {sourceRoot}");

        var module = Path.GetFileName(dllPath);
        var filters = ReadProfile(profilePath, Path.GetFileNameWithoutExtension(module));
        if (Core.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion != CoreVersion)
            throw new InvalidDataException("The inventory requires the core bundled with coverlet.collector 6.0.4.");

        var temporary = Directory.CreateTempSubdirectory("certus-coverlet-");
        try
        {
            var copyDll = Path.Combine(temporary.FullName, module);
            var copyPdb = Path.ChangeExtension(copyDll, ".pdb");
            CopyArtifact(dllPath, copyDll);
            CopyArtifact(pdbPath, copyPdb);
            return Prepare(temporary.FullName, copyDll, copyPdb, filters);
        }
        catch (TargetInvocationException error) when (error.InnerException is { } cause)
        {
            throw new InvalidDataException($"Coverlet could not prepare {module}: {cause.Message}", cause);
        }
        finally
        {
            temporary.Delete(recursive: true);
        }
    }

    private static string Prepare(string directory, string copyDll, string copyPdb, string[] filters)
    {
        var parameters = Construct("CoverageParameters");
        Set(parameters, "IncludeFilters", filters);
        Set(parameters, "ExcludeFilters", new[] { "[coverlet.*]*" }); // Implicit in the 6.0.4 collector.
        Set(parameters, "ExcludeAssembliesWithoutSources", "None");
        Set(parameters, "IncludeTestAssembly", false);
        Set(parameters, "SkipAutoProps", false);
        Set(parameters, "UseSourceLink", false);

        var diagnostics = new List<string>();
        var logger = Proxy("ILogger", (method, args) =>
        {
            if (method.Name is "LogError" or "LogWarning")
                diagnostics.Add(args![0]?.ToString() ?? method.Name);
        });
        var fileSystem = Construct("Helpers.FileSystem");
        var translator = Construct("Helpers.SourceRootTranslator", logger, fileSystem);
        // CodeView can contain the original absolute PDB path. Resolve it to the copied PDB instead.
        using (var pe = new PEReader(File.OpenRead(copyDll)))
        {
            foreach (var entry in pe.ReadDebugDirectory().Where(entry => entry.Type == DebugDirectoryEntryType.CodeView))
                Call(translator, "AddMappingInCache", pe.ReadCodeViewDebugDirectoryData(entry).Path, copyPdb);
        }

        // Restore on every path instead of installing the helper's process-wide exit handler.
        var helper = Construct("Helpers.InstrumentationHelper", Proxy("IProcessExitHandler"),
            Construct("Helpers.RetryHelper"), fileSystem, logger, translator);
        try
        {
            // Passing a DLL as the host would exclude it when IncludeTestAssembly is false.
            var coverage = Construct("Coverage", directory, parameters, logger, helper, fileSystem, translator,
                Construct("Symbols.CecilSymbolHelper"));
            var prepared = Call(coverage, "PrepareModules")!;
            var results = (Array)prepared.GetType().GetProperty("Results")!.GetValue(prepared)!;
            if (results.Length != 1 || results.GetValue(0) is not { } instrumented ||
                !string.Equals(Field(instrumented, "ModulePath"), copyDll, StringComparison.Ordinal))
            {
                var detail = diagnostics.Count > 0 ? $" {string.Join(Environment.NewLine, diagnostics)}" : string.Empty;
                throw new InvalidDataException($"Coverlet did not prepare the expected module {Path.GetFileName(copyDll)}.{detail}");
            }

            var hitsPath = Field(instrumented, "HitsFilePath");
            if (string.IsNullOrEmpty(hitsPath) || File.Exists(hitsPath))
                throw new InvalidDataException("Coverlet preparation did not produce an unused hits path.");

            var result = Call(coverage, "GetCoverageResult")!;
            return (string)Call(Construct("Reporters.JsonReporter"), "Report", result, translator)!;
        }
        finally
        {
            Call(helper, "RestoreOriginalModules");
        }
    }

    internal static void ValidateScopedProfile(string profilePath, IEnumerable<string> modules)
    {
        var expected = modules.Select(module => $"[{Path.GetFileNameWithoutExtension(module)}]*").ToArray();
        var filters = ReadProfile(profilePath, Path.GetFileNameWithoutExtension(modules.First()));
        if (!filters.SequenceEqual(expected))
            throw new InvalidDataException($"Unexpected module filters in the scoped coverage profile: {profilePath}.");
    }

    private static string[] ReadProfile(string profilePath, string module)
    {
        XDocument profile;
        try
        {
            using var reader = XmlReader.Create(profilePath);
            profile = XDocument.Load(reader);
        }
        catch (XmlException error)
        {
            throw new InvalidDataException($"Invalid coverage profile: {profilePath}", error);
        }

        var collectors = profile.Element("RunSettings")?.Element("DataCollectionRunSettings")?
            .Element("DataCollectors")?.Elements().ToArray();
        if (collectors is not [var collector] || collector.Name != "DataCollector" ||
            collector.Attributes().Count() != 1 || (string?)collector.Attribute("friendlyName") != "XPlat Code Coverage" ||
            collector.Elements().ToArray() is not [var configuration] || configuration.Name != "Configuration" ||
            configuration.HasAttributes || configuration.Elements().Count() != 6 ||
            Value(configuration, "Format") != "json,cobertura" ||
            Value(configuration, "ExcludeAssembliesWithoutSources") != "None" ||
            Value(configuration, "IncludeTestAssembly") != "false" ||
            Value(configuration, "SkipAutoProps") != "false" || Value(configuration, "UseSourceLink") != "false")
        {
            throw new InvalidDataException($"Unsupported scoped Coverlet profile: {profilePath}");
        }

        var filters = Value(configuration, "Include")?.Split(',', StringSplitOptions.TrimEntries);
        if (filters is null || !filters.Contains($"[{module}]*", StringComparer.Ordinal))
            throw new InvalidDataException($"The scoped Coverlet profile must include all types in {module}.");

        return filters;
    }

    private static string? Value(XElement configuration, XName name) =>
        configuration.Elements(name).ToArray() is [var element] && !element.HasElements && !element.HasAttributes
            ? element.Value.Trim()
            : null;

    private static void CopyArtifact(string input, string output)
    {
        using var source = File.OpenRead(input);
        using var destination = File.Create(output);
        source.CopyTo(destination);
    }

    private static Type TypeInCore(string name) => Core.GetType($"Coverlet.Core.{name}", throwOnError: true)!;
    private static object Construct(string name, params object[] args) => Activator.CreateInstance(TypeInCore(name), args)!;
    private static void Set(object target, string property, object value) => target.GetType().GetProperty(property)!.SetValue(target, value);
    private static string? Field(object target, string field) => (string?)target.GetType().GetField(field)!.GetValue(target);
    private static object? Call(object target, string method, params object[] args) => target.GetType().GetMethod(method)!.Invoke(target, args);

    private static object Proxy(string contract, Action<MethodInfo, object?[]?>? callback = null)
    {
        var proxy = (CallbackProxy)DispatchProxy.Create(TypeInCore($"Abstractions.{contract}"), typeof(CallbackProxy));
        proxy.Callback = callback;
        return proxy;
    }

    private class CallbackProxy : DispatchProxy
    {
        public CallbackProxy() { }

        internal Action<MethodInfo, object?[]?>? Callback { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Callback?.Invoke(targetMethod!, args);
            return null;
        }
    }
}
