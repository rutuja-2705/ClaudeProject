using System.Text;

namespace CodeBridge.Extractor;

/// <summary>
/// Converts summarised method metadata into three plain-text artefact strings
/// ready for upload to Azure AI Search.
/// </summary>
public sealed class ArtifactBuilder
{
    // Primitive/framework types excluded from data-model extraction.
    private static readonly HashSet<string> KnownPrimitives = new(StringComparer.OrdinalIgnoreCase)
    {
        "void", "string", "bool", "int", "long", "double", "float", "decimal",
        "byte", "char", "object", "dynamic", "Task", "IEnumerable", "IList",
        "List", "IReadOnlyList", "ICollection", "Action", "Func"
    };

    /// <summary>
    /// Builds <c>logic-flows.txt</c>: one labelled paragraph per method.
    /// Format: <c>ClassName.MethodName — summary</c>
    /// </summary>
    public string BuildLogicFlows(IEnumerable<(MethodInfo Info, string Summary)> items)
    {
        var sb = new StringBuilder();
        foreach (var (m, summary) in items)
            sb.AppendLine($"{m.ClassName}.{m.MethodName} — {summary}").AppendLine();
        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Builds <c>api-surface.txt</c>: plain-English public method signatures.
    /// Format: <c>ClassName: MethodName(ParamTypes) → ReturnType</c>
    /// </summary>
    public string BuildApiSurface(IEnumerable<(MethodInfo Info, string Summary)> items)
    {
        var sb = new StringBuilder();
        foreach (var (m, _) in items)
        {
            var parms = string.Join(", ", m.Parameters.Select(p => p.Type));
            sb.AppendLine($"{m.ClassName}: {m.MethodName}({parms}) → {m.ReturnType}");
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Builds <c>data-models.txt</c>: all non-primitive types referenced as parameters
    /// or return types, with the service methods that use each one.
    /// Property-level detail requires a separate Roslyn analysis pass.
    /// </summary>
    public string BuildDataModels(IEnumerable<(MethodInfo Info, string Summary)> items)
    {
        var usages = new Dictionary<string, List<string>>(StringComparer.Ordinal);

        foreach (var (m, _) in items)
        {
            var types = m.Parameters.Select(p => StripGeneric(p.Type))
                         .Append(StripGeneric(m.ReturnType))
                         .Where(t => t.Length > 0 && !IsKnownPrimitive(t));

            foreach (var type in types)
            {
                if (!usages.ContainsKey(type)) usages[type] = [];
                usages[type].Add($"{m.ClassName}.{m.MethodName}");
            }
        }

        var sb = new StringBuilder();
        foreach (var (type, methods) in usages.OrderBy(kv => kv.Key))
        {
            sb.AppendLine(type);
            sb.AppendLine($"  Used by: {string.Join(", ", methods.Distinct())}");
            sb.AppendLine();
        }

        return sb.ToString().TrimEnd();
    }

    // Strips generic type argument and array/nullable suffixes: Task<Foo> → Task, Foo[] → Foo
    private static string StripGeneric(string type)
    {
        var i = type.IndexOf('<');
        var bare = i > 0 ? type[..i] : type;
        return bare.TrimEnd('[', ']', '?', ' ');
    }

    private static bool IsKnownPrimitive(string type) =>
        KnownPrimitives.Contains(type);
}
