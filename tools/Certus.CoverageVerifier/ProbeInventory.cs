using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using Mono.Cecil;
using Mono.Cecil.Cil;
using AssemblyDefinition = Mono.Cecil.AssemblyDefinition;
using MethodDefinition = Mono.Cecil.MethodDefinition;
using SequencePoint = Mono.Cecil.Cil.SequencePoint;
using TypeDefinition = Mono.Cecil.TypeDefinition;

namespace Certus.CoverageVerifier;

internal static class ProbeInventory
{
    private const string CompilerGenerated = "System.Runtime.CompilerServices.CompilerGeneratedAttribute";
    private static readonly Guid Sha1 = new("ff1816ec-aa5e-4d10-87f7-6f4963833460");
    private static readonly Guid Sha256 = new("8829d00f-11b8-4213-878b-770e8597ac16");

    internal static string Create(string dll, string pdb, string sourceRoot, string profile)
    {
        var inventory = PinnedCoverlet.Create(dll, pdb, sourceRoot, profile);
        Audit(dll, pdb, sourceRoot, inventory);
        return inventory;
    }

    internal static void Audit(string dll, string pdb, string sourceRoot, string inventory)
    {
        var documents = VerifySymbols(dll, pdb, sourceRoot);
        var module = Path.GetFileName(dll);
        if (!NativeCoverage.Parse(inventory, sourceRoot).TryGetValue(module, out var points) || points.Count == 0)
            throw new InvalidDataException($"Missing zero-hit inventory for {module}.");
        if (points.Values.Any(hits => hits != 0))
            throw new InvalidDataException($"Nonzero hits in the independent inventory for {module}.");

        using var symbols = File.OpenRead(pdb);
        using var assembly = AssemblyDefinition.ReadAssembly(dll, new ReaderParameters
        {
            ReadSymbols = true,
            SymbolReaderProvider = new PortablePdbReaderProvider(),
            SymbolStream = symbols
        });
        if (assembly.MainModule.Name != module || assembly.Modules.Count != 1)
            throw new InvalidDataException($"Unexpected PE module identity for {module}.");

        var methods = Types(assembly.MainModule.Types).SelectMany(type => type.Methods).Where(method => method.HasBody).ToArray();
        var kickoffs = methods.Select(method => method.DebugInformation.StateMachineKickOffMethod).OfType<MethodDefinition>().ToHashSet();
        var members = points.Keys.ToLookup(point => (point.Type, point.Method));
        var accounted = new HashSet<CoveragePoint>();
        var gaps = new List<string>();
        foreach (var method in methods)
        {
            var reported = members[(method.DeclaringType.FullName, method.FullName)].ToArray();
            var sequence = method.DebugInformation.SequencePoints.ToArray();
            var visible = sequence.Where(point => !point.IsHidden).ToArray();
            if (visible.Length == 0 && !IsSourceFree(method, kickoffs))
                gaps.Add($"{method.FullName}: executable method has no visible sequence point or recognized compiler lowering");

            foreach (var point in visible)
            {
                var document = SourcePath.Relative(sourceRoot, point.Document.Url);
                if (!documents.Contains(document) || point.StartLine <= 0 || point.EndLine < point.StartLine)
                    throw new InvalidDataException($"Unverified PDB source sequence point in {method.FullName}: {document}.");
                for (var line = point.StartLine; line <= point.EndLine; line++)
                {
                    var expected = new CoveragePoint(module, document, method.DeclaringType.FullName, method.FullName, line, null);
                    if (points.ContainsKey(expected))
                        accounted.Add(expected);
                    else
                        gaps.Add($"{document}:{line} {method.FullName}: missing line probe");
                }
            }

            var branches = reported.Where(point => point.Branch is not null).ToLookup(point => point.Branch!.Offset);
            foreach (var instruction in method.Body.Instructions.Where(instruction => instruction.OpCode.FlowControl == FlowControl.Cond_Branch))
            {
                var observed = branches[instruction.Offset].ToArray();
                if (observed.Length == 0 && IsCompilerBranch(method, instruction, sequence, visible))
                    continue;
                if (observed.Length == 0 && visible.Length == 0 && IsSourceFree(method, kickoffs))
                    continue;

                var successors = instruction.Operand switch
                {
                    Instruction[] targets => new[] { instruction.Next }.Concat(targets).ToArray(),
                    Instruction target => [instruction.Next, target],
                    _ => throw new InvalidDataException($"Cannot decode a conditional outcome in {method.FullName} at IL_{instruction.Offset:x4}.")
                };
                for (var path = 0; path < successors.Length; path++)
                {
                    var matches = observed.Where(point => point.Branch!.Path == path).ToArray();
                    if (matches.Length == 1 && Reaches(successors[path], matches[0].Branch!.EndOffset) &&
                        visible.Any(point => SourcePath.Relative(sourceRoot, point.Document.Url) == matches[0].Document &&
                            point.StartLine <= matches[0].Line && matches[0].Line <= point.EndLine))
                        accounted.Add(matches[0]);
                    else
                    {
                        var anchor = sequence.LastOrDefault(point => point.Offset <= instruction.Offset && !point.IsHidden) ?? visible.FirstOrDefault();
                        var location = anchor is null ? "" : $"{SourcePath.Relative(sourceRoot, anchor.Document.Url)}:{anchor.StartLine} ";
                        var neighbors = string.Join(" ", Previous(instruction, 3).Reverse().Select(Describe));
                        gaps.Add($"{location}{method.FullName}: unaccounted branch at IL_{instruction.Offset:x4} ({neighbors} {instruction.OpCode.Name}), path {path}");
                    }
                }
            }
        }

        foreach (var unexpected in points.Keys.Except(accounted))
            gaps.Add($"unmatched native point: {unexpected}");
        if (gaps.Count != 0)
            throw new InvalidDataException($"PE/PDB omission audit failed for {module} ({gaps.Count} differences):\n{string.Join('\n', gaps.Distinct().Take(24))}");
    }

    private static HashSet<string> VerifySymbols(string dll, string pdb, string root)
    {
        using var image = new PEReader(File.OpenRead(dll));
        using var provider = MetadataReaderProvider.FromPortablePdbStream(File.OpenRead(pdb));
        var symbols = provider.GetMetadataReader();
        var id = new BlobContentId(symbols.DebugMetadataHeader!.Id);
        var codeView = image.ReadDebugDirectory().Where(entry => entry.Type == DebugDirectoryEntryType.CodeView).ToArray();
        if (codeView.Length != 1 || image.ReadCodeViewDebugDirectoryData(codeView[0]).Guid != id.Guid || codeView[0].Stamp != id.Stamp ||
            image.GetMetadataReader().MethodDefinitions.Count != symbols.MethodDebugInformation.Count)
            throw new InvalidDataException($"Portable PDB does not match {Path.GetFileName(dll)}.");

        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var method in symbols.MethodDebugInformation)
        foreach (var point in symbols.GetMethodDebugInformation(method).GetSequencePoints())
        {
            if (point.IsHidden)
                continue;
            var document = symbols.GetDocument(point.Document);
            var path = SourcePath.Relative(root, symbols.GetString(document.Name));
            if (!result.Add(path))
                continue;
            var source = SourcePath.Absolute(root, path);
            if (!File.Exists(source))
                throw new InvalidDataException($"PDB source is missing: {path}.");
            var bytes = File.ReadAllBytes(source);
            var algorithm = symbols.GetGuid(document.HashAlgorithm);
            var hash = algorithm == Sha256 ? SHA256.HashData(bytes) : algorithm == Sha1 ? SHA1.HashData(bytes) :
                throw new InvalidDataException($"Unsupported PDB source checksum for {path}: {algorithm}.");
            if (!hash.AsSpan().SequenceEqual(symbols.GetBlobBytes(document.Hash)))
                throw new InvalidDataException($"PDB source digest does not match the current file: {path}.");
        }
        return result;
    }

    private static IEnumerable<TypeDefinition> Types(IEnumerable<TypeDefinition> types)
    {
        foreach (var type in types)
        {
            yield return type;
            foreach (var nested in Types(type.NestedTypes))
                yield return nested;
        }
    }

    private static bool Reaches(Instruction? instruction, int target)
    {
        var visited = new HashSet<int>();
        while (instruction is not null && visited.Add(instruction.Offset))
        {
            if (instruction.Offset == target)
                return true;
            instruction = instruction.OpCode.FlowControl == FlowControl.Branch ? instruction.Operand as Instruction :
                instruction.OpCode.Code == Code.Nop ? instruction.Next : null;
        }
        return false;
    }

    private static bool IsSourceFree(MethodDefinition method, HashSet<MethodDefinition> kickoffs)
    {
        var body = method.Body.Instructions;
        if (body.All(instruction => instruction.OpCode.Code is Code.Nop or Code.Ret))
            return true;
        if (kickoffs.Contains(method) || IsStateMachineHelper(method))
            return true;
        if (method.IsConstructor && body.Count == 3 && body[0].OpCode.Code == Code.Ldarg_0 &&
            body[1].Operand is MethodReference { Name: ".ctor", Parameters.Count: 0 } && body[2].OpCode.Code == Code.Ret)
            return true;
        if (HasCompilerMarker(method) && (method.IsGetter || method.IsSetter || method.IsAddOn || method.IsRemoveOn ||
            method.Name is "Equals" or "PrintMembers" or "<Clone>$" or "GetHashCode" or "ToString" or "Deconstruct" or "op_Equality" or "op_Inequality" or ".ctor"))
            return true;
        return method.IsConstructor && method.IsStatic && IsClosureType(method.DeclaringType) &&
            body.All(instruction => instruction.OpCode.Code == Code.Ret ||
                instruction.OpCode.Code == Code.Newobj && instruction.Operand is MethodReference ctor && ctor.DeclaringType.FullName == method.DeclaringType.FullName ||
                instruction.OpCode.Code == Code.Stsfld && instruction.Operand is FieldReference field && field.Name == "<>9");
    }

    private static bool IsCompilerBranch(MethodDefinition method, Instruction branch, IReadOnlyList<SequencePoint> sequence, IReadOnlyList<SequencePoint> visible)
    {
        var neighbors = Previous(branch, 3).ToArray();
        var stateMachine = IsStateMachine(method.DeclaringType);
        var hidden = sequence.LastOrDefault(point => point.Offset <= branch.Offset)?.IsHidden != false;
        var inFinally = method.Body.ExceptionHandlers.Any(handler => handler.HandlerType == ExceptionHandlerType.Finally &&
            Within(branch, handler.HandlerStart, handler.HandlerEnd));
        if (stateMachine && hidden && (inFinally || visible.Count == 0 || branch.Offset < visible[0].Offset) &&
            TestsState(method, neighbors))
            return true;

        // A compiler-emitted null guard in a finally protects a single disposal call.
        if (hidden && inFinally && branch.OpCode.Code is Code.Brfalse or Code.Brfalse_S && branch.Operand is Instruction end &&
            LoopsUntil(branch.Next, end).Any(instruction => instruction.Operand is MethodReference
            {
                Name: "Dispose" or "DisposeAsync",
                DeclaringType.FullName: "System.IDisposable" or "System.IAsyncDisposable"
            }))
            return true;

        if (hidden && neighbors.Any(instruction => instruction.OpCode.Code == Code.Isinst) &&
            method.Body.ExceptionHandlers.Any(handler => handler.HandlerType == ExceptionHandlerType.Filter &&
                Within(branch, handler.FilterStart, handler.HandlerStart)))
            return true;

        // The branch skips creating a cached delegate, not any part of its authored body.
        return branch.OpCode.Code is Code.Brtrue or Code.Brtrue_S && branch.Operand is Instruction target &&
            neighbors.Any(instruction => instruction.OpCode.Code == Code.Ldsfld && instruction.Operand is FieldReference field &&
                IsCacheField(field)) && LoopsUntil(branch.Next, target).Any(instruction => instruction.OpCode.Code == Code.Stsfld &&
                    instruction.Operand is FieldReference field && IsCacheField(field));
    }

    private static bool TestsState(MethodDefinition method, Instruction[] neighbors)
    {
        if (neighbors.Any(instruction => instruction.OpCode.Code == Code.Ldfld && instruction.Operand is FieldReference { Name: "<>1__state" }))
            return true;
        var stateField = method.Body.Instructions.Take(5).FirstOrDefault(instruction =>
            instruction.OpCode.Code == Code.Ldfld && instruction.Operand is FieldReference { Name: "<>1__state" });
        var stateLocal = LocalIndex(stateField?.Next, store: true);
        return stateLocal >= 0 && neighbors.Any(instruction => LocalIndex(instruction, store: false) == stateLocal);
    }

    private static int LocalIndex(Instruction? instruction, bool store) => (instruction?.OpCode.Code, store) switch
    {
        (Code.Stloc_0, true) or (Code.Ldloc_0, false) => 0,
        (Code.Stloc_1, true) or (Code.Ldloc_1, false) => 1,
        (Code.Stloc_2, true) or (Code.Ldloc_2, false) => 2,
        (Code.Stloc_3, true) or (Code.Ldloc_3, false) => 3,
        (Code.Stloc or Code.Stloc_S, true) or (Code.Ldloc or Code.Ldloc_S, false) => ((VariableDefinition)instruction!.Operand).Index,
        _ => -1
    };

    private static bool IsStateMachineHelper(MethodDefinition method) => IsStateMachine(method.DeclaringType) &&
        (method.Name.Contains("SetStateMachine", StringComparison.Ordinal) || method.Name.EndsWith(".get_Current", StringComparison.Ordinal) ||
            method.Name.EndsWith(".Reset", StringComparison.Ordinal));

    private static bool IsStateMachine(TypeDefinition type) => HasCompilerMarker(type) && type.Fields.Any(field => field.Name == "<>1__state");
    private static bool IsClosureType(TypeDefinition type) => HasCompilerMarker(type) && type.Name.StartsWith("<>c", StringComparison.Ordinal);
    private static bool IsCacheField(FieldReference field) => field.Name.StartsWith("<>9__", StringComparison.Ordinal) ||
        field.DeclaringType.Name == "<>O" && field.Name.StartsWith('<');
    private static bool HasCompilerMarker(ICustomAttributeProvider member) => member.CustomAttributes.Any(attribute => attribute.AttributeType.FullName == CompilerGenerated);
    private static bool Within(Instruction instruction, Instruction start, Instruction? end) => instruction.Offset >= start.Offset &&
        (end is null || instruction.Offset < end.Offset);

    private static IEnumerable<Instruction> Previous(Instruction instruction, int count)
    {
        for (var previous = instruction.Previous; previous is not null && count-- > 0; previous = previous.Previous)
            yield return previous;
    }

    private static IEnumerable<Instruction> LoopsUntil(Instruction? instruction, Instruction end)
    {
        for (; instruction is not null && instruction.Offset < end.Offset; instruction = instruction.Next)
            yield return instruction;
    }

    private static string Describe(Instruction instruction) => instruction.Operand is null
        ? instruction.OpCode.Name : $"{instruction.OpCode.Name} {instruction.Operand}";
}
