using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

const int maximumLineLength = 140;
var projectRoot = Path.GetFullPath(args.Length > 0 ? args[0] : Environment.CurrentDirectory);
var sourceRoot = Path.Combine(projectRoot, "Assets", "Railway");
var errors = new List<string>();
var sourceFiles = Directory.GetFiles(sourceRoot, "*.cs", SearchOption.AllDirectories);
var documentedMembers = 0;
var checkedMembers = 0;
var longLineCount = 0;

foreach (var filePath in sourceFiles)
{
    var relativePath = Path.GetRelativePath(projectRoot, filePath);
    var lines = File.ReadAllLines(filePath);
    for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
    {
        if (lines[lineIndex].Length > maximumLineLength)
        {
            errors.Add(
                $"{relativePath}:{lineIndex + 1} is {lines[lineIndex].Length} columns "
                    + $"(maximum {maximumLineLength})."
            );
            longLineCount++;
        }
    }

    if (IsVerificationFile(filePath))
    {
        continue;
    }

    var syntaxTree = CSharpSyntaxTree.ParseText(File.ReadAllText(filePath));
    var root = syntaxTree.GetRoot();
    foreach (var member in root.DescendantNodes().OfType<MemberDeclarationSyntax>())
    {
        if (!IsDocumentableMember(member, filePath))
        {
            continue;
        }

        checkedMembers++;
        var xml = GetDocumentation(member);
        var location = member.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
        if (!xml.Contains("<summary", StringComparison.Ordinal))
        {
            errors.Add($"{relativePath}:{location} is missing an XML summary.");
            continue;
        }

        documentedMembers++;
        CheckTypeParameters(member, xml, relativePath, location, errors);
        CheckMethodParameters(member, xml, relativePath, location, errors);
        CheckReturnDocumentation(member, xml, relativePath, location, errors);
        CheckPropertyValue(member, xml, relativePath, location, errors);
    }
}

if (errors.Count > 0)
{
    foreach (var error in errors)
    {
        Console.Error.WriteLine(error);
    }

    Console.Error.WriteLine(
        $"Source lint failed: {errors.Count} issues, "
            + $"{longLineCount} long lines, {checkedMembers - documentedMembers} "
            + "undocumented members."
    );
    return 1;
}

Console.WriteLine(
    $"Source lint passed: {checkedMembers} documented members, " + $"no lines over {maximumLineLength} columns."
);
return 0;

static bool IsVerificationFile(string filePath)
{
    var fileName = Path.GetFileName(filePath);
    return fileName.EndsWith("Verification.cs", StringComparison.Ordinal)
        || fileName.EndsWith("LiveVerification.cs", StringComparison.Ordinal);
}

static bool IsDocumentableMember(SyntaxNode member, string filePath)
{
    if (
        member is ClassDeclarationSyntax classNode
        && classNode.Modifiers.Any(modifier => modifier.IsKind(SyntaxKind.PartialKeyword))
        && !string.Equals(
            Path.GetFileNameWithoutExtension(filePath),
            classNode.Identifier.ValueText,
            StringComparison.Ordinal
        )
    )
    {
        return false;
    }

    return member
        is BaseTypeDeclarationSyntax
            or DelegateDeclarationSyntax
            or FieldDeclarationSyntax
            or EventFieldDeclarationSyntax
            or EventDeclarationSyntax
            or PropertyDeclarationSyntax
            or IndexerDeclarationSyntax
            or MethodDeclarationSyntax
            or ConstructorDeclarationSyntax
            or DestructorDeclarationSyntax
            or OperatorDeclarationSyntax
            or ConversionOperatorDeclarationSyntax
            or EnumMemberDeclarationSyntax;
}

static string GetDocumentation(SyntaxNode member) =>
    string.Concat(
        member
            .GetLeadingTrivia()
            .Where(trivia => trivia.IsKind(SyntaxKind.SingleLineDocumentationCommentTrivia))
            .Select(trivia => trivia.ToFullString())
    );

static void CheckMethodParameters(SyntaxNode member, string xml, string relativePath, int line, List<string> errors)
{
    if (member is not BaseMethodDeclarationSyntax method)
    {
        if (member is IndexerDeclarationSyntax indexer)
        {
            CheckParameters(indexer.ParameterList.Parameters, xml, relativePath, line, errors);
        }

        return;
    }

    CheckParameters(method.ParameterList.Parameters, xml, relativePath, line, errors);
}

static void CheckTypeParameters(SyntaxNode member, string xml, string relativePath, int line, List<string> errors)
{
    var typeParameters = member switch
    {
        TypeDeclarationSyntax type => type.TypeParameterList,
        MethodDeclarationSyntax method => method.TypeParameterList,
        DelegateDeclarationSyntax delegateDeclaration => delegateDeclaration.TypeParameterList,
        _ => null,
    };

    if (typeParameters == null)
    {
        return;
    }

    foreach (var parameter in typeParameters.Parameters)
    {
        var name = parameter.Identifier.ValueText;
        if (!Regex.IsMatch(xml, $"<typeparam\\s+name=\"{Regex.Escape(name)}\""))
        {
            errors.Add($"{relativePath}:{line} is missing documentation for type parameter '{name}'.");
        }
    }
}

static void CheckParameters(
    SeparatedSyntaxList<ParameterSyntax> parameters,
    string xml,
    string relativePath,
    int line,
    List<string> errors
)
{
    foreach (var parameter in parameters)
    {
        var name = parameter.Identifier.ValueText;
        if (!Regex.IsMatch(xml, $"<param\\s+name=\"{Regex.Escape(name)}\""))
        {
            errors.Add($"{relativePath}:{line} is missing documentation for parameter '{name}'.");
        }
    }
}

static void CheckReturnDocumentation(SyntaxNode member, string xml, string relativePath, int line, List<string> errors)
{
    var hasReturnValue = member switch
    {
        MethodDeclarationSyntax method => method.ReturnType.ToString() != "void",
        OperatorDeclarationSyntax => true,
        ConversionOperatorDeclarationSyntax => true,
        ConstructorDeclarationSyntax => false,
        DestructorDeclarationSyntax => false,
        _ => false,
    };

    if (hasReturnValue && !xml.Contains("<returns", StringComparison.Ordinal))
    {
        errors.Add($"{relativePath}:{line} is missing a <returns> description.");
    }
}

static void CheckPropertyValue(SyntaxNode member, string xml, string relativePath, int line, List<string> errors)
{
    if (member is PropertyDeclarationSyntax or IndexerDeclarationSyntax)
    {
        if (!xml.Contains("<value", StringComparison.Ordinal))
        {
            errors.Add($"{relativePath}:{line} is missing a <value> description.");
        }
    }
}
