using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using ModernFormsNext.Designing;

namespace ModernFormsNext.CodeGeneration.Reverse;

/// <summary>
/// Parses the deterministic C# designer code emitted by ModernFormsNext back into a design document.
/// </summary>
/// <remarks>
/// This parser is intentionally conservative. It recognizes the generated
/// <c>InitializeComponent</c> shape and a small set of literal assignments, but it does
/// not execute code, evaluate arbitrary expressions, or attempt to understand dynamic
/// C# constructs such as loops and conditionals.
/// </remarks>
public sealed class CSharpDesignerParser
{
    private const int MaximumSourceLength = 4 * 1024 * 1024;
    private const int MaximumSyntaxItems = 200_000;
    private const int MaximumSyntaxDepth = 256;
    private const int MaximumDiagnostics = 256;
    private readonly CSharpDesignerSyntaxReader syntaxReader = new();
    private readonly List<CSharpDesignerDiagnostic> diagnostics = [];
    private readonly Dictionary<string, FieldDefinition> fields = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DesignControlNode> nodes = new(StringComparer.Ordinal);
    private readonly List<string> nodeOrder = [];
    private readonly List<ControlAddOperation> addOperations = [];
    private readonly List<(string Name, string? Parent, int Index)> inheritedMembers = [];
    private IReadOnlyList<DesignAnimationDefinitionDescriptor> animationDefinitions = [];

    /// <summary>
    /// Parses generated C# designer source into a ModernFormsNext design document.
    /// </summary>
    /// <param name="sourceText">The C# source text to parse.</param>
    /// <param name="options">Optional parser settings.</param>
    /// <returns>The parse result, including a document when parsing produced usable model state.</returns>
    public CSharpDesignerParseResult Parse(
        string sourceText,
        CSharpDesignerParseOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(sourceText);

        options ??= new CSharpDesignerParseOptions();
        animationDefinitions = options.AnimationDefinitions ?? [];
        diagnostics.Clear();
        fields.Clear();
        nodes.Clear();
        nodeOrder.Clear();
        addOperations.Clear();
        inheritedMembers.Clear();

        if (sourceText.Length > MaximumSourceLength)
        {
            AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "The designer source exceeds the text budget.", null);
            return CreateResult(null, options);
        }
        var syntaxTree = CSharpSyntaxTree.ParseText(sourceText);
        var root = syntaxTree.GetCompilationUnitRoot();
        if (!FitsSyntaxBudget(root))
        {
            AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "The designer source exceeds the syntax budget.", null);
            return CreateResult(null, options);
        }

        foreach (var diagnostic in syntaxTree.GetDiagnostics())
        {
            if (diagnostics.Count >= MaximumDiagnostics)
            {
                AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "Further diagnostics were omitted.", null);
                return CreateResult(null, options);
            }
            var severity = diagnostic.Severity == DiagnosticSeverity.Error
                ? CSharpDesignerDiagnosticSeverity.Error
                : CSharpDesignerDiagnosticSeverity.Warning;
            var span = diagnostic.Location.GetLineSpan();
            diagnostics.Add(new CSharpDesignerDiagnostic(
                severity,
                diagnostic.GetMessage(CultureInfo.InvariantCulture),
                span.StartLinePosition.Line + 1,
                span.StartLinePosition.Character + 1,
                null,
                span.EndLinePosition.Line + 1,
                span.EndLinePosition.Character + 1));
        }

        if (diagnostics.Any(diagnostic => diagnostic.Severity == CSharpDesignerDiagnosticSeverity.Error))
            return CreateResult(null, options);

        var classDeclaration = FindDesignerClass(root, options);
        if (classDeclaration is null)
        {
            AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "No class declaration was found in the designer source.", root);
            return CreateResult(null, options);
        }

        var initializers = classDeclaration.Members
            .OfType<MethodDeclarationSyntax>()
            .Where(method => string.Equals(method.Identifier.ValueText, "InitializeComponent", StringComparison.Ordinal))
            .Take(2).ToArray();

        if (initializers is not [{ Body: { } body, ParameterList.Parameters.Count: 0 }])
        {
            AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "The designer class does not contain a block-bodied InitializeComponent method.", classDeclaration);
            return CreateResult(null, options);
        }

        ReadFields(classDeclaration);

        var document = new DesignDocument
        {
            Namespace = options.NamespaceOverride ?? ReadNamespace(classDeclaration),
            ClassName = options.ClassNameOverride ?? classDeclaration.Identifier.ValueText,
            FormName = options.FormNameOverride ?? classDeclaration.Identifier.ValueText,
            RootKind = options.RootKind,
            Size = options.DefaultFormSize
        };

        var formNameAssigned = !string.IsNullOrWhiteSpace(options.FormNameOverride);
        ReadInheritanceMetadata(classDeclaration, document);

        foreach (var statement in body.Statements)
            ProcessStatement(statement, document, ref formNameAssigned);

        if (document.RootKind == DesignRootKind.Form && document.BaseTypeName is null &&
            document.Properties.TryGetValue("Text", out var title) &&
            title is { Kind: DesignPropertyValueKind.String, Value: string text } && text == document.FormName)
            document.Properties.Remove("Text");

        BuildHierarchy(document);

        foreach (var error in new DesignDocumentValidator().ValidateStructure(document).Errors)
            AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, error, null);

        if (string.IsNullOrWhiteSpace(document.FormName))
            document.FormName = document.ClassName;

        return CreateResult(document, options);
    }

    private static bool FitsSyntaxBudget(SyntaxNode root)
    {
        var pending = new Stack<(SyntaxNodeOrToken Item, int Depth)>();
        pending.Push((root, 0));
        int budget = MaximumSyntaxItems;
        while (pending.TryPop(out var entry))
        {
            if (--budget < 0 || entry.Depth > MaximumSyntaxDepth) return false;
            var children = entry.Item.ChildNodesAndTokens();
            if (children.Count > budget - pending.Count) return false;
            for (int i = children.Count - 1; i >= 0; i--)
                pending.Push((children[i], entry.Depth + 1));
        }
        return true;
    }

    private void ReadInheritanceMetadata(ClassDeclarationSyntax declaration, DesignDocument document)
    {
        foreach (var trivia in declaration.GetLeadingTrivia())
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)) continue;
            var text = trivia.ToString();
            if (text.StartsWith("// MFN-Base: ", StringComparison.Ordinal))
            {
                if (document.BaseTypeName is not null)
                    AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "Duplicate inheritance base metadata.", declaration);
                document.BaseTypeName = text["// MFN-Base: ".Length..];
            }
            else if (text.StartsWith("// MFN-Viewport: ", StringComparison.Ordinal))
            {
                var parts = text["// MFN-Viewport: ".Length..].Split(',');
                if (parts.Length != 2 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int width)
                    || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int height))
                    AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "Invalid inheritance viewport metadata.", declaration);
                else document.Size = new(width, height);
            }
            else if (text.StartsWith("// MFN-Inherited: ", StringComparison.Ordinal))
            {
                var parts = text["// MFN-Inherited: ".Length..].Split('|');
                if (parts.Length != 5 || inheritedMembers.Count >= DesignDocumentValidator.MaximumNodeCount
                    || !DesignDocumentValidator.IsValidCSharpIdentifier(parts[2])
                    || parts[3] != "-" && !DesignDocumentValidator.IsValidCSharpIdentifier(parts[3])
                    || !int.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out int index)
                    || index >= DesignDocumentValidator.MaximumNodeCount
                    || nodes.ContainsKey(parts[2]) || fields.ContainsKey(parts[2]))
                {
                    AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "Invalid or duplicate inherited member metadata.", declaration);
                    continue;
                }
                var node = EnsureNode(parts[2], parts[1], DesignerMemberVisibility.None, declaration);
                node.InheritedFrom = parts[0];
                node.Bounds = default;
                inheritedMembers.Add((parts[2], parts[3] == "-" ? null : parts[3], index));
            }
        }
    }

    private static ClassDeclarationSyntax? FindDesignerClass(
        CompilationUnitSyntax root,
        CSharpDesignerParseOptions options)
    {
        var classes = root.DescendantNodes().OfType<ClassDeclarationSyntax>().ToArray();

        if (!string.IsNullOrWhiteSpace(options.ClassNameOverride))
        {
            return classes.FirstOrDefault(type => string.Equals(type.Identifier.ValueText, options.ClassNameOverride, StringComparison.Ordinal))
                ?? classes.FirstOrDefault();
        }

        return classes.FirstOrDefault(type => type.Modifiers.Any(SyntaxKind.PartialKeyword))
            ?? classes.FirstOrDefault();
    }

    private static string ReadNamespace(ClassDeclarationSyntax classDeclaration)
    {
        for (SyntaxNode? node = classDeclaration.Parent; node is not null; node = node.Parent)
        {
            if (node is FileScopedNamespaceDeclarationSyntax fileScopedNamespace)
                return fileScopedNamespace.Name.ToString();

            if (node is NamespaceDeclarationSyntax namespaceDeclaration)
                return namespaceDeclaration.Name.ToString();
        }

        return string.Empty;
    }

    private void ReadFields(ClassDeclarationSyntax classDeclaration)
    {
        foreach (var field in classDeclaration.Members.OfType<FieldDeclarationSyntax>())
        {
            var typeName = field.Declaration.Type.ToString();
            var visibility = ReadMemberVisibility(field.Modifiers);

            foreach (var variable in field.Declaration.Variables)
            {
                fields[variable.Identifier.ValueText] = new FieldDefinition(typeName, visibility);
            }
        }
    }

    private static DesignerMemberVisibility ReadMemberVisibility(SyntaxTokenList modifiers)
    {
        if (modifiers.Any(SyntaxKind.PublicKeyword))
            return DesignerMemberVisibility.Public;
        if (modifiers.Any(SyntaxKind.InternalKeyword))
            return DesignerMemberVisibility.Internal;
        if (modifiers.Any(SyntaxKind.ProtectedKeyword))
            return DesignerMemberVisibility.Protected;

        return DesignerMemberVisibility.Private;
    }

    private void ProcessStatement(StatementSyntax statement, DesignDocument document, ref bool formNameAssigned)
    {
        switch (statement)
        {
            case LocalDeclarationStatementSyntax localDeclaration:
                ProcessLocalDeclaration(localDeclaration);
                break;

            case ExpressionStatementSyntax { Expression: AssignmentExpressionSyntax assignment }:
                ProcessAssignment(assignment, document, ref formNameAssigned);
                break;

            case ExpressionStatementSyntax { Expression: InvocationExpressionSyntax invocation }:
                ProcessInvocation(invocation, document);
                break;

            case EmptyStatementSyntax:
                break;

            default:
                AddUnsupported(
                    statement,
                    "Unsupported statement in InitializeComponent. Reverse sync only understands literal generated initialization statements.");
                break;
        }
    }

    private void ProcessLocalDeclaration(LocalDeclarationStatementSyntax localDeclaration)
    {
        foreach (var variable in localDeclaration.Declaration.Variables)
        {
            if (TryReadObjectCreationType(variable.Initializer?.Value, out var typeName))
            {
                var declaredType = localDeclaration.Declaration.Type is IdentifierNameSyntax { Identifier.ValueText: "var" }
                    || DesignPageContainers.IsPage(typeName)
                    ? typeName
                    : localDeclaration.Declaration.Type.ToString();

                EnsureNode(variable.Identifier.ValueText, declaredType, DesignerMemberVisibility.None, variable);
                ReadControlConstructor(variable.Identifier.ValueText, variable.Initializer!.Value, variable);
                continue;
            }

            AddUnsupported(localDeclaration, "Unsupported local declaration in InitializeComponent.");
        }
    }

    private void ProcessAssignment(
        AssignmentExpressionSyntax assignment,
        DesignDocument document,
        ref bool formNameAssigned)
    {
        if (assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
        {
            if (TryReadObjectCreationType(assignment.Right, out var createdType)
                && syntaxReader.GetObjectReferenceName(assignment.Left) is { } createdName
                && fields.TryGetValue(createdName, out var field))
            {
                EnsureNode(createdName, createdType, field.Visibility, assignment);
                ReadControlConstructor(createdName, assignment.Right, assignment);
                return;
            }

            // Object-valued properties such as this.Size and control.Bounds also use a `new ...`
            // expression. Only declared designer fields represent control construction; all other
            // targets must continue to property parsing so form geometry survives reverse sync.

            if (TryReadPropertyAccess(assignment.Left, out var ownerName, out var propertyPath))
            {
                ProcessPropertyAssignment(ownerName, propertyPath, assignment.Right, document, assignment, ref formNameAssigned);
                return;
            }
        }

        if (assignment.IsKind(SyntaxKind.AddAssignmentExpression)
            && TryReadPropertyAccess(assignment.Left, out var eventOwnerName, out var eventName))
        {
            ProcessEventSubscription(eventOwnerName, eventName, assignment.Right, document, assignment);
            return;
        }

        AddUnsupported(assignment, "Unsupported assignment in InitializeComponent.");
    }

    private void ProcessInvocation(InvocationExpressionSyntax invocation, DesignDocument document)
    {
        if (invocation.Expression is MemberAccessExpressionSyntax { Name.Identifier.ValueText: "ApplyImage" } call
            && call.Expression.WithoutTrivia().ToString() == "global::ModernFormsNext.Drawing.ProjectAssets")
        {
            var arguments = invocation.ArgumentList.Arguments;
            if (arguments.Count == 3 && arguments.All(argument => argument.NameColon is null && argument.RefKindKeyword.RawKind == 0)
                && syntaxReader.GetObjectReferenceName(arguments[0].Expression) is { } controlName
                && nodes.TryGetValue(controlName, out var control)
                && Drawing.ProjectAssetPath.IsImageControl(control.TypeName)
                && arguments[1].Expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
                && Drawing.ProjectAssetPath.IsValidId(literal.Token.ValueText)
                && arguments[2].Expression is MemberAccessExpressionSyntax
                {
                    Expression: TypeOfExpressionSyntax { Type: IdentifierNameSyntax owner },
                    Name.Identifier.ValueText: "Assembly"
                }
                && owner.Identifier.ValueText == document.ClassName
                && control.Properties.TryAdd(Drawing.ProjectAssetPath.ImageProperty,
                    DesignPropertyValue.FromString(literal.Token.ValueText)))
                return;

            AddUnsupported(invocation, "Expected a portable project image and the declaring type's assembly.");
            return;
        }

        if (TryReadTableCall(invocation)) return;

        if (TryProcessInteractionEffectAdd(invocation, document) || TryProcessVisualStateTransitionAdd(invocation, document))
            return;

        if (TryReadControlsAdd(invocation, out var parentName, out var childName, out var member))
        {
            addOperations.Add(new ControlAddOperation(parentName, childName, invocation, member));
            return;
        }

        AddUnsupported(invocation, "Unsupported method call in InitializeComponent.");
    }

    private bool TryReadTableCall(InvocationExpressionSyntax invocation)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax call) return false;
        var args = invocation.ArgumentList.Arguments;
        if (args.Any(a => a.NameColon is not null || a.RefKindKeyword.RawKind != 0)) return false;
        string method = call.Name.Identifier.ValueText;
        if (method is "SetColumn" or "SetRow" or "SetColumnSpan" or "SetRowSpan"
            && syntaxReader.GetObjectReferenceName(call.Expression) is { } parent
            && nodes.TryGetValue(parent, out var table) && IsType(table.TypeName, "TableLayoutPanel")
            && args.Count == 2 && syntaxReader.GetObjectReferenceName(args[0].Expression) is { } child
            && nodes.TryGetValue(child, out var node)
            && args[1].Expression is LiteralExpressionSyntax { Token.Value: int index }
            && index >= (method.EndsWith("Span", StringComparison.Ordinal) ? 1 : 0))
            return node.Properties.TryAdd("Table" + method[3..], DesignPropertyValue.FromInt32(index));

        if (method != "Add" || call.Expression is not MemberAccessExpressionSyntax collection
            || collection.Name.Identifier.ValueText is not ("ColumnStyles" or "RowStyles")
            || syntaxReader.GetObjectReferenceName(collection.Expression) is not { } owner
            || !nodes.TryGetValue(owner, out var target) || !IsType(target.TypeName, "TableLayoutPanel")
            || args.Count != 1 || args[0].Expression is not ObjectCreationExpressionSyntax { Initializer: null } creation)
            return false;

        string key = collection.Name.Identifier.ValueText;
        if (creation.Type.ToString() != "global::ModernFormsNext." + key[..^1]
            || creation.ArgumentList?.Arguments is not [var mode, var size, var min, var max]
            || creation.ArgumentList.Arguments.Any(a => a.NameColon is not null || a.RefKindKeyword.RawKind != 0)
            || mode.Expression is not MemberAccessExpressionSyntax policy
            || policy.Expression.ToString() != "global::ModernFormsNext.SizeType"
            || size.Expression is not LiteralExpressionSyntax { Token.Value: float declaration }
            || min.Expression is not LiteralExpressionSyntax { Token.Value: float minimum }
            || !(max.Expression.IsKind(SyntaxKind.NullLiteralExpression)
                || max.Expression is LiteralExpressionSyntax { Token.Value: float }))
            return false;

        var track = new TableTrackDesignValue(policy.Name.Identifier.ValueText, declaration, minimum,
            max.Expression is LiteralExpressionSyntax literal ? (float?)literal.Token.Value : null);
        string text = track.ToString();
        if (!TableTrackDesignValue.TryRead(text, out _)) return false;
        if (target.Properties.TryGetValue(key, out var existing)) text = existing.Value + ";" + text;
        target.Properties[key] = DesignPropertyValue.FromString(text);
        return true;
    }

    private void ReadControlConstructor(string name, ExpressionSyntax expression, SyntaxNode syntax)
    {
        if (expression is not ObjectCreationExpressionSyntax creation) return;
        var arguments = creation.ArgumentList?.Arguments ?? default;
        if (creation.Initializer is null && arguments.Count == 0) return;
        if (creation.Initializer is null && DesignPageContainers.IsType(nodes[name].TypeName, "NavigationPage") &&
            arguments.Count == 1 && arguments[0].NameColon is null && arguments[0].RefKindKeyword.RawKind == 0 &&
            syntaxReader.GetObjectReferenceName(arguments[0].Expression) is { } child &&
            nodes.TryGetValue(child, out var root) && DesignPageContainers.IsPage(root.TypeName))
        {
            addOperations.Add(new ControlAddOperation(name, child, syntax, "RootPage"));
            return;
        }
        AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error,
            "Designer control construction requires an empty constructor or NavigationPage with one declared known page; executable arguments and object initializers are unsupported.",
            syntax, GetDiagnosticExcerpt(syntax));
    }

    private bool TryProcessInteractionEffectAdd(InvocationExpressionSyntax invocation, DesignDocument document)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax addAccess
            || !string.Equals(addAccess.Name.Identifier.ValueText, "Add", StringComparison.Ordinal)
            || addAccess.Expression is not MemberAccessExpressionSyntax effectsAccess
            || !string.Equals(effectsAccess.Name.Identifier.ValueText, InteractionEffectDesignValue.PropertyName, StringComparison.Ordinal)
            || invocation.ArgumentList.Arguments.Count != 1)
        {
            return false;
        }

        string? ownerName = effectsAccess.Expression is ThisExpressionSyntax
            ? "this"
            : syntaxReader.GetObjectReferenceName(effectsAccess.Expression);
        if (string.IsNullOrWhiteSpace(ownerName))
            return true;

        IDictionary<string, DesignPropertyValue> properties;
        if (string.Equals(ownerName, "this", StringComparison.Ordinal))
            properties = document.Properties;
        else
        {
            if (!TryGetNode(ownerName, invocation, out DesignControlNode node))
                return true;
            properties = node.Properties;
        }

        ArgumentSyntax argument = invocation.ArgumentList.Arguments[0];
        if (argument.Expression is ObjectCreationExpressionSyntax recipeCreation
            && recipeCreation.Type.WithoutTrivia().ToString() == AnimationRecipeDesignValue.EffectTypeName)
        {
            if ((ownerName != "this" || document.RootKind == DesignRootKind.UserControl)
                && argument.NameColon is null && argument.RefKindKeyword.RawKind == 0
                && recipeCreation.Initializer is null
                && recipeCreation.ArgumentList?.Arguments is [{ NameColon: null, RefKindKeyword.RawKind: 0,
                    Expression: LiteralExpressionSyntax literal }]
                && literal.IsKind(SyntaxKind.StringLiteralExpression)
                && AnimationRecipeDesignValue.TryValidate(literal.Token.ValueText, out _)
                && properties.TryAdd(AnimationRecipeDesignValue.PropertyName, DesignPropertyValue.FromString(literal.Token.ValueText)))
            {
                return true;
            }
            AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error,
                "Expected one supported animation recipe as a string literal on this control.",
                invocation, GetDiagnosticExcerpt(invocation));
            return true;
        }

        if (!TryReadInteractionEffect(argument.Expression, out DesignPropertyValue effect))
        {
            AddUnsupported(invocation, $"Unsupported interaction effect initializer for '{ownerName}'.");
            return true;
        }

        properties.TryGetValue(InteractionEffectDesignValue.PropertyName, out DesignPropertyValue? existing);
        if (!InteractionEffectDesignValue.TryRead(existing, out IReadOnlyList<DesignPropertyValue> effects, out string? error))
        {
            AddUnsupported(invocation, $"Cannot append interaction effect for '{ownerName}': {error}");
            return true;
        }

        properties[InteractionEffectDesignValue.PropertyName] =
            InteractionEffectDesignValue.Create(effects.Append(effect));
        return true;
    }

    private bool TryReadInteractionEffect(ExpressionSyntax expression, out DesignPropertyValue effect)
    {
        effect = null!;
        if (expression is not ObjectCreationExpressionSyntax objectCreation
            || objectCreation.Initializer is null)
        {
            return false;
        }

        string typeName = objectCreation.Type.ToString();
        DesignAnimationDefinitionDescriptor? descriptor = FindEffectDescriptor(typeName);
        if (descriptor is null)
            return false;
        var byRuntimeName = descriptor.Properties.ToDictionary(item => item.RuntimePropertyName, StringComparer.Ordinal);

        var properties = new SortedDictionary<string, DesignPropertyValue>(StringComparer.Ordinal);
        foreach (ExpressionSyntax initializer in objectCreation.Initializer.Expressions)
        {
            if (initializer is not AssignmentExpressionSyntax assignment
                || !assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
            {
                return false;
            }

            string propertyName = assignment.Left switch
            {
                IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
                MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
                _ => string.Empty
            };
            if (string.IsNullOrWhiteSpace(propertyName)
                || !byRuntimeName.TryGetValue(propertyName, out DesignAnimationPropertyDescriptor? property))
                return false;
            if (property.Kind == DesignAnimationPropertyKind.ColorArgb)
            {
                if (!TryReadColorArgb(assignment.Right, out int argb))
                    return false;
                if (!properties.TryAdd(property.Name, DesignPropertyValue.FromInt32(argb)))
                    return false;
                continue;
            }
            if (property.Kind == DesignAnimationPropertyKind.TimeSpan)
            {
                if (!TryReadTimeSpanMilliseconds(assignment.Right, out double milliseconds)
                    || !IsAnimationNumberInRange(property, milliseconds))
                    return false;
                if (!properties.TryAdd(property.Name, DesignPropertyValue.FromDouble(milliseconds)))
                    return false;
                continue;
            }
            if (property.Kind == DesignAnimationPropertyKind.Easing)
            {
                if (!TryReadKnownEasing(assignment.Right, out string easing)
                    || !properties.TryAdd(property.Name, DesignPropertyValue.FromString(easing)))
                    return false;
                continue;
            }

            if (!TryReadDesignerValue(assignment.Right, out DesignPropertyValue value)
                || !IsAnimationValueCompatible(property, value))
                return false;
            if (!properties.TryAdd(property.Name, value))
                return false;
        }

        effect = DesignPropertyValue.FromStructuredObject(descriptor.TypeName, properties);
        return true;
    }

    private static bool IsAnimationValueCompatible(
        DesignAnimationPropertyDescriptor property,
        DesignPropertyValue value)
        => property.Kind switch
        {
            DesignAnimationPropertyKind.Boolean => value.Kind == DesignPropertyValueKind.Boolean,
            DesignAnimationPropertyKind.Int32 => value.Kind == DesignPropertyValueKind.Int32
                && IsAnimationNumberInRange(property, Convert.ToDouble(value.Value, CultureInfo.InvariantCulture)),
            DesignAnimationPropertyKind.Number => value.Kind is DesignPropertyValueKind.Int32 or DesignPropertyValueKind.Double
                && IsAnimationNumberInRange(property, Convert.ToDouble(value.Value, CultureInfo.InvariantCulture))
                && IsRepresentableRuntimeNumber(property, Convert.ToDouble(value.Value, CultureInfo.InvariantCulture)),
            DesignAnimationPropertyKind.Enum => value.Kind == DesignPropertyValueKind.Enum
                && IsExpectedEnumType(value.EnumTypeName, property.EnumTypeName)
                && property.EnumMembers.Contains(value.GetString(), StringComparer.Ordinal),
            DesignAnimationPropertyKind.String => value.Kind == DesignPropertyValueKind.String,
            _ => false
        };

    private static bool IsAnimationNumberInRange(
        DesignAnimationPropertyDescriptor property,
        double number)
        => double.IsFinite(number) && number >= property.Minimum && number <= property.Maximum;

    private static bool IsRepresentableRuntimeNumber(
        DesignAnimationPropertyDescriptor property,
        double number)
    {
        if (property.RuntimeTypeName?.Split('.').Last() is not ("float" or "Single"))
            return true;
        float single = (float)number;
        return float.IsFinite(single) && (single != 0f || number == 0d);
    }

    private static bool IsExpectedEnumType(string? actual, string? expected)
    {
        string normalizedActual = (actual ?? string.Empty).Replace("global::", string.Empty, StringComparison.Ordinal);
        string normalizedExpected = (expected ?? string.Empty).Replace("global::", string.Empty, StringComparison.Ordinal);
        return string.Equals(normalizedActual, normalizedExpected, StringComparison.Ordinal)
            || string.Equals(normalizedActual, normalizedExpected.Split('.').Last(), StringComparison.Ordinal);
    }

    private DesignAnimationDefinitionDescriptor? FindEffectDescriptor(string typeName)
    {
        string normalized = typeName.Replace("global::", string.Empty, StringComparison.Ordinal);
        return BuiltInAnimationDefinitionCatalog.Definitions.Concat(animationDefinitions)
            .FirstOrDefault(item => item.Kind == DesignAnimationDefinitionKind.InteractionEffect
                && (string.Equals(item.TypeName, normalized, StringComparison.Ordinal)
                    || item.IsBuiltIn && string.Equals(item.TypeName.Split('.').Last(), normalized, StringComparison.Ordinal)));
    }

    private static bool TryReadKnownEasing(ExpressionSyntax expression, out string easing)
    {
        easing = expression is MemberAccessExpressionSyntax member
            ? member.Name.Identifier.ValueText
            : string.Empty;
        return expression is MemberAccessExpressionSyntax easingMember
            && IsTypeReference(easingMember.Expression, "Easings", "ModernFormsNext.Animations.Easings")
            && KnownEasingDesignValue.IsKnown(easing);
    }

    private bool TryProcessVisualStateTransitionAdd(InvocationExpressionSyntax invocation, DesignDocument document)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax addAccess
            || !string.Equals(addAccess.Name.Identifier.ValueText, "Add", StringComparison.Ordinal)
            || addAccess.Expression is not MemberAccessExpressionSyntax collectionAccess
            || !string.Equals(collectionAccess.Name.Identifier.ValueText, VisualStateTransitionDesignValue.PropertyName, StringComparison.Ordinal)
            || invocation.ArgumentList.Arguments.Count != 3)
            return false;

        string? ownerName = collectionAccess.Expression is ThisExpressionSyntax
            ? "this"
            : syntaxReader.GetObjectReferenceName(collectionAccess.Expression);
        if (string.IsNullOrWhiteSpace(ownerName))
            return true;
        if (!TryReadVisualState(invocation.ArgumentList.Arguments[0].Expression, out string from)
            || !TryReadVisualState(invocation.ArgumentList.Arguments[1].Expression, out string to)
            || !TryReadVisualStateTransition(invocation.ArgumentList.Arguments[2].Expression,
                out double duration, out string easing, out string colorSpace, out bool extended))
        {
            AddUnsupported(invocation, $"Unsupported visual-state transition initializer for '{ownerName}'.");
            return true;
        }

        IDictionary<string, DesignPropertyValue> properties;
        if (string.Equals(ownerName, "this", StringComparison.Ordinal))
            properties = document.Properties;
        else
        {
            if (!TryGetNode(ownerName, invocation, out DesignControlNode node))
                return true;
            properties = node.Properties;
        }
        properties.TryGetValue(VisualStateTransitionDesignValue.PropertyName, out var existing);
        if (!VisualStateTransitionDesignValue.TryRead(existing, out var transitions, out string? error))
        {
            AddUnsupported(invocation, $"Cannot append visual-state transition for '{ownerName}': {error}");
            return true;
        }
        try
        {
            properties[VisualStateTransitionDesignValue.PropertyName] = VisualStateTransitionDesignValue.Create(
                transitions.Append(new DesignVisualStateTransition(from, to, duration, easing)
                    { BrushColorSpace = colorSpace, EnableExtendedBrushMorphing = extended }));
        }
        catch (ArgumentException exception)
        {
            AddUnsupported(invocation, exception.Message);
        }
        return true;
    }

    private static bool TryReadVisualState(ExpressionSyntax expression, out string state)
    {
        state = expression is MemberAccessExpressionSyntax member ? member.Name.Identifier.ValueText : string.Empty;
        return expression is MemberAccessExpressionSyntax stateMember
            && IsTypeReference(stateMember.Expression, "VisualState", "ModernFormsNext.Animations.VisualState")
            && state is "Normal" or "Hover" or "Pressed" or "Disabled" or "Focused";
    }

    private static bool TryReadVisualStateTransition(
        ExpressionSyntax expression,
        out double duration,
        out string easing,
        out string colorSpace,
        out bool extended)
    {
        duration = 150d;
        easing = "CubicOut";
        colorSpace = "Srgb";
        extended = false;
        if (expression is not ObjectCreationExpressionSyntax creation
            || !IsTypeReference(creation.Type, "VisualStateTransition", "ModernFormsNext.Animations.VisualStateTransition")
            || creation.ArgumentList?.Arguments.Count > 0
            || creation.Initializer is null)
            return false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (ExpressionSyntax item in creation.Initializer.Expressions)
        {
            if (item is not AssignmentExpressionSyntax assignment)
                return false;
            string name = assignment.Left.ToString();
            if (!seen.Add(name))
                return false;
            if (name == "Duration" && !TryReadTimeSpanMilliseconds(assignment.Right, out duration))
                return false;
            if (name == "Easing" && !TryReadKnownEasing(assignment.Right, out easing))
                return false;
            if (name == "BrushInterpolation" && !TryReadBrushInterpolation(assignment.Right, out colorSpace, out extended))
                return false;
            if (name is not ("Duration" or "Easing" or "BrushInterpolation"))
                return false;
        }
        return true;
    }

    private static bool TryReadBrushInterpolation(ExpressionSyntax expression, out string colorSpace, out bool extended)
    {
        colorSpace = "Srgb";
        extended = false;
        // Admit a closed initializer only. Preview never constructs caller-selected types or evaluates code.
        if (expression is not ObjectCreationExpressionSyntax creation
            || !IsTypeReference(creation.Type, "BrushInterpolationOptions", "ModernFormsNext.Animations.BrushInterpolationOptions")
            || creation.ArgumentList?.Arguments.Count > 0 || creation.Initializer is null
            || creation.Initializer.Expressions.Count > 2)
            return false;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in creation.Initializer.Expressions)
        {
            if (item is not AssignmentExpressionSyntax assignment || !seen.Add(assignment.Left.ToString()))
                return false;
            switch (assignment.Left.ToString())
            {
                case "ColorSpace" when assignment.Right is MemberAccessExpressionSyntax member
                    && IsTypeReference(member.Expression, "ColorInterpolationSpace", "ModernFormsNext.Animations.ColorInterpolationSpace")
                    && member.Name.Identifier.ValueText is "Srgb" or "LinearSrgb":
                    colorSpace = member.Name.Identifier.ValueText;
                    break;
                case "EnableExtendedMorphing" when assignment.Right.IsKind(SyntaxKind.TrueLiteralExpression):
                    extended = true;
                    break;
                case "EnableExtendedMorphing" when assignment.Right.IsKind(SyntaxKind.FalseLiteralExpression):
                    extended = false;
                    break;
                default:
                    return false;
            }
        }
        return true;
    }

    private static bool TryReadTimeSpanMilliseconds(ExpressionSyntax expression, out double milliseconds)
    {
        milliseconds = 0d;
        return expression is InvocationExpressionSyntax invocation
            && invocation.Expression is MemberAccessExpressionSyntax member
            && string.Equals(member.Name.Identifier.ValueText, "FromMilliseconds", StringComparison.Ordinal)
            && IsTypeReference(member.Expression, "TimeSpan", "System.TimeSpan")
            && invocation.ArgumentList.Arguments.Count == 1
            && TryReadDouble(invocation.ArgumentList.Arguments[0].Expression, out milliseconds)
            && double.IsFinite(milliseconds)
            && milliseconds >= 0d;
    }

    private static bool TryReadColorArgb(ExpressionSyntax expression, out int argb)
    {
        argb = 0;
        if (expression is not InvocationExpressionSyntax invocation
            || invocation.Expression is not MemberAccessExpressionSyntax member
            || !string.Equals(member.Name.Identifier.ValueText, "FromArgb", StringComparison.Ordinal)
            || !IsTypeReference(member.Expression, "Color", "System.Drawing.Color")
            || invocation.ArgumentList.Arguments.Count != 4)
        {
            return false;
        }

        var channels = new int[4];
        for (int index = 0; index < channels.Length; index++)
        {
            if (!TryReadInt32(invocation.ArgumentList.Arguments[index].Expression, out channels[index])
                || channels[index] is < 0 or > 255)
            {
                return false;
            }
        }

        argb = unchecked((int)(((uint)channels[0] << 24)
            | ((uint)channels[1] << 16)
            | ((uint)channels[2] << 8)
            | (uint)channels[3]));
        return true;
    }

    private void ProcessPropertyAssignment(
        string? ownerName,
        string propertyPath,
        ExpressionSyntax valueExpression,
        DesignDocument document,
        SyntaxNode syntax,
        ref bool formNameAssigned)
    {
        if (ownerName is null)
        {
            ProcessFormPropertyAssignment(propertyPath, valueExpression, document, syntax, ref formNameAssigned);
            return;
        }

        if (!TryGetNode(ownerName, syntax, out var node))
            return;

        // Recognize only data-only references to declared children in known framework slots.
        // A method call, property getter or factory is source code, never a preview operation.
        if (DesignPageContainers.IsType(node.TypeName, "PageHost") && propertyPath == "Page" ||
            DesignPageContainers.IsType(node.TypeName, "ContentPage") && propertyPath == "Content" ||
            DesignPageContainers.IsType(node.TypeName, "FlyoutPage") && propertyPath is "Flyout" or "Detail")
        {
            bool assigned = addOperations.Any(operation => operation.ParentName == ownerName && operation.Member == propertyPath);
            if (assigned)
            {
                AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "Repeated or clearing authored page assignments cannot be represented without losing source behavior.", syntax, GetDiagnosticExcerpt(syntax));
                return;
            }
            if (valueExpression.IsKind(SyntaxKind.NullLiteralExpression)) return;
            var childName = syntaxReader.GetObjectReferenceName(valueExpression);
            if (childName is not null && nodes.ContainsKey(childName))
                addOperations.Add(new ControlAddOperation(ownerName, childName, syntax, propertyPath));
            else
                AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error,
                    $"{node.TypeName}.{propertyPath} requires a declared authored child reference, not executable source.", syntax);
            return;
        }

        // Page.Title aliases Text at runtime. Keep source assignment order by storing
        // one canonical key, rather than sorting the two aliases into a different order.
        if (DesignPageContainers.IsPage(node.TypeName) && propertyPath is "Text" or "Title")
            propertyPath = "Title";
        switch (propertyPath)
        {
            case "Name":
                if (TryReadString(valueExpression, out var name) && !string.IsNullOrWhiteSpace(name))
                    node.Name = name;
                else
                    AddUnsupported(valueExpression, $"Unsupported Name assignment for '{ownerName}'.");
                break;

            case "Bounds":
                if (TryReadBounds(valueExpression, out var bounds))
                {
                    node.Bounds = bounds;
                    if (node.IsInherited) node.InheritedBounds = bounds;
                }
                else
                    AddUnsupported(valueExpression, $"Unsupported Bounds assignment for '{ownerName}'.");
                break;

            case "Location":
                if (TryReadPoint(valueExpression, out var x, out var y))
                    node.Bounds = node.Bounds with { X = x, Y = y };
                else
                    AddUnsupported(valueExpression, $"Unsupported Location assignment for '{ownerName}'.");
                break;

            case "Size":
                if (TryReadSize(valueExpression, out var width, out var height))
                    node.Bounds = node.Bounds with { Width = width, Height = height };
                else
                    AddUnsupported(valueExpression, $"Unsupported Size assignment for '{ownerName}'.");
                break;

            default:
                if (propertyPath == LayoutTransitionDesignValue.PropertyName
                    && TryReadLayoutTransition(valueExpression, out var layoutTransition))
                    node.Properties[propertyPath] = layoutTransition;
                else if (TryReadDesignerValue(valueExpression, out var value))
                    node.Properties[propertyPath] = value;
                else
                    AddUnsupported(valueExpression, $"Unsupported value assigned to '{ownerName}.{propertyPath}'.");
                break;
        }
    }

    private void ProcessFormPropertyAssignment(
        string propertyPath,
        ExpressionSyntax valueExpression,
        DesignDocument document,
        SyntaxNode syntax,
        ref bool formNameAssigned)
    {
        if (document.BaseTypeName is not null && propertyPath is "Name" or "Text")
        {
            if (TryReadDesignerValue(valueExpression, out var inheritedValue))
                document.Properties[propertyPath] = inheritedValue;
            else
                AddUnsupported(syntax, "Unsupported inherited root property assignment.");
            return;
        }
        switch (propertyPath)
        {
            case "Name":
                if (TryReadString(valueExpression, out var name) && !string.IsNullOrWhiteSpace(name))
                {
                    document.FormName = name;
                    formNameAssigned = true;
                }
                else
                {
                    AddUnsupported(valueExpression, "Unsupported form Name assignment.");
                }

                break;

            case "Text":
                if (TryReadString(valueExpression, out var text) && text is not null)
                {
                    if (document.RootKind == DesignRootKind.Form && !formNameAssigned &&
                        !string.IsNullOrWhiteSpace(text))
                        document.FormName = text;
                    document.Properties[propertyPath] = DesignPropertyValue.FromString(text);
                }
                else
                    AddUnsupported(valueExpression, "Unsupported design root Text assignment.");

                break;

            // Form documents canonically use ClientSize while UserControl documents use Size.
            // Accept both spellings so older generated files remain importable.
            case "Size":
            case "ClientSize":
                if (TryReadSize(valueExpression, out var width, out var height))
                {
                    document.Size = new DesignSize(width, height);
                    if (document.BaseTypeName is not null) document.InheritedSize = document.Size;
                }
                else
                    AddUnsupported(valueExpression, $"Unsupported form {propertyPath} assignment.");
                break;

            default:
                if (propertyPath == LayoutTransitionDesignValue.PropertyName
                    && TryReadLayoutTransition(valueExpression, out var layoutTransition))
                    document.Properties[propertyPath] = layoutTransition;
                else if (TryReadDesignerValue(valueExpression, out var value))
                    document.Properties[propertyPath] = value;
                else
                    AddUnsupported(syntax, $"Unsupported design root property assignment '{propertyPath}'.");
                break;
        }
    }

    private static bool TryReadLayoutTransition(ExpressionSyntax expression, out DesignPropertyValue value)
    {
        bool enabled = true;
        bool applyToDescendants = false;
        double duration = 250d;
        string easing = "EaseOut";
        value = null!;
        if (expression is not ObjectCreationExpressionSyntax creation
            || !IsTypeReference(creation.Type, "LayoutTransition", "ModernFormsNext.Animations.LayoutTransition")
            || creation.Initializer is null)
            return false;
        foreach (ExpressionSyntax item in creation.Initializer.Expressions)
        {
            if (item is not AssignmentExpressionSyntax assignment)
                return false;
            string name = assignment.Left.ToString();
            if (name == "Enabled" && !TryReadBoolean(assignment.Right, out enabled))
                return false;
            if (name == "ApplyToDescendants" && !TryReadBoolean(assignment.Right, out applyToDescendants))
                return false;
            if (name == "Duration" && !TryReadTimeSpanMilliseconds(assignment.Right, out duration))
                return false;
            if (name == "Easing" && !TryReadKnownEasing(assignment.Right, out easing))
                return false;
            if (name is not ("Enabled" or "Duration" or "Easing" or "ApplyToDescendants"))
                return false;
        }
        value = LayoutTransitionDesignValue.Create(enabled, duration, easing, applyToDescendants);
        return true;
    }

    private static bool IsTypeReference(SyntaxNode syntax, string shortName, string fullName)
    {
        string value = syntax.ToString().Replace("global::", string.Empty, StringComparison.Ordinal);
        return string.Equals(value, shortName, StringComparison.Ordinal)
            || string.Equals(value, fullName, StringComparison.Ordinal);
    }

    private void ProcessEventSubscription(
        string? ownerName,
        string eventName,
        ExpressionSyntax handlerExpression,
        DesignDocument document,
        SyntaxNode syntax)
    {
        if (syntaxReader.GetObjectReferenceName(handlerExpression) is not { } handlerName)
        {
            AddUnsupported(handlerExpression, $"Unsupported event handler expression for '{eventName}'.");
            return;
        }

        if (ownerName is null)
        {
            document.Events[eventName] = handlerName;
            return;
        }

        if (TryGetNode(ownerName, syntax, out var node))
            node.Events[eventName] = handlerName;
    }

    private DesignControlNode EnsureNode(
        string variableName,
        string typeName,
        DesignerMemberVisibility visibility,
        SyntaxNode syntax)
    {
        if (nodes.TryGetValue(variableName, out var existing))
        {
            if (!string.Equals(existing.TypeName, typeName, StringComparison.Ordinal))
            {
                AddDiagnostic(
                    CSharpDesignerDiagnosticSeverity.Warning,
                    $"Control '{variableName}' was created more than once with different types. Keeping '{existing.TypeName}'.",
                    syntax);
            }

            return existing;
        }

        var node = new DesignControlNode
        {
            TypeName = typeName,
            Name = variableName,
            Bounds = new DesignBounds(0, 0, 75, 23),
            MemberVisibility = visibility
        };

        nodes.Add(variableName, node);
        nodeOrder.Add(variableName);
        return node;
    }

    private bool TryGetNode(string variableName, SyntaxNode syntax, out DesignControlNode node)
    {
        if (nodes.TryGetValue(variableName, out node!))
            return true;

        if (fields.TryGetValue(variableName, out var field))
        {
            node = EnsureNode(variableName, field.TypeName, field.Visibility, syntax);
            return true;
        }

        AddDiagnostic(
            CSharpDesignerDiagnosticSeverity.Warning,
            $"Assignment references unknown control '{variableName}'.",
            syntax);
        node = null!;
        return false;
    }

    private void BuildHierarchy(DesignDocument document)
    {
        foreach (var node in nodes.Values)
            node.Children.Clear();

        document.Controls.Clear();
        var added = new HashSet<string>(StringComparer.Ordinal);

        // Runtime Controls.Add appends at the visual front. Ordinary generated containers therefore
        // emit back-to-front and are inserted at document index zero to recover canonical
        // front-to-back order. Sequential flow/table/tab collections preserve invocation order.
        foreach (var operation in addOperations)
        {
            if (!nodes.TryGetValue(operation.ChildName, out var child))
            {
                AddDiagnostic(
                    CSharpDesignerDiagnosticSeverity.Warning,
                    $"Controls.Add references unknown child '{operation.ChildName}'.",
                    operation.Syntax);
                continue;
            }

            if (!added.Add(operation.ChildName))
            {
                AddDiagnostic(
                    operation.Member is null ? CSharpDesignerDiagnosticSeverity.Warning : CSharpDesignerDiagnosticSeverity.Error,
                    $"Control '{operation.ChildName}' is added to more than one parent. The first add is kept.",
                    operation.Syntax);
                continue;
            }

            if (operation.ParentName is null)
            {
                document.Controls.Insert(0, child);
                continue;
            }

            if (!nodes.TryGetValue(operation.ParentName, out var parent))
            {
                AddDiagnostic(
                    CSharpDesignerDiagnosticSeverity.Warning,
                    $"Controls.Add references unknown parent '{operation.ParentName}'.",
                    operation.Syntax);
                document.Controls.Add(child);
                continue;
            }

            if (ReferenceEquals(parent, child) || ContainsDescendant(child, parent))
            {
                AddDiagnostic(
                    DesignPageContainers.IsPage(parent.TypeName) || DesignPageContainers.IsType(parent.TypeName, "PageHost")
                        ? CSharpDesignerDiagnosticSeverity.Error : CSharpDesignerDiagnosticSeverity.Warning,
                    $"Authored ownership between '{operation.ParentName}' and '{operation.ChildName}' would create a cycle or exceed the supported graph bounds.",
                    operation.Syntax);
                document.Controls.Add(child);
                continue;
            }

            if (DesignPageContainers.IsType(parent.TypeName, "FlyoutPage") && operation.Member is "Flyout" or "Detail")
                child.Properties[DesignNodeRoleNames.RolePropertyName] = DesignPropertyValue.FromString(
                    operation.Member == "Flyout" ? DesignNodeRoleNames.FlyoutPageFlyout : DesignNodeRoleNames.FlyoutPageDetail);

            if (PreservesSequentialChildOrder(parent))
                parent.Children.Add(child);
            else
                parent.Children.Insert(0, child);
        }

        foreach (var inherited in inheritedMembers)
        {
            var node = nodes[inherited.Name];
            if (!added.Add(inherited.Name))
            {
                AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "An inherited member cannot be added again.", null);
                continue;
            }
            if (inherited.Parent is null)
                document.Controls.Insert(Math.Min(inherited.Index, document.Controls.Count), node);
            else if (nodes.TryGetValue(inherited.Parent, out var owner) && owner.IsInherited
                && !ReferenceEquals(owner, node) && !ContainsDescendant(node, owner))
                owner.Children.Insert(Math.Min(inherited.Index, owner.Children.Count), node);
            else
                AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error, "The inherited member hierarchy is invalid.", null);
        }

        foreach (var name in nodeOrder)
        {
            if (added.Contains(name))
                continue;

            AddDiagnostic(
                CSharpDesignerDiagnosticSeverity.Warning,
                $"Control '{name}' was created but not added to a Controls collection. It was placed on the design root.",
                null);
            document.Controls.Add(nodes[name]);
        }
    }

    private static bool PreservesSequentialChildOrder(DesignControlNode node)
        => IsType(node.TypeName, "FlowLayoutPanel")
        || IsType(node.TypeName, "TableLayoutPanel")
        || IsType(node.TypeName, "TabControl")
        || DesignPageContainers.IsType(node.TypeName, "TabbedPage");

    private static bool ContainsDescendant(DesignControlNode root, DesignControlNode candidate)
    {
        var pending = new Stack<(DesignControlNode Node, int Depth)>();
        var seen = new HashSet<DesignControlNode>(ReferenceEqualityComparer.Instance);
        pending.Push((root, 0));
        while (pending.TryPop(out var item))
        {
            if (!seen.Add(item.Node) || seen.Count > DesignDocumentValidator.MaximumNodeCount ||
                item.Depth >= DesignDocumentValidator.MaximumTreeDepth || ReferenceEquals(item.Node, candidate))
                return true;
            foreach (var child in item.Node.Children) pending.Push((child, item.Depth + 1));
        }
        return false;
    }

    private bool TryReadControlsAdd(
        InvocationExpressionSyntax invocation,
        out string? parentName,
        out string childName,
        out string? member)
    {
        parentName = null;
        childName = string.Empty;
        member = null;

        if (invocation.Expression is not MemberAccessExpressionSyntax addAccess
            || !string.Equals(addAccess.Name.Identifier.ValueText, "Add", StringComparison.Ordinal)
            || addAccess.Expression is not MemberAccessExpressionSyntax controlsAccess
            || controlsAccess.Name.Identifier.ValueText is not ("Controls" or "Pages")
            || invocation.ArgumentList.Arguments.Count != 1)
        {
            return false;
        }

        if (controlsAccess.Expression is not ThisExpressionSyntax)
            parentName = syntaxReader.GetObjectReferenceName(controlsAccess.Expression);

        if (controlsAccess.Name.Identifier.ValueText == "Pages")
        {
            if (parentName is null || !nodes.TryGetValue(parentName, out var owner) || !DesignPageContainers.IsType(owner.TypeName, "TabbedPage")) return false;
            member = "Pages";
        }
        else if (parentName is not null && nodes.TryGetValue(parentName, out var owner) &&
            (DesignPageContainers.IsType(owner.TypeName, "PageHost") ||
             DesignPageContainers.IsType(owner.TypeName, "NavigationPage") ||
             DesignPageContainers.IsType(owner.TypeName, "TabbedPage") ||
             DesignPageContainers.IsType(owner.TypeName, "FlyoutPage") ||
             DesignPageContainers.IsType(owner.TypeName, "AppShell")))
            AddDiagnostic(CSharpDesignerDiagnosticSeverity.Error,
                "Known page containers require their canonical authored slots, not Controls.Add.", invocation, GetDiagnosticExcerpt(invocation));

        childName = syntaxReader.GetObjectReferenceName(invocation.ArgumentList.Arguments[0].Expression) ?? string.Empty;
        return !string.IsNullOrWhiteSpace(childName)
            && (controlsAccess.Expression is ThisExpressionSyntax || !string.IsNullOrWhiteSpace(parentName));
    }

    private static bool TryReadPropertyAccess(
        ExpressionSyntax expression,
        out string? ownerName,
        out string propertyPath)
    {
        ownerName = null;
        propertyPath = string.Empty;

        if (!TryReadAccessParts(expression, out var startsWithThis, out var parts)
            || parts.Count == 0)
        {
            return false;
        }

        if (startsWithThis && parts.Count == 1)
        {
            propertyPath = parts[0];
            return true;
        }

        if (parts.Count < 2)
            return false;

        ownerName = parts[0];
        propertyPath = string.Join(".", parts.Skip(1));
        return !string.IsNullOrWhiteSpace(propertyPath);
    }

    private static bool TryReadAccessParts(
        ExpressionSyntax expression,
        out bool startsWithThis,
        out List<string> parts)
    {
        startsWithThis = false;
        parts = [];

        switch (expression)
        {
            case ThisExpressionSyntax:
                startsWithThis = true;
                return true;

            case IdentifierNameSyntax identifier:
                parts.Add(identifier.Identifier.ValueText);
                return true;

            case MemberAccessExpressionSyntax memberAccess:
                if (!TryReadAccessParts(memberAccess.Expression, out startsWithThis, out parts))
                    return false;

                parts.Add(memberAccess.Name.Identifier.ValueText);
                return true;

            default:
                return false;
        }
    }

    private static bool TryReadObjectCreationType(ExpressionSyntax? expression, out string typeName)
    {
        if (expression is ObjectCreationExpressionSyntax objectCreation)
        {
            typeName = objectCreation.Type.ToString();
            return true;
        }

        typeName = string.Empty;
        return false;
    }

    private static bool TryReadString(ExpressionSyntax expression, out string? value)
    {
        expression = UnwrapParentheses(expression);
        if (expression is LiteralExpressionSyntax literal
            && literal.IsKind(SyntaxKind.StringLiteralExpression))
        {
            value = literal.Token.ValueText;
            return true;
        }

        if (expression.IsKind(SyntaxKind.NullLiteralExpression))
        {
            value = null;
            return true;
        }

        value = null;
        return false;
    }

    private static bool TryReadBoolean(ExpressionSyntax expression, out bool value)
    {
        if (expression.IsKind(SyntaxKind.TrueLiteralExpression))
        {
            value = true;
            return true;
        }

        if (expression.IsKind(SyntaxKind.FalseLiteralExpression))
        {
            value = false;
            return true;
        }

        value = false;
        return false;
    }

    private static bool TryReadInt64Literal(ExpressionSyntax expression, out long value)
    {
        value = 0;
        bool negative = false;
        if (expression is PrefixUnaryExpressionSyntax unary)
        {
            if (!unary.IsKind(SyntaxKind.UnaryMinusExpression) && !unary.IsKind(SyntaxKind.UnaryPlusExpression)) return false;
            negative = unary.IsKind(SyntaxKind.UnaryMinusExpression);
            expression = unary.Operand;
        }
        if (expression is not LiteralExpressionSyntax literal || !literal.IsKind(SyntaxKind.NumericLiteralExpression)) return false;
        if (literal.Token.Value is ulong magnitude)
        {
            // Roslyn represents the magnitude of the legal long.MinValue literal as UInt64.
            if (negative && magnitude == 1UL << 63 && literal.Token.Text.EndsWith('L') &&
                !literal.Token.Text.EndsWith("UL", StringComparison.OrdinalIgnoreCase))
            { value = long.MinValue; return true; }
            return false;
        }
        if (literal.Token.Value is not (int or uint or long)) return false;
        long number = Convert.ToInt64(literal.Token.Value, CultureInfo.InvariantCulture);
        value = negative ? -number : number;
        return true;
    }

    private static bool TryReadInt32(ExpressionSyntax expression, out int value)
    {
        if (expression is PrefixUnaryExpressionSyntax unary
            && unary.IsKind(SyntaxKind.UnaryMinusExpression)
            && TryReadInt32(unary.Operand, out var operand))
        {
            value = -operand;
            return true;
        }

        if (expression is LiteralExpressionSyntax literal
            && literal.Token.Value is int intValue)
        {
            value = intValue;
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryReadDouble(ExpressionSyntax expression, out double value)
    {
        if (expression is PrefixUnaryExpressionSyntax unary
            && unary.IsKind(SyntaxKind.UnaryMinusExpression)
            && TryReadDouble(unary.Operand, out var operand))
        {
            value = -operand;
            return true;
        }

        if (expression is LiteralExpressionSyntax literal
            && literal.Token.Value is IConvertible convertible)
        {
            value = convertible.ToDouble(CultureInfo.InvariantCulture);
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryReadEnum(ExpressionSyntax expression, out string enumTypeName, out string memberName)
    {
        if (expression is BinaryExpressionSyntax binary
            && binary.IsKind(SyntaxKind.BitwiseOrExpression)
            && TryReadEnum(binary.Left, out var leftTypeName, out var leftMemberName)
            && TryReadEnum(binary.Right, out var rightTypeName, out var rightMemberName)
            && string.Equals(leftTypeName, rightTypeName, StringComparison.Ordinal))
        {
            enumTypeName = leftTypeName;
            memberName = $"{leftMemberName}, {rightMemberName}";
            return true;
        }

        if (expression is MemberAccessExpressionSyntax memberAccess)
        {
            enumTypeName = memberAccess.Expression.ToString();
            memberName = memberAccess.Name.Identifier.ValueText;
            return !string.IsNullOrWhiteSpace(enumTypeName)
                && !string.IsNullOrWhiteSpace(memberName);
        }

        enumTypeName = string.Empty;
        memberName = string.Empty;
        return false;
    }

    private static bool TryReadDesignerValue(ExpressionSyntax expression, out DesignPropertyValue value)
    {
        expression = UnwrapParentheses(expression);
        if (TryReadString(expression, out var stringValue))
        {
            value = stringValue is null
                ? DesignPropertyValue.FromNull()
                : DesignPropertyValue.FromString(stringValue);
            return true;
        }

        if (TryReadBoolean(expression, out var boolValue))
        {
            value = DesignPropertyValue.FromBoolean(boolValue);
            return true;
        }

        if (TryReadInt32(expression, out var intValue))
        {
            value = DesignPropertyValue.FromInt32(intValue);
            return true;
        }

        if (TryReadDouble(expression, out var doubleValue))
        {
            value = DesignPropertyValue.FromDouble(doubleValue);
            return true;
        }

        if (TryReadEnum(expression, out var enumTypeName, out var memberName))
        {
            value = DesignPropertyValue.FromEnum(enumTypeName, memberName);
            return true;
        }

        if (TryReadStructuredObject(expression, out value!))
            return true;

        value = null!;
        return false;
    }

    private static bool TryReadBounds(ExpressionSyntax expression, out DesignBounds bounds)
    {
        if (TryReadGeometryArguments(expression, "Rectangle", 4, out var arguments))
        {
            bounds = new DesignBounds(arguments[0], arguments[1], arguments[2], arguments[3]);
            return true;
        }

        bounds = default;
        return false;
    }

    private static bool TryReadPoint(ExpressionSyntax expression, out int x, out int y)
    {
        if (TryReadGeometryArguments(expression, "Point", 2, out var arguments))
        {
            x = arguments[0];
            y = arguments[1];
            return true;
        }

        x = 0;
        y = 0;
        return false;
    }

    private static bool TryReadSize(ExpressionSyntax expression, out int width, out int height)
    {
        if (TryReadGeometryArguments(expression, "Size", 2, out var arguments))
        {
            width = arguments[0];
            height = arguments[1];
            return true;
        }

        width = 0;
        height = 0;
        return false;
    }

    private static ExpressionSyntax UnwrapParentheses(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized)
            expression = parenthesized.Expression;
        return expression;
    }

    private static bool TryReadGeometryArguments(ExpressionSyntax expression, string type, int count, out int[] values)
    {
        expression = UnwrapParentheses(expression);
        if (expression is ImplicitObjectCreationExpressionSyntax ||
            expression is ObjectCreationExpressionSyntax creation &&
            creation.Type.WithoutTrivia().ToString() is { } name &&
            (name == type || name == "System.Drawing." + type || name == "global::System.Drawing." + type))
            return TryReadObjectArguments(expression, count, out values);
        values = [];
        return false;
    }

    private static bool TryReadObjectArguments(ExpressionSyntax expression, int count, out int[] values)
    {
        values = [];

        if (expression is not BaseObjectCreationExpressionSyntax { Initializer: null } objectCreation
            || objectCreation.ArgumentList?.Arguments.Count != count)
        {
            return false;
        }

        var arguments = new int[count];
        for (var index = 0; index < count; index++)
        {
            var argument = objectCreation.ArgumentList.Arguments[index];
            if (argument.NameColon is not null || argument.RefKindKeyword.RawKind != 0 ||
                !TryReadInt32(UnwrapParentheses(argument.Expression), out arguments[index]))
                return false;
        }

        values = arguments;
        return true;
    }

    private static bool TryReadStructuredObject(ExpressionSyntax expression, out DesignPropertyValue value)
    {
        value = null!;

        if (expression is not ObjectCreationExpressionSyntax objectCreation)
            return false;

        var typeName = objectCreation.Type.ToString();
        var propertyValues = new SortedDictionary<string, DesignPropertyValue>(StringComparer.Ordinal);

        if (typeName is "System.TimeSpan" or "global::System.TimeSpan" && objectCreation.Initializer is null &&
            objectCreation.ArgumentList is { Arguments.Count: 1 } durationArguments &&
            durationArguments.Arguments[0].NameColon is null && durationArguments.Arguments[0].RefKindKeyword.RawKind == 0 &&
            TryReadInt64Literal(durationArguments.Arguments[0].Expression, out long durationTicks))
        {
            value = TimeSpanDesignValue.FromDuration(TimeSpan.FromTicks(durationTicks));
            return true;
        }

        // Only the generator's fully qualified, positional literal constructor is admitted.
        // Do not execute TimeOnly.Parse, arbitrary expressions, initializers or user converters.
        if (typeName is "System.TimeOnly" or "global::System.TimeOnly" && objectCreation.Initializer is null &&
            objectCreation.ArgumentList is { Arguments.Count: 1 } timeArguments &&
            timeArguments.Arguments[0].NameColon is null && timeArguments.Arguments[0].RefKindKeyword.RawKind == 0 &&
            timeArguments.Arguments[0].Expression is LiteralExpressionSyntax timeLiteral)
        {
            long ticks = timeLiteral.Token.Value switch { long number => number, int number => number, _ => -1 };
            if (ticks < 0 || ticks > TimeOnly.MaxValue.Ticks) return false;
            value = TimeOnlyDesignValue.FromTime(new TimeOnly(ticks));
            return true;
        }

        if (IsType(typeName, "Size") && TryReadObjectArguments(expression, 2, out var size))
        {
            propertyValues["Width"] = DesignPropertyValue.FromInt32(size[0]);
            propertyValues["Height"] = DesignPropertyValue.FromInt32(size[1]);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if (IsType(typeName, "Point") && TryReadObjectArguments(expression, 2, out var point))
        {
            propertyValues["X"] = DesignPropertyValue.FromInt32(point[0]);
            propertyValues["Y"] = DesignPropertyValue.FromInt32(point[1]);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if ((IsType(typeName, "PointF") || IsType(typeName, "SKPoint"))
            && TryReadDoubleObjectArguments(objectCreation, 2, out double[] floatPoint))
        {
            propertyValues["X"] = DesignPropertyValue.FromDouble(floatPoint[0]);
            propertyValues["Y"] = DesignPropertyValue.FromDouble(floatPoint[1]);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if ((IsType(typeName, "SKSize") || IsType(typeName, "SizeF"))
            && TryReadDoubleObjectArguments(objectCreation, 2, out double[] floatSize))
        {
            propertyValues["Width"] = DesignPropertyValue.FromDouble(floatSize[0]);
            propertyValues["Height"] = DesignPropertyValue.FromDouble(floatSize[1]);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if (IsType(typeName, "Padding") && TryReadObjectArguments(expression, 4, out var padding))
        {
            string[] names = ["Left", "Top", "Right", "Bottom"];
            for (var index = 0; index < names.Length; index++)
                propertyValues[names[index]] = DesignPropertyValue.FromInt32(padding[index]);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if ((IsType(typeName, "Rectangle") || IsType(typeName, "Bounds"))
            && TryReadObjectArguments(expression, 4, out var rectangle))
        {
            propertyValues["X"] = DesignPropertyValue.FromInt32(rectangle[0]);
            propertyValues["Y"] = DesignPropertyValue.FromInt32(rectangle[1]);
            propertyValues["Width"] = DesignPropertyValue.FromInt32(rectangle[2]);
            propertyValues["Height"] = DesignPropertyValue.FromInt32(rectangle[3]);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if ((IsType(typeName, "RectangleF") || IsType(typeName, "SKRect"))
            && TryReadDoubleObjectArguments(objectCreation, 4, out double[] floatRectangle))
        {
            string[] names = IsType(typeName, "SKRect")
                ? ["Left", "Top", "Right", "Bottom"]
                : ["X", "Y", "Width", "Height"];
            for (int index = 0; index < names.Length; index++)
                propertyValues[names[index]] = DesignPropertyValue.FromDouble(floatRectangle[index]);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if (IsType(typeName, "Matrix3x2")
            && TryReadDoubleObjectArguments(objectCreation, 6, out double[] matrix))
        {
            string[] names = ["M11", "M12", "M21", "M22", "M31", "M32"];
            for (int index = 0; index < names.Length; index++)
                propertyValues[names[index]] = DesignPropertyValue.FromDouble(matrix[index]);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if (IsType(typeName, "SKColor")
            && objectCreation.ArgumentList is { Arguments.Count: 3 or 4 } colorArgumentList)
        {
            var arguments = colorArgumentList.Arguments;
            if (!TryReadInt32(arguments[0].Expression, out var r)
                || !TryReadInt32(arguments[1].Expression, out var g)
                || !TryReadInt32(arguments[2].Expression, out var b))
            {
                return false;
            }

            var a = 255;
            if (arguments.Count == 4
                && !TryReadInt32(arguments[3].Expression, out a))
            {
                return false;
            }

            propertyValues["R"] = DesignPropertyValue.FromInt32(r);
            propertyValues["G"] = DesignPropertyValue.FromInt32(g);
            propertyValues["B"] = DesignPropertyValue.FromInt32(b);
            propertyValues["A"] = DesignPropertyValue.FromInt32(a);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if (IsType(typeName, "PointCollection"))
            return TryReadPointCollection(objectCreation, typeName, out value);

        if (IsType(typeName, "GradientStop")
            && TryReadStructuredArgument(objectCreation, 0, out DesignPropertyValue stopColor)
            && objectCreation.ArgumentList?.Arguments.Count == 2
            && TryReadDouble(objectCreation.ArgumentList.Arguments[1].Expression, out double stopOffset))
        {
            propertyValues["Color"] = stopColor;
            propertyValues["Offset"] = DesignPropertyValue.FromDouble(stopOffset);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if (IsType(typeName, "LineGeometry"))
            return TryReadLineGeometry(objectCreation, typeName, out value);

        if (IsType(typeName, "RectangleGeometry") || IsType(typeName, "EllipseGeometry"))
            return TryReadRectangleGeometry(objectCreation, typeName, out value);

        if (IsType(typeName, "PathGeometry"))
            return TryReadPathGeometry(objectCreation, typeName, out value);

        if (IsType(typeName, "GeometryGroup"))
        {
            if (objectCreation.ArgumentList is { Arguments.Count: > 0 }) return false;
            ReadSimpleInitializerAssignments(objectCreation, propertyValues, "Children");
            ReadCollectionInitializer(objectCreation, "Children", "Child", propertyValues);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if (IsType(typeName, "CombinedGeometry"))
        {
            if (objectCreation.ArgumentList?.Arguments.Count != 3
                || !TryReadStructuredArgument(objectCreation, 0, out var mode)
                || !TryReadStructuredArgument(objectCreation, 1, out var first)
                || !TryReadStructuredArgument(objectCreation, 2, out var second)) return false;
            propertyValues["Mode"] = mode;
            propertyValues["Geometry1"] = first;
            propertyValues["Geometry2"] = second;
            ReadSimpleInitializerAssignments(objectCreation, propertyValues);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if (IsType(typeName, "SolidColorBrush"))
        {
            if (!TryReadStructuredArgument(objectCreation, 0, out DesignPropertyValue color))
                return false;
            propertyValues["Color"] = color;
            ReadSimpleInitializerAssignments(objectCreation, propertyValues);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        if (IsType(typeName, "GlassBrush")
            || IsType(typeName, "LinearGradientBrush")
            || IsType(typeName, "RadialGradientBrush")
            || IsType(typeName, "SweepGradientBrush"))
        {
            ReadSimpleInitializerAssignments(objectCreation, propertyValues, "GradientStops");
            ReadCollectionInitializer(objectCreation, "GradientStops", "GradientStop", propertyValues);
            value = DesignPropertyValue.FromStructuredObject(typeName, propertyValues);
            return true;
        }

        return false;
    }

    private static bool TryReadDoubleObjectArguments(
        ObjectCreationExpressionSyntax objectCreation,
        int count,
        out double[] values)
    {
        values = [];
        if (objectCreation.ArgumentList?.Arguments.Count != count)
            return false;

        values = new double[count];
        for (int index = 0; index < count; index++)
        {
            if (!TryReadDouble(objectCreation.ArgumentList.Arguments[index].Expression, out values[index]))
                return false;
        }
        return true;
    }

    private static bool TryReadStructuredArgument(
        ObjectCreationExpressionSyntax objectCreation,
        int index,
        out DesignPropertyValue value)
    {
        value = null!;
        return objectCreation.ArgumentList is not null
            && objectCreation.ArgumentList.Arguments.Count > index
            && TryReadDesignerValue(objectCreation.ArgumentList.Arguments[index].Expression, out value);
    }

    private static bool TryReadPointCollection(
        ObjectCreationExpressionSyntax objectCreation,
        string typeName,
        out DesignPropertyValue value)
    {
        var properties = new SortedDictionary<string, DesignPropertyValue>(StringComparer.Ordinal);
        int count = 0;
        if (objectCreation.Initializer is not null)
        {
            foreach (ExpressionSyntax expression in objectCreation.Initializer.Expressions)
            {
                if (TryReadDesignerValue(expression, out DesignPropertyValue point))
                    properties[$"Point{count++}"] = point;
                else
                {
                    value = null!;
                    return false;
                }
            }
        }
        properties["Count"] = DesignPropertyValue.FromInt32(count);
        value = DesignPropertyValue.FromStructuredObject(typeName, properties);
        return true;
    }

    private static bool TryReadLineGeometry(
        ObjectCreationExpressionSyntax objectCreation,
        string typeName,
        out DesignPropertyValue value)
    {
        value = null!;
        if (!TryReadStructuredArgument(objectCreation, 0, out DesignPropertyValue start)
            || !TryReadStructuredArgument(objectCreation, 1, out DesignPropertyValue end))
            return false;

        var properties = new SortedDictionary<string, DesignPropertyValue>(StringComparer.Ordinal)
        {
            ["StartPoint"] = start,
            ["EndPoint"] = end
        };
        ReadSimpleInitializerAssignments(objectCreation, properties);
        value = DesignPropertyValue.FromStructuredObject(typeName, properties);
        return true;
    }

    private static bool TryReadRectangleGeometry(
        ObjectCreationExpressionSyntax objectCreation,
        string typeName,
        out DesignPropertyValue value)
    {
        value = null!;
        if (!TryReadStructuredArgument(objectCreation, 0, out DesignPropertyValue rectangle))
            return false;
        var properties = new SortedDictionary<string, DesignPropertyValue>(StringComparer.Ordinal)
        {
            ["Rect"] = rectangle
        };
        ReadSimpleInitializerAssignments(objectCreation, properties);
        value = DesignPropertyValue.FromStructuredObject(typeName, properties);
        return true;
    }

    private static bool TryReadPathGeometry(
        ObjectCreationExpressionSyntax objectCreation,
        string typeName,
        out DesignPropertyValue value)
    {
        var properties = new SortedDictionary<string, DesignPropertyValue>(StringComparer.Ordinal);
        ReadSimpleInitializerAssignments(objectCreation, properties, "Figures");
        ReadCollectionInitializer(objectCreation, "Figures", "Figure", properties);
        value = DesignPropertyValue.FromStructuredObject(typeName, properties);
        return true;
    }

    private static void ReadSimpleInitializerAssignments(
        ObjectCreationExpressionSyntax objectCreation,
        SortedDictionary<string, DesignPropertyValue> properties,
        params string[] excludedNames)
    {
        if (objectCreation.Initializer is null)
            return;

        foreach (ExpressionSyntax expression in objectCreation.Initializer.Expressions)
        {
            if (expression is AssignmentExpressionSyntax assignment
                && assignment.Left is IdentifierNameSyntax name
                && !excludedNames.Contains(name.Identifier.ValueText, StringComparer.Ordinal)
                && TryReadDesignerValue(assignment.Right, out DesignPropertyValue propertyValue))
            {
                properties[name.Identifier.ValueText] = propertyValue;
            }
        }
    }

    private static void ReadCollectionInitializer(
        ObjectCreationExpressionSyntax objectCreation,
        string propertyName,
        string itemPrefix,
        SortedDictionary<string, DesignPropertyValue> properties)
    {
        int count = 0;
        if (objectCreation.Initializer is not null)
        {
            foreach (AssignmentExpressionSyntax assignment in objectCreation.Initializer.Expressions.OfType<AssignmentExpressionSyntax>())
            {
                if (assignment.Left is not IdentifierNameSyntax name
                    || !string.Equals(name.Identifier.ValueText, propertyName, StringComparison.Ordinal)
                    || assignment.Right is not InitializerExpressionSyntax collection)
                    continue;

                foreach (ExpressionSyntax item in collection.Expressions)
                {
                    if (TryReadPathInitializerItem(item, itemPrefix, out DesignPropertyValue itemValue))
                        properties[$"{itemPrefix}{count++}"] = itemValue;
                }
            }
        }
        properties[propertyName == "Children" ? "ChildCount" : $"{propertyName.TrimEnd('s')}Count"] = DesignPropertyValue.FromInt32(count);
    }

    private static bool TryReadPathInitializerItem(
        ExpressionSyntax expression,
        string itemPrefix,
        out DesignPropertyValue value)
    {
        if (string.Equals(itemPrefix, "Figure", StringComparison.Ordinal))
            return TryReadPathFigure(expression, out value);
        if (string.Equals(itemPrefix, "Segment", StringComparison.Ordinal))
            return TryReadPathSegment(expression, out value);
        return TryReadDesignerValue(expression, out value);
    }

    private static bool TryReadPathFigure(ExpressionSyntax expression, out DesignPropertyValue value)
    {
        value = null!;
        if (expression is not ObjectCreationExpressionSyntax creation
            || !IsType(creation.Type.ToString(), "PathFigure")
            || !TryReadStructuredArgument(creation, 0, out DesignPropertyValue start)
            || creation.ArgumentList?.Arguments.Count != 2
            || !TryReadBoolean(creation.ArgumentList.Arguments[1].Expression, out bool isClosed))
            return false;

        var properties = new SortedDictionary<string, DesignPropertyValue>(StringComparer.Ordinal)
        {
            ["StartPoint"] = start,
            ["IsClosed"] = DesignPropertyValue.FromBoolean(isClosed)
        };
        ReadCollectionInitializer(creation, "Segments", "Segment", properties);
        value = DesignPropertyValue.FromStructuredObject(creation.Type.ToString(), properties);
        return true;
    }

    private static bool TryReadPathSegment(ExpressionSyntax expression, out DesignPropertyValue value)
    {
        value = null!;
        if (expression is not ObjectCreationExpressionSyntax creation)
            return false;

        string typeName = creation.Type.ToString();
        var properties = new SortedDictionary<string, DesignPropertyValue>(StringComparer.Ordinal);
        if (IsType(typeName, "LineSegment")
            && TryReadStructuredArgument(creation, 0, out DesignPropertyValue point))
        {
            properties["Point"] = point;
        }
        else if (IsType(typeName, "ArcSegment") && creation.ArgumentList?.Arguments.Count == 5
            && TryReadStructuredArgument(creation, 0, out var arcPoint)
            && TryReadStructuredArgument(creation, 1, out var size)
            && TryReadDouble(creation.ArgumentList.Arguments[2].Expression, out var angle)
            && TryReadBoolean(creation.ArgumentList.Arguments[3].Expression, out var large)
            && TryReadStructuredArgument(creation, 4, out var sweep))
        {
            properties["Point"] = arcPoint;
            properties["Size"] = size;
            properties["RotationAngle"] = DesignPropertyValue.FromDouble(angle);
            properties["IsLargeArc"] = DesignPropertyValue.FromBoolean(large);
            properties["SweepDirection"] = sweep;
        }
        else if (IsType(typeName, "QuadraticBezierSegment")
            && TryReadStructuredArgument(creation, 0, out DesignPropertyValue control)
            && TryReadStructuredArgument(creation, 1, out point))
        {
            properties["ControlPoint"] = control;
            properties["Point"] = point;
        }
        else if (IsType(typeName, "BezierSegment")
            && TryReadStructuredArgument(creation, 0, out DesignPropertyValue control1)
            && TryReadStructuredArgument(creation, 1, out DesignPropertyValue control2)
            && TryReadStructuredArgument(creation, 2, out point))
        {
            properties["ControlPoint1"] = control1;
            properties["ControlPoint2"] = control2;
            properties["Point"] = point;
        }
        else
        {
            return false;
        }

        value = DesignPropertyValue.FromStructuredObject(typeName, properties);
        return true;
    }

    private static bool IsType(string typeName, string expectedSuffix)
        => string.Equals(typeName, expectedSuffix, StringComparison.Ordinal)
        || typeName.EndsWith("." + expectedSuffix, StringComparison.Ordinal)
        || typeName.EndsWith(expectedSuffix, StringComparison.Ordinal);

    private void AddUnsupported(SyntaxNode syntax, string message)
        => AddDiagnostic(CSharpDesignerDiagnosticSeverity.Warning, message, syntax, GetDiagnosticExcerpt(syntax));

    private static string? GetDiagnosticExcerpt(SyntaxNode syntax)
        => syntax.Span.Length <= 512 ? syntax.ToString() : null;

    private void AddDiagnostic(
        CSharpDesignerDiagnosticSeverity severity,
        string message,
        SyntaxNode? syntax,
        string? unsupportedSyntax = null)
    {
        if (diagnostics.Count >= MaximumDiagnostics)
        {
            if (diagnostics.Count == MaximumDiagnostics)
                diagnostics.Add(new(CSharpDesignerDiagnosticSeverity.Error, "Further diagnostics were omitted."));
            return;
        }

        var span = syntax?.GetLocation().GetLineSpan();
        diagnostics.Add(new CSharpDesignerDiagnostic(severity, message,
            span?.StartLinePosition.Line + 1, span?.StartLinePosition.Character + 1,
            unsupportedSyntax, span?.EndLinePosition.Line + 1, span?.EndLinePosition.Character + 1));
    }

    private CSharpDesignerParseResult CreateResult(
        DesignDocument? document,
        CSharpDesignerParseOptions options)
    {
        var resultDiagnostics = options.TreatWarningsAsErrors
            ? diagnostics
                .Select(diagnostic => diagnostic.Severity == CSharpDesignerDiagnosticSeverity.Warning
                    ? new CSharpDesignerDiagnostic(
                        CSharpDesignerDiagnosticSeverity.Error,
                        diagnostic.Message,
                        diagnostic.Line,
                        diagnostic.Column,
                        diagnostic.Syntax,
                        diagnostic.EndLine,
                        diagnostic.EndColumn)
                    : diagnostic)
                .ToArray()
            : diagnostics.ToArray();

        return new CSharpDesignerParseResult(document, resultDiagnostics);
    }

    private readonly record struct FieldDefinition(
        string TypeName,
        DesignerMemberVisibility Visibility);

    private readonly record struct ControlAddOperation(
        string? ParentName,
        string ChildName,
        SyntaxNode Syntax,
        string? Member = null);
}
