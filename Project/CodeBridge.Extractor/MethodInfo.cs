namespace CodeBridge.Extractor;

/// <summary>
/// Holds extracted metadata for a single public method on a service class.
/// </summary>
/// <param name="ClassName">Simple name of the containing class (ends with "Service").</param>
/// <param name="MethodName">Name of the method.</param>
/// <param name="ReturnType">Return type exactly as it appears in source.</param>
/// <param name="Parameters">Ordered list of (name, type) pairs.</param>
/// <param name="ServiceCalls">
/// Stringified member-access expressions where the receiver ends with "Service"
/// (e.g. <c>"_orderService.PlaceOrder"</c>).
/// </param>
/// <param name="RaisedEvents">
/// Distinct method identifiers containing Publish / Send / Raise / Emit.
/// </param>
public record MethodInfo(
    string ClassName,
    string MethodName,
    string ReturnType,
    IReadOnlyList<(string Name, string Type)> Parameters,
    IReadOnlyList<string> ServiceCalls,
    IReadOnlyList<string> RaisedEvents
);
