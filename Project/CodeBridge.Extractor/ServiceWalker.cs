using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeBridge.Extractor;

/// <summary>
/// Walks C# syntax trees and extracts <see cref="MethodInfo"/> records
/// from public methods on classes whose names end with "Service".
/// </summary>
public sealed class ServiceWalker : CSharpSyntaxWalker
{
    private static readonly string[] EventKeywords = ["Publish", "Send", "Raise", "Emit"];

    private string _currentClass = string.Empty;

    /// <summary>Accumulated method metadata, populated during the walk.</summary>
    public List<MethodInfo> Results { get; } = [];

    /// <inheritdoc />
    public override void VisitClassDeclaration(ClassDeclarationSyntax node)
    {
        bool isPublic = node.Modifiers.Any(SyntaxKind.PublicKeyword);
        bool isService = node.Identifier.Text.EndsWith("Service", StringComparison.Ordinal);

        if (!isPublic || !isService)
        {
            base.VisitClassDeclaration(node);
            return;
        }

        _currentClass = node.Identifier.Text;
        base.VisitClassDeclaration(node);
        _currentClass = string.Empty;
    }

    /// <inheritdoc />
    public override void VisitMethodDeclaration(MethodDeclarationSyntax node)
    {
        if (string.IsNullOrEmpty(_currentClass)
            || !node.Modifiers.Any(SyntaxKind.PublicKeyword))
            return;

        Results.Add(new MethodInfo(
            ClassName: _currentClass,
            MethodName: node.Identifier.Text,
            ReturnType: node.ReturnType.ToString(),
            Parameters: ExtractParameters(node),
            ServiceCalls: ExtractServiceCalls(node),
            RaisedEvents: ExtractRaisedEvents(node)
        ));
    }

    private static IReadOnlyList<(string Name, string Type)> ExtractParameters(
        MethodDeclarationSyntax node) =>
        node.ParameterList.Parameters
            .Select(p => (p.Identifier.Text, p.Type?.ToString() ?? "object"))
            .ToList();

    private static IReadOnlyList<string> ExtractServiceCalls(MethodDeclarationSyntax node) =>
        node.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Where(inv => inv.Expression is MemberAccessExpressionSyntax ma
                && ma.Expression.ToString().EndsWith("Service", StringComparison.Ordinal))
            .Select(inv => inv.Expression.ToString())
            .Distinct(StringComparer.Ordinal)
            .ToList();

    private static IReadOnlyList<string> ExtractRaisedEvents(MethodDeclarationSyntax node) =>
        node.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Select(inv => inv.Expression switch
            {
                MemberAccessExpressionSyntax ma => ma.Name.Identifier.Text,
                IdentifierNameSyntax id         => id.Identifier.Text,
                _                               => null
            })
            .Where(name => name is not null
                && EventKeywords.Any(k => name.Contains(k, StringComparison.Ordinal)))
            .Distinct(StringComparer.Ordinal)
            .ToList()!;
}
