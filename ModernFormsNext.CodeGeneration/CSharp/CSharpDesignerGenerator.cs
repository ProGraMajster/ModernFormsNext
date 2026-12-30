using System.Globalization;
using System.Text;
using ModernFormsNext.CodeGeneration.Utilities;
using ModernFormsNext.Designing;

namespace ModernFormsNext.CodeGeneration.CSharp;

/// <summary>
/// Generates ModernFormsNext C# designer partial classes from neutral design documents.
/// </summary>
/// <remarks>
/// The generator emits WinForms-like initialization code while using the actual
/// ModernFormsNext runtime API available today: <c>Bounds</c>, <c>Controls</c>,
/// <c>Dock</c>, <c>Name</c>, <c>Text</c>, and <c>Size</c>. It emits an explicit
/// <c>DockStyle.None</c> when the design document has no dock value so runtime
/// constructor defaults on specialized controls do not change designer-authored
/// layout. Child collections are mapped from persisted front-to-back order to the runtime
/// collection's last-index-is-front representation. Sequential flow, table, and tab containers
/// retain authored order because their collection order also defines their content sequence.
/// Battery and signal threshold assignments preserve the ordered pair during initialization,
/// even when both authored limits lie outside the default band. Resolved inherited controls
/// use the declaring design's limits. Threshold overrides require resolved inheritance metadata.
/// It does not depend on Visual Studio SDK services and is deterministic for a
/// given document and option set.
/// Authored type names are bounded C# named-type syntax, not executable source fragments.
/// Invalid control, enum or structured-value source names produce errors and no generated code;
/// validation never resolves project types or executes application constructors or converters.
/// </remarks>
public sealed class CSharpDesignerGenerator
{
    private const string DockPropertyName = "Dock";

    private static readonly HashSet<string> GeneratedControlProperties = new(StringComparer.Ordinal)
    {
        "Bounds",
        "Name"
    };

    private static readonly HashSet<string> DesignerOnlyProperties = new(StringComparer.Ordinal)
    {
        DesignNodeRoleNames.RolePropertyName,
        DesignNodeRoleNames.DisplayNamePropertyName,
        DesignNodeRoleNames.DisplayTypePropertyName,
        "TableColumn",
        "TableRow",
        "TableColumnSpan",
        "TableRowSpan"
    };

    private static readonly HashSet<string> GeneratedRootProperties = new(StringComparer.Ordinal)
    {
        "Name",
        "ClientSize",
        "Size"
    };

    /// <summary>
    /// Generates C# designer code for a document.
    /// </summary>
    /// <param name="document">The designer document to generate from.</param>
    /// <param name="options">Optional generation settings.</param>
    /// <returns>The generation result with code and validation messages.</returns>
    public CSharpDesignerGenerationResult Generate(
        DesignDocument document,
        CSharpDesignerGenerationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        options ??= new CSharpDesignerGenerationOptions();

        var validation = new DesignDocumentValidator().Validate(document);
        if (document.InheritanceError is { } inheritanceError)
            validation.AddError(inheritanceError);
        if (!validation.IsValid)
            return new CSharpDesignerGenerationResult(string.Empty, validation);
        // Projection strips inherited baselines. Keep the upper limit that applies when
        // the base initializer has run and the derived assignments have yet to execute.
        Dictionary<string, double>? inheritedLimits = null;
        if (document.BaseTypeName is not null)
        {
            foreach (var node in FlattenControls(document.Controls))
            {
                if (!node.IsInherited || !DesignTelemetryProperties.IsIndicator(node)
                    || !(node.Properties.ContainsKey("LowThreshold") || node.Properties.ContainsKey("MediumThreshold")))
                    continue;

                if (node.InheritanceState is null)
                    validation.AddError($"Resolve the declaring design before generating threshold overrides for '{node.Name}'.");
                else
                    (inheritedLimits ??= new(StringComparer.Ordinal))[node.Name] = DesignTelemetryProperties.DeclaringMedium(node);
            }
            if (!validation.IsValid)
                return new CSharpDesignerGenerationResult(string.Empty, validation);
        }
        try
        {
            document = DesignInheritanceProjection.Authored(document);
        }
        catch (InvalidOperationException exception)
        {
            validation.AddError(exception.Message);
            return new CSharpDesignerGenerationResult(string.Empty, validation);
        }
        var namespaceName = options.NamespaceOverride ?? document.Namespace;
        var className = options.ClassNameOverride ?? document.ClassName;

        ValidateEffectiveNames(namespaceName, className, validation);
        ValidatePropertyNames(document.Properties.Keys, "design root", validation);
        ValidateValueSourceNames(document.Properties.Values, "design root", validation);
        ValidatePropertyNames(document.Controls, validation);

        if (!validation.IsValid)
            return new CSharpDesignerGenerationResult(string.Empty, validation);

        var builder = new StringBuilder();
        var writer = new CodeWriter(builder, options.NewLine);
        var controls = FlattenControls(document.Controls).ToArray();
        var controlExpressions = controls.ToDictionary(
            control => control,
            control => !control.IsInherited && control.MemberVisibility == DesignerMemberVisibility.None ? control.Name : $"this.{control.Name}");

        if (options.EmitAutoGeneratedHeader)
        {
            writer.WriteLine("// <auto-generated />");
        }

        if (options.EmitDesignerMetadataHeader)
        {
            writer.WriteLine("// ModernFormsNext designer file.");

            if (!string.IsNullOrWhiteSpace(options.SourceFilePath))
                writer.WriteLine($"// Source: {EscapeMetadataComment(options.SourceFilePath)}");

            if (!string.IsNullOrWhiteSpace(options.DesignHash))
                writer.WriteLine($"// DesignHash: {EscapeMetadataComment(options.DesignHash)}");
        }

        if (options.EmitAutoGeneratedHeader || options.EmitDesignerMetadataHeader)
            writer.WriteLine();

        writer.WriteLine("using ModernFormsNext;");
        writer.WriteLine();

        if (!string.IsNullOrWhiteSpace(namespaceName))
        {
            writer.WriteLine($"namespace {namespaceName};");
            writer.WriteLine();
        }

        if (document.BaseTypeName is not null)
        {
            // Ownership metadata is required for conservative reverse synchronization,
            // including inherited members that intentionally have no field declaration.
            writer.WriteLine($"// MFN-Base: {document.BaseTypeName}");
            writer.WriteLine($"// MFN-Viewport: {document.Size.Width},{document.Size.Height}");
            WriteInheritedMetadata(writer, document.Controls, parentName: "-");
        }
        writer.WriteLine($"public partial class {className}");
        writer.WriteLine("{");

        foreach (var control in controls.Where(control => !control.IsInherited && control.MemberVisibility != DesignerMemberVisibility.None))
        {
            var modifier = CSharpMemberVisibilityWriter.WriteFieldModifier(control.MemberVisibility);
            writer.WriteLine($"    {modifier} {control.TypeName} {control.Name} = null!;");
        }

        if (controls.Length > 0)
            writer.WriteLine();

        writer.WriteLine("    private void InitializeComponent()");
        writer.WriteLine("    {");
        // Base members already exist. Establish the derived viewport before applying
        // their explicit bounds so Anchor does not reflow an override a second time.
        if (document.BaseTypeName is not null && document.InheritedSize is { } initialSize)
        {
            var rootSizeName = document.RootKind == DesignRootKind.Form ? "ClientSize" : "Size";
            writer.WriteLine($"        this.{rootSizeName} = new System.Drawing.Size({initialSize.Width}, {initialSize.Height});");
        }

        var constructed = new HashSet<DesignControlNode>(ReferenceEqualityComparer.Instance);
        foreach (var control in controls)
            WriteControlConstruction(writer, control, controlExpressions, constructed);

        if (controls.Length > 0)
            writer.WriteLine();

        foreach (var control in controls)
            WriteControlInitialization(writer, control, controlExpressions[control], className, validation, options,
                inheritedLimits?.GetValueOrDefault(control.Name, 50d) ?? 50d);

        foreach (var control in controls)
            WriteControlEvents(writer, control, controlExpressions[control]);

        WriteControlAdds(writer, document.Controls, "this", parentNode: null, controlExpressions, validation);

        if (controls.Length > 0)
            writer.WriteLine();

        var rootName = string.IsNullOrWhiteSpace(document.FormName) ? className : document.FormName;
        if (document.BaseTypeName is null)
            writer.WriteLine($"        this.Name = {CSharpLiteralWriter.WriteStringLiteral(rootName)};");
        else if (document.Properties.TryGetValue("Name", out var authoredName))
            WritePropertyAssignment(writer, "this", "Name", authoredName, "design root", validation);

        if (document.RootKind == DesignRootKind.Form && document.BaseTypeName is null &&
            !document.Properties.ContainsKey("Text"))
            writer.WriteLine($"        this.Text = {CSharpLiteralWriter.WriteStringLiteral(rootName)};");

        var rootSizeProperty = document.RootKind == DesignRootKind.Form ? "ClientSize" : "Size";
        if (document.BaseTypeName is null)
            writer.WriteLine($"        this.{rootSizeProperty} = new System.Drawing.Size({document.Size.Width}, {document.Size.Height});");

        foreach (var property in document.Properties)
        {
            if (property.Key == AnimationRecipeDesignValue.PropertyName && document.RootKind == DesignRootKind.Form)
            {
                validation.AddWarning("Animation Recipe on the design root was skipped. A Form is a window; select a child control.");
                continue;
            }
            if (property.Key == Drawing.ProjectAssetPath.ImageProperty)
            {
                validation.AddError("A project image must target a supported child control.");
                continue;
            }

            if (GeneratedRootProperties.Contains(property.Key))
                continue;

            if (!TryWriteAnimationProperty(writer, "this", property.Key, property.Value, "design root", validation, options))
                WritePropertyAssignment(writer, "this", property.Key, property.Value, "design root", validation);
        }

        foreach (var eventBinding in document.Events)
        {
            if (string.IsNullOrWhiteSpace(eventBinding.Value))
                continue;

            writer.WriteLine($"        this.{eventBinding.Key} += this.{eventBinding.Value};");
        }

        writer.WriteLine("    }");
        writer.WriteLine("}");

        return new CSharpDesignerGenerationResult(validation.IsValid ? builder.ToString() : string.Empty, validation);
    }

    private static void WriteInheritedMetadata(CodeWriter writer, IEnumerable<DesignControlNode> controls, string parentName)
    {
        int index = 0;
        foreach (var control in controls)
        {
            if (control.IsInherited)
                writer.WriteLine($"// MFN-Inherited: {control.InheritedFrom}|{control.TypeName}|{control.Name}|{parentName}|{index}");
            WriteInheritedMetadata(writer, control.Children, control.Name);
            index++;
        }
    }

    private static string EscapeMetadataComment(string value)
    {
        // File names can contain Unicode C# line terminators even on Windows. Keep
        // informational data on this comment line without changing the caller's value.
        var builder = new StringBuilder(value.Length);
        foreach (char character in value)
            builder.Append(character switch
            {
                '\r' => "\\r",
                '\n' => "\\n",
                '\u0085' => "\\u0085",
                '\u2028' => "\\u2028",
                '\u2029' => "\\u2029",
                _ => character.ToString()
            });
        return builder.ToString();
    }

    private static void ValidateEffectiveNames(
        string namespaceName,
        string className,
        DesignDocumentValidationResult validation)
    {
        if (string.IsNullOrWhiteSpace(className))
            validation.AddError("The effective generated class name cannot be empty.");
        else if (!CSharpIdentifierSanitizer.IsValidIdentifier(className))
            validation.AddError($"The effective generated class name '{className}' is not a valid C# identifier.");

        if (!string.IsNullOrWhiteSpace(namespaceName)
            && !namespaceName.Split('.').All(CSharpIdentifierSanitizer.IsValidIdentifier))
        {
            validation.AddError($"The effective generated namespace '{namespaceName}' is not a valid C# namespace.");
        }
    }

    private static void ValidatePropertyNames(
        IReadOnlyList<DesignControlNode> controls,
        DesignDocumentValidationResult validation)
    {
        foreach (var control in controls)
        {
            if (!CSharpIdentifierSanitizer.IsValidTypeName(control.TypeName))
                validation.AddError($"Type name on control '{control.Name}' is not a supported C# type name.");
            ValidatePropertyNames(control.Properties.Keys, $"control '{control.Name}'", validation);
            ValidateValueSourceNames(control.Properties.Values, $"control '{control.Name}'", validation);

            ValidatePropertyNames(control.Children, validation);
        }
    }

    private static void ValidateValueSourceNames(
        IEnumerable<DesignPropertyValue> values,
        string owner,
        DesignDocumentValidationResult validation)
    {
        foreach (var value in values)
        {
            try { CSharpLiteralWriter.ValidateSourceNames(value); }
            catch (Exception exception) when (exception is FormatException or InvalidCastException)
            {
                validation.AddError($"A property value on {owner} contains invalid source names: {exception.Message}");
            }
        }
    }

    private static void ValidatePropertyNames(
        IEnumerable<string> properties,
        string owner,
        DesignDocumentValidationResult validation)
    {
        foreach (var property in properties)
        {
            if (property != AnimationRecipeDesignValue.PropertyName && !IsValidPropertyPath(property))
                validation.AddError($"Property name '{property}' on {owner} is not a valid C# identifier.");
        }
    }

    private static bool IsValidPropertyPath(string propertyPath)
        => !string.IsNullOrWhiteSpace(propertyPath)
        && propertyPath.Split('.').All(CSharpIdentifierSanitizer.IsValidIdentifier);

    private static IEnumerable<DesignControlNode> FlattenControls(IEnumerable<DesignControlNode> controls)
    {
        foreach (var control in controls)
        {
            if (IsSplitPanel(control))
            {
                foreach (var splitPanelChild in FlattenControls(control.Children))
                    yield return splitPanelChild;

                continue;
            }

            yield return control;

            foreach (var child in FlattenControls(control.Children))
                yield return child;
        }
    }

    private static void WriteControlConstruction(
        CodeWriter writer,
        DesignControlNode control,
        IReadOnlyDictionary<DesignControlNode, string> expressions,
        HashSet<DesignControlNode> constructed)
    {
        if (constructed.Contains(control)) return;
        if (control.IsInherited) { constructed.Add(control); return; }
        string argument = string.Empty;
        // Only the canonical NavigationPage constructor has an authored child dependency.
        // Keep all unrelated constructor order unchanged, including local-only members.
        if (DesignPageContainers.IsType(control.TypeName, "NavigationPage") && control.Children.Count == 1)
        {
            var root = control.Children[0];
            WriteControlConstruction(writer, root, expressions, constructed);
            argument = expressions[root];
        }
        if (control.MemberVisibility == DesignerMemberVisibility.None)
            writer.WriteLine($"        var {control.Name} = new {control.TypeName}({argument});");
        else
            writer.WriteLine($"        {expressions[control]} = new {control.TypeName}({argument});");
        constructed.Add(control);
    }

    private static void WriteControlInitialization(
        CodeWriter writer,
        DesignControlNode control,
        string controlExpression,
        string className,
        DesignDocumentValidationResult validation,
        CSharpDesignerGenerationOptions options,
        double currentMedium)
    {
        if (!control.IsInherited)
        {
            writer.WriteLine($"        {controlExpression}.Name = {CSharpLiteralWriter.WriteStringLiteral(control.Name)};");
            writer.WriteLine($"        {controlExpression}.Bounds = new System.Drawing.Rectangle({control.Bounds.X}, {control.Bounds.Y}, {control.Bounds.Width}, {control.Bounds.Height});");
        }
        else if (control.InheritedBounds is { } bounds)
            writer.WriteLine($"        {controlExpression}.Bounds = new System.Drawing.Rectangle({bounds.X}, {bounds.Y}, {bounds.Width}, {bounds.Height});");

        if (!control.IsInherited && !control.Properties.ContainsKey(DockPropertyName))
            writer.WriteLine($"        {controlExpression}.Dock = ModernFormsNext.DockStyle.None;");

        foreach (var property in DesignTelemetryProperties.InitializationOrder(control, currentMedium))
        {
            if (property.Key == Drawing.ProjectAssetPath.ImageProperty)
            {
                if (!Drawing.ProjectAssetPath.IsImageControl(control.TypeName)
                    || control.Properties.ContainsKey("ImageLocation")
                    || property.Value is not { Kind: DesignPropertyValueKind.String, Value: string id }
                    || !Drawing.ProjectAssetPath.IsValidId(id))
                {
                    validation.AddError($"'{control.Name}' must use a valid project image identifier on a supported control without ImageLocation.");
                    continue;
                }

                writer.WriteLine($"        global::ModernFormsNext.Drawing.ProjectAssets.ApplyImage({controlExpression}, {CSharpLiteralWriter.WriteStringLiteral(id)}, typeof({className}).Assembly);");
                continue;
            }

            if (GeneratedControlProperties.Contains(property.Key) || DesignerOnlyProperties.Contains(property.Key))
                continue;

            if (DesignPageContainers.IsType(control.TypeName, "TabbedPage") && property.Key == "SelectedIndex")
                continue; // Selection is validated and emitted after the authored Pages collection.

            if (string.Equals(property.Key, InteractionEffectDesignValue.PropertyName, StringComparison.Ordinal))
            {
                WriteInteractionEffects(writer, controlExpression, property.Value, control.Name, validation, options);
                continue;
            }

            if (TryWriteAnimationProperty(writer, controlExpression, property.Key, property.Value, control.Name, validation, options))
                continue;

            WritePropertyAssignment(writer, controlExpression, property.Key, property.Value, control.Name, validation);
        }

        writer.WriteLine();
    }

    private static void WriteInteractionEffects(
        CodeWriter writer,
        string targetExpression,
        DesignPropertyValue value,
        string ownerName,
        DesignDocumentValidationResult validation,
        CSharpDesignerGenerationOptions options)
    {
        if (!InteractionEffectDesignValue.TryRead(value, out IReadOnlyList<DesignPropertyValue> effects, out string? error))
        {
            validation.AddWarning($"InteractionEffects on '{ownerName}' was skipped: {error}");
            return;
        }

        for (int index = 0; index < effects.Count; index++)
        {
            try
            {
                string expression = WriteInteractionEffect(effects[index], options);
                writer.WriteLine($"        {targetExpression}.InteractionEffects.Add({expression});");
            }
            catch (Exception exception) when (exception is NotSupportedException
                or FormatException
                or InvalidCastException
                or OverflowException)
            {
                validation.AddWarning(
                    $"InteractionEffects.Item{index} on '{ownerName}' was skipped: {exception.Message}");
            }
        }
    }

    private static string WriteInteractionEffect(
        DesignPropertyValue effect,
        CSharpDesignerGenerationOptions options)
    {
        IReadOnlyDictionary<string, DesignPropertyValue> properties = effect.ObjectProperties
            ?? throw new FormatException("The effect description does not contain properties.");
        string typeName = effect.ObjectTypeName ?? string.Empty;

        DesignAnimationDefinitionDescriptor descriptor = FindEffectDescriptor(typeName, options.AnimationDefinitions)
            ?? throw new NotSupportedException($"Interaction effect type '{typeName}' is not registered for code generation.");
        ValidateEffectDescriptor(descriptor);
        ValidateEffectProperties(properties, descriptor.Properties.Select(item => item.Name).ToArray());

        var assignments = new List<string>(properties.Count);
        foreach (DesignAnimationPropertyDescriptor property in descriptor.Properties)
        {
            if (properties.TryGetValue(property.Name, out DesignPropertyValue? stored))
                assignments.Add($"{property.RuntimePropertyName} = {WriteAnimationValue(property, stored)}");
        }
        string initializer = assignments.Count == 0 ? string.Empty : " " + string.Join(", ", assignments) + " ";
        return $"new {descriptor.TypeName} {{" + initializer + "}";
    }

    private static DesignAnimationDefinitionDescriptor? FindEffectDescriptor(
        string typeName,
        IReadOnlyList<DesignAnimationDefinitionDescriptor> customDefinitions)
    {
        string normalized = typeName.Replace("global::", string.Empty, StringComparison.Ordinal);
        return BuiltInAnimationDefinitionCatalog.Definitions.Concat(customDefinitions ?? [])
            .FirstOrDefault(item => item.Kind == DesignAnimationDefinitionKind.InteractionEffect
                && (string.Equals(item.TypeName, normalized, StringComparison.Ordinal)
                    || item.IsBuiltIn && string.Equals(item.TypeName.Split('.').Last(), normalized, StringComparison.Ordinal)));
    }

    private static string WriteAnimationValue(
        DesignAnimationPropertyDescriptor descriptor,
        DesignPropertyValue value)
        => descriptor.Kind switch
        {
            DesignAnimationPropertyKind.Boolean when value.Kind == DesignPropertyValueKind.Boolean
                => value.Value is true ? "true" : "false",
            DesignAnimationPropertyKind.Int32 when value.Kind == DesignPropertyValueKind.Int32
                => WriteAnimationInteger(descriptor, value),
            DesignAnimationPropertyKind.Number when value.Kind is DesignPropertyValueKind.Int32 or DesignPropertyValueKind.Double
                => WriteAnimationNumber(descriptor, value, descriptor.RuntimeTypeName),
            DesignAnimationPropertyKind.TimeSpan when value.Kind is DesignPropertyValueKind.Int32 or DesignPropertyValueKind.Double
                => $"System.TimeSpan.FromMilliseconds({WriteAnimationNumber(descriptor, value, null)})",
            DesignAnimationPropertyKind.Easing when value.Kind == DesignPropertyValueKind.String
                && KnownEasingDesignValue.IsKnown(value.GetString())
                => $"ModernFormsNext.Animations.Easings.{value.GetString()}",
            DesignAnimationPropertyKind.Enum when value.Kind == DesignPropertyValueKind.Enum
                && descriptor.EnumMembers.Contains(value.GetString(), StringComparer.Ordinal)
                => $"{descriptor.EnumTypeName}.{value.GetString()}",
            DesignAnimationPropertyKind.ColorArgb when value.Kind == DesignPropertyValueKind.Int32
                => WriteColor(value),
            DesignAnimationPropertyKind.String when value.Kind == DesignPropertyValueKind.String
                => CSharpLiteralWriter.WriteStringLiteral(value.GetString()),
            _ => throw new FormatException($"Property '{descriptor.Name}' has an invalid designer value.")
        };

    private static void ValidateEffectDescriptor(DesignAnimationDefinitionDescriptor descriptor)
    {
        if (!IsQualifiedIdentifier(descriptor.TypeName))
            throw new NotSupportedException($"Interaction effect type name '{descriptor.TypeName}' is not safe C# syntax.");
        if (descriptor.Properties.Select(item => item.Name).Distinct(StringComparer.Ordinal).Count() != descriptor.Properties.Count
            || descriptor.Properties.Select(item => item.RuntimePropertyName).Distinct(StringComparer.Ordinal).Count() != descriptor.Properties.Count)
            throw new NotSupportedException($"Interaction effect descriptor '{descriptor.TypeName}' contains duplicate properties.");

        foreach (DesignAnimationPropertyDescriptor property in descriptor.Properties)
        {
            if (!CSharpIdentifierSanitizer.IsValidIdentifier(property.Name)
                || !CSharpIdentifierSanitizer.IsValidIdentifier(property.RuntimePropertyName))
                throw new NotSupportedException($"Interaction effect descriptor '{descriptor.TypeName}' contains an invalid property name.");
            if (property.Kind == DesignAnimationPropertyKind.Enum
                && (!IsQualifiedIdentifier(property.EnumTypeName)
                    || property.EnumMembers.Any(member => !CSharpIdentifierSanitizer.IsValidIdentifier(member))))
                throw new NotSupportedException($"Enum metadata for '{descriptor.TypeName}.{property.Name}' is not safe C# syntax.");
            if (property.Minimum > property.Maximum)
                throw new NotSupportedException($"Numeric metadata for '{descriptor.TypeName}.{property.Name}' has an invalid range.");
        }
    }

    private static bool IsQualifiedIdentifier(string? value)
        => !string.IsNullOrWhiteSpace(value)
        && value.Split('.').All(CSharpIdentifierSanitizer.IsValidIdentifier);

    private static string WriteAnimationInteger(
        DesignAnimationPropertyDescriptor descriptor,
        DesignPropertyValue value)
    {
        int number = Convert.ToInt32(value.Value, CultureInfo.InvariantCulture);
        ValidateAnimationNumber(descriptor, number);
        return number.ToString(CultureInfo.InvariantCulture);
    }

    private static string WriteAnimationNumber(
        DesignAnimationPropertyDescriptor descriptor,
        DesignPropertyValue value,
        string? runtimeTypeName)
    {
        double number = Convert.ToDouble(value.Value, CultureInfo.InvariantCulture);
        ValidateAnimationNumber(descriptor, number);

        bool requiresSingleLiteral = runtimeTypeName?.Split('.').Last() is "float" or "Single";
        if (requiresSingleLiteral)
        {
            float single = (float)number;
            if (!float.IsFinite(single) || single == 0f && number != 0d)
                throw new FormatException($"Property '{descriptor.Name}' cannot be represented as a finite Single value.");
        }

        string literal = number.ToString("R", CultureInfo.InvariantCulture);
        return requiresSingleLiteral ? literal + "f" : literal;
    }

    private static void ValidateAnimationNumber(
        DesignAnimationPropertyDescriptor descriptor,
        double number)
    {
        if (!double.IsFinite(number))
            throw new FormatException($"Property '{descriptor.Name}' must be finite.");
        if (number < descriptor.Minimum || number > descriptor.Maximum)
        {
            throw new FormatException(
                $"Property '{descriptor.Name}' must be between "
                + $"{descriptor.Minimum.ToString("R", CultureInfo.InvariantCulture)} and "
                + $"{descriptor.Maximum.ToString("R", CultureInfo.InvariantCulture)}.");
        }
    }

    private static string WriteColor(DesignPropertyValue value)
    {
        uint color = unchecked((uint)Convert.ToInt32(value.Value, CultureInfo.InvariantCulture));
        return $"System.Drawing.Color.FromArgb({color >> 24}, {(color >> 16) & 0xFF}, {(color >> 8) & 0xFF}, {color & 0xFF})";
    }

    private static bool TryWriteAnimationProperty(
        CodeWriter writer,
        string targetExpression,
        string propertyName,
        DesignPropertyValue value,
        string ownerName,
        DesignDocumentValidationResult validation,
        CSharpDesignerGenerationOptions options)
    {
        if (propertyName == AnimationRecipeDesignValue.PropertyName)
        {
            if (!AnimationRecipeDesignValue.TryRead(value, out string recipe, out string? error))
                validation.AddWarning($"Animation Recipe on '{ownerName}' was skipped: {error}");
            else
                writer.WriteLine($"        {targetExpression}.InteractionEffects.Add(new {AnimationRecipeDesignValue.EffectTypeName}({CSharpLiteralWriter.WriteStringLiteral(recipe)}));");
            return true;
        }
        if (string.Equals(propertyName, InteractionEffectDesignValue.PropertyName, StringComparison.Ordinal))
        {
            WriteInteractionEffects(writer, targetExpression, value, ownerName, validation, options);
            return true;
        }
        if (string.Equals(propertyName, LayoutTransitionDesignValue.PropertyName, StringComparison.Ordinal))
        {
            if (!LayoutTransitionDesignValue.TryRead(value, out bool enabled, out double duration, out string easing, out bool scope, out string? error))
                validation.AddWarning($"LayoutTransition on '{ownerName}' was skipped: {error}");
            else
                writer.WriteLine($"        {targetExpression}.LayoutTransition = new ModernFormsNext.Animations.LayoutTransition {{ Enabled = {(enabled ? "true" : "false")}, Duration = System.TimeSpan.FromMilliseconds({duration.ToString("R", CultureInfo.InvariantCulture)}), Easing = ModernFormsNext.Animations.Easings.{easing}{(scope ? ", ApplyToDescendants = true" : string.Empty)} }};");
            return true;
        }
        if (string.Equals(propertyName, VisualStateTransitionDesignValue.PropertyName, StringComparison.Ordinal))
        {
            if (!VisualStateTransitionDesignValue.TryRead(value, out var transitions, out string? error))
            {
                validation.AddWarning($"StyleTransitions on '{ownerName}' was skipped: {error}");
                return true;
            }
            foreach (DesignVisualStateTransition transition in transitions)
            {
                string brushPolicy = transition.BrushColorSpace == "Srgb" && !transition.EnableExtendedBrushMorphing
                    ? string.Empty
                    : $", BrushInterpolation = new ModernFormsNext.Animations.BrushInterpolationOptions {{ ColorSpace = ModernFormsNext.Animations.ColorInterpolationSpace.{transition.BrushColorSpace}, EnableExtendedMorphing = {(transition.EnableExtendedBrushMorphing ? "true" : "false")} }}";
                writer.WriteLine($"        {targetExpression}.StyleTransitions.Add(ModernFormsNext.Animations.VisualState.{transition.From}, ModernFormsNext.Animations.VisualState.{transition.To}, new ModernFormsNext.Animations.VisualStateTransition {{ Duration = System.TimeSpan.FromMilliseconds({transition.DurationMilliseconds.ToString("R", CultureInfo.InvariantCulture)}), Easing = ModernFormsNext.Animations.Easings.{transition.Easing}{brushPolicy} }});");
            }
            return true;
        }
        return false;
    }

    private static void ValidateEffectProperties(
        IReadOnlyDictionary<string, DesignPropertyValue> properties,
        params string[] supportedNames)
    {
        var supported = supportedNames.ToHashSet(StringComparer.Ordinal);
        string? unsupported = properties.Keys.FirstOrDefault(name => !supported.Contains(name));
        if (unsupported is not null)
            throw new NotSupportedException($"Property '{unsupported}' is not supported for this interaction effect.");
    }

    private static void WritePropertyAssignment(
        CodeWriter writer,
        string targetExpression,
        string propertyPath,
        DesignPropertyValue? value,
        string ownerName,
        DesignDocumentValidationResult validation)
    {
        try
        {
            writer.WriteLine($"        {targetExpression}.{propertyPath} = {CSharpLiteralWriter.WriteValue(value)};");
        }
        catch (NotSupportedException ex)
        {
            validation.AddWarning($"Property '{propertyPath}' on '{ownerName}' was skipped during code generation: {ex.Message}");
        }
        catch (FormatException ex)
        {
            validation.AddWarning($"Property '{propertyPath}' on '{ownerName}' was skipped during code generation because its value is not valid: {ex.Message}");
        }
        catch (InvalidCastException ex)
        {
            validation.AddWarning($"Property '{propertyPath}' on '{ownerName}' was skipped during code generation because its value cannot be converted: {ex.Message}");
        }
        catch (OverflowException ex)
        {
            validation.AddWarning($"Property '{propertyPath}' on '{ownerName}' was skipped during code generation because its value is outside the supported range: {ex.Message}");
        }
    }

    private static void WriteControlEvents(CodeWriter writer, DesignControlNode control, string controlExpression)
    {
        var emittedAny = false;

        foreach (var eventBinding in control.Events)
        {
            if (string.IsNullOrWhiteSpace(eventBinding.Value))
                continue;

            writer.WriteLine($"        {controlExpression}.{eventBinding.Key} += this.{eventBinding.Value};");
            emittedAny = true;
        }

        if (emittedAny)
            writer.WriteLine();
    }

    private static void WriteControlAdds(
        CodeWriter writer,
        IReadOnlyList<DesignControlNode> controls,
        string parentExpression,
        DesignControlNode? parentNode,
        IReadOnlyDictionary<DesignControlNode, string> controlExpressions,
        DesignDocumentValidationResult validation)
    {
        // Runtime ControlCollection uses its last index as the visual/docking front, whereas the
        // document stores the front-most node at index zero. Map that Z-order explicitly for
        // ordinary containers. Flow/table/tab collections are sequential content models, so their
        // authored order must stay forward and must not be affected by a global reversal.
        foreach (var control in EnumerateControlAddOrder(controls, parentNode))
        {
            if (IsSplitPanel(control))
            {
                var splitPanelExpression = parentExpression + (IsSplitPanel1(control) ? ".Panel1" : ".Panel2");
                WriteControlAdds(writer, control.Children, splitPanelExpression, control, controlExpressions, validation);
                continue;
            }

            var controlExpression = controlExpressions[control];
            if (control.IsInherited)
            {
                WriteControlAdds(writer, control.Children, controlExpression, control, controlExpressions, validation);
                continue;
            }
            var member = parentNode is not null ? DesignPageContainers.GetChildMember(parentNode, control) : null;
            if (member is "Content" or "Page" or "Flyout" or "Detail")
                writer.WriteLine($"        {parentExpression}.{member} = {controlExpression};");
            else if (member == "Pages")
                writer.WriteLine($"        {parentExpression}.Pages.Add({controlExpression});");
            else if (member == "RootPage")
            {
                // The retained root was admitted by NavigationPage(root), not Controls.Add.
            }
            else
            {
                var addCollection = IsTabPage(control) ? "TabPages" : "Controls";
                writer.WriteLine($"        {parentExpression}.{addCollection}.Add({controlExpression});");
            }
            WriteTableLayoutAssignments(writer, parentNode, parentExpression, control, controlExpression);
            WriteControlAdds(writer, control.Children, controlExpression, control, controlExpressions, validation);
            if (DesignPageContainers.IsType(control.TypeName, "TabbedPage") &&
                control.Properties.TryGetValue("SelectedIndex", out var selection))
                WritePropertyAssignment(writer, controlExpression, "SelectedIndex", selection, control.Name, validation);
        }
    }

    private static IEnumerable<DesignControlNode> EnumerateControlAddOrder(
        IReadOnlyList<DesignControlNode> controls,
        DesignControlNode? parentNode)
    {
        if (parentNode is not null && PreservesSequentialChildOrder(parentNode))
        {
            for (var index = 0; index < controls.Count; index++)
                yield return controls[index];

            yield break;
        }

        for (var index = controls.Count - 1; index >= 0; index--)
            yield return controls[index];
    }

    private static bool PreservesSequentialChildOrder(DesignControlNode node)
        => IsType(node, "FlowLayoutPanel")
        || IsType(node, "TableLayoutPanel")
        || IsType(node, "TabControl")
        || DesignPageContainers.IsType(node.TypeName, "TabbedPage");

    private static void WriteTableLayoutAssignments(
        CodeWriter writer,
        DesignControlNode? parentNode,
        string parentExpression,
        DesignControlNode control,
        string controlExpression)
    {
        if (parentNode is null || !IsType(parentNode, "TableLayoutPanel"))
            return;

        if (control.Properties.TryGetValue("TableColumn", out var column))
            writer.WriteLine($"        {parentExpression}.SetColumn({controlExpression}, {CSharpLiteralWriter.WriteValue(column)});");

        if (control.Properties.TryGetValue("TableRow", out var row))
            writer.WriteLine($"        {parentExpression}.SetRow({controlExpression}, {CSharpLiteralWriter.WriteValue(row)});");

        if (control.Properties.TryGetValue("TableColumnSpan", out var columnSpan))
            writer.WriteLine($"        {parentExpression}.SetColumnSpan({controlExpression}, {CSharpLiteralWriter.WriteValue(columnSpan)});");

        if (control.Properties.TryGetValue("TableRowSpan", out var rowSpan))
            writer.WriteLine($"        {parentExpression}.SetRowSpan({controlExpression}, {CSharpLiteralWriter.WriteValue(rowSpan)});");
    }

    private static bool IsSplitPanel(DesignControlNode node)
        => IsRole(node, DesignNodeRoleNames.SplitContainerPanel1)
        || IsRole(node, DesignNodeRoleNames.SplitContainerPanel2);

    private static bool IsSplitPanel1(DesignControlNode node)
        => IsRole(node, DesignNodeRoleNames.SplitContainerPanel1);

    private static bool IsTabPage(DesignControlNode node)
        => IsType(node, "TabPage");

    private static bool IsRole(DesignControlNode node, string role)
        => node.Properties.TryGetValue(DesignNodeRoleNames.RolePropertyName, out var property)
        && property.Value is string value
        && string.Equals(value, role, StringComparison.Ordinal);

    private static bool IsType(DesignControlNode node, string shortTypeName)
        => string.Equals(node.TypeName, shortTypeName, StringComparison.Ordinal)
        || node.TypeName.EndsWith("." + shortTypeName, StringComparison.Ordinal);

    private readonly struct CodeWriter
    {
        private readonly StringBuilder builder;
        private readonly string newline;

        public CodeWriter(StringBuilder builder, string newline)
        {
            this.builder = builder;
            this.newline = string.IsNullOrEmpty(newline) ? "\n" : newline;
        }

        public void WriteLine(string value = "")
        {
            builder.Append(value);
            builder.Append(newline);
        }
    }
}
