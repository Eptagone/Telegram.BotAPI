#:package Humanizer.Core@3.0.10
#:include models.cs
#:include constants.cs

using System.Text;
using Humanizer;

static class Generator
{
    /// <summary>
    /// Marker written in every generated file. It is also used to detect stale generated files.
    /// </summary>
    const string AUTO_GENERATED_MARKER = "//* This file is auto-generated.";

    public static void GenerateClasses(
        IEnumerable<ClassDefinition> classes,
        string outputPath,
        bool clean = false
    )
    {
        if (clean && Directory.Exists(outputPath))
        {
            Console.WriteLine("Cleaning output folder {0}...", outputPath);
            Directory.Delete(outputPath, true);
        }

        var writtenFiles = new List<string>();
        foreach (var @class in classes)
        {
            var builder = new StringBuilder();
            builder.AppendLine("// Copyright (c) 2026 Quetzal Rivera.");
            builder.AppendLine(
                "// Licensed under the MIT License, See LICENCE in the project root for license information."
            );
            builder.AppendLine(AUTO_GENERATED_MARKER + " Don't edit it manually!");
            builder.AppendLine();
            var usings = @class.Usings.Where(u => u != @class.Namespace);
            if (
                @class.ClassType == ClassModelType.BaseModel
                || @class.ClassType == ClassModelType.BaseInterface
            )
            {
                builder.AppendLine($"using {ScriptConstants.PROJECT_NAME}.Converters;");
                if (!usings.Any())
                {
                    builder.AppendLine();
                }
            }
            if (usings.Any())
            {
                foreach (var @using in usings)
                {
                    builder.AppendLine($"using {@using};");
                }
                builder.AppendLine();
            }
            builder.AppendLine($"namespace {@class.Namespace};");
            builder.AppendLine();
            builder.AppendLine("/// <summary>");
            foreach (var docLine in @class.Description)
            {
                builder.AppendLine($"/// {docLine}");
            }
            builder.AppendLine("/// </summary>");
            // Open the class according to its type
            switch (@class.ClassType)
            {
                case ClassModelType.ExtensionMethods:
                case ClassModelType.Constants:
                    builder.AppendLine($"public static partial class {@class.Name}");
                    break;
                case ClassModelType.BaseModel:
                    builder.AppendLine($"[JsonConverter(typeof({ConverterName(@class)}))]");
                    builder.AppendLine($"public abstract partial class {@class.Name}");
                    break;
                case ClassModelType.BaseInterface:
                    builder.AppendLine($"[JsonConverter(typeof({ConverterName(@class)}))]");
                    builder.AppendLine($"public interface {@class.Name}");
                    break;
                case ClassModelType.Converter:
                    WriteConverter(builder, @class);
                    break;
                default:
                    builder.Append($"public class {@class.Name}");
                    var baseClassName =
                        @class.ClassType == ClassModelType.MethodArgumentsWithAttachments
                            ? "AttachedFilesArgsBase"
                            : @class.BaseClass?.Name;
                    var inheritance = new List<string>();
                    if (!string.IsNullOrEmpty(baseClassName))
                    {
                        inheritance.Add(baseClassName);
                    }
                    inheritance.AddRange(@class.Interfaces ?? []);
                    if (inheritance.Any())
                    {
                        builder.Append($" : {string.Join(", ", inheritance)}");
                    }
                    builder.AppendLine();
                    break;
            }
            if (@class.ClassType != ClassModelType.Converter)
            {
                builder.AppendLine("{");
            }

            // Render extension methods
            foreach (var method in @class.Methods)
            {
                foreach (var isAsync in new[] { false, true })
                {
                    var returnType = isAsync ? $"Task<{method.ReturnType}>" : method.ReturnType;
                    var classMethodName = isAsync ? $"{method.Name}Async" : method.Name;
                    builder.AppendLine("\t/// <summary>");
                    foreach (var docLine in method.Description)
                    {
                        builder.AppendLine($"\t/// {docLine}");
                    }
                    builder.AppendLine("\t/// </summary>");
                    builder.AppendLine(
                        "\t/// <param name=\"client\">The <see cref=\"ITelegramBotClient\"/> instance.</param>"
                    );
                    foreach (var param in method.Parameters)
                    {
                        builder.AppendLine(
                            $"\t/// <param name=\"{param.Name}\">{string.Join(' ', param.Description)}</param>"
                        );
                    }
                    if (isAsync)
                    {
                        builder.AppendLine(
                            "\t/// <param name=\"cancellationToken\">The cancellation token to cancel operation.</param>"
                        );
                    }
                    builder.AppendLine(
                        "\t/// <exception cref=\"ArgumentNullException\">Thrown if <paramref name=\"client\"/> is <c>null</c>.</exception>"
                    );
                    builder.AppendLine(
                        "\t/// <exception cref=\"BotRequestException\">Thrown if the request to the Telegram Bot API fails.</exception>"
                    );
                    // TODO: Generate a proper returns tag
                    builder.AppendLine($"\t/// <returns></returns>");
                    var returnTemplate =
                        method.ReturnType == "TResult" ? "<TResult>" : string.Empty;
                    builder.Append(
                        $"\tpublic static {returnType} {classMethodName}{returnTemplate}(this ITelegramBotClient client{string.Join(string.Empty, method.Parameters.Select(p => $", {p.WriteParam()}"))}{(isAsync ? ", CancellationToken cancellationToken = default" : string.Empty)})"
                    );

                    if (isAsync)
                    {
                        builder.AppendLine();
                        builder.AppendLine("\t{");
                        builder.AppendLine($"\t\tif (client is null)");
                        builder.AppendLine($"\t\t{{");
                        builder.AppendLine(
                            $"\t\t\tthrow new ArgumentNullException(nameof(client));"
                        );
                        builder.AppendLine($"\t\t}}");
                        builder.AppendLine();

                        if (method.Parameters.Any())
                        {
                            if (method.Parameters.First().Name != "args")
                            {
                                var argsClass = classes.FirstOrDefault(c =>
                                    c.Name == $"{classMethodName}Args"
                                );
                                if (argsClass == null)
                                {
                                    builder.AppendLine(
                                        $"\t\tvar args = new Dictionary<string, object>()"
                                    );
                                    builder.AppendLine("\t\t{");
                                    var rParamList = new List<string>();
                                    foreach (
                                        var param in method.Parameters.Where(p => p.IsRequired)
                                    )
                                    {
                                        var paramName = param.Name.Pascalize();
                                        if (param.IsRequired)
                                        {
                                            var propDef =
                                                $"{{ PropertyNames.{paramName}, {param.Name}";
                                            if (CanBeNull(param.Type))
                                            {
                                                propDef +=
                                                    $" ?? throw new ArgumentNullException(nameof({param.Name}))";
                                            }
                                            propDef += " }";
                                            rParamList.Add(propDef);
                                        }
                                    }
                                    if (rParamList.Any())
                                    {
                                        builder.AppendLine(
                                            $"\t\t\t{string.Join(",\n\t\t\t", rParamList)}"
                                        );
                                    }
                                    builder.AppendLine("\t\t};");
                                    foreach (
                                        var param in method.Parameters.Where(p => !p.IsRequired)
                                    )
                                    {
                                        var paramName = param.Name.Pascalize();
                                        builder.AppendLine($"\t\tif ({param.Name} is not null)");
                                        builder.AppendLine($"\t\t{{");
                                        if (param.Name == "files")
                                        {
                                            builder.AppendLine("\t\t\tforeach (var file in files)");
                                            builder.AppendLine("\t\t\t{");
                                            builder.AppendLine(
                                                "\t\t\t\targs.Add(file.Key, file.Value);"
                                            );
                                            builder.AppendLine("\t\t\t}");
                                        }
                                        else
                                        {
                                            builder.AppendLine(
                                                $"\t\t\targs.Add(PropertyNames.{paramName}, {param.Name});"
                                            );
                                        }
                                        builder.AppendLine($"\t\t}}");
                                    }
                                }

                                builder.AppendLine();
                            }

                            builder.AppendLine(
                                $"\t\treturn client.CallMethodAsync<{method.ReturnType}>(MethodNames.{method.Name}, args, cancellationToken);"
                            );
                        }
                        else
                        {
                            builder.AppendLine(
                                $"\t\treturn client.CallMethodAsync<{method.ReturnType}>(MethodNames.{method.Name}, cancellationToken: cancellationToken);"
                            );
                        }
                        builder.AppendLine("\t}");
                    }
                    else
                    {
                        builder.AppendLine(" =>");
                        builder.AppendLine(
                            $"\t\tclient.{classMethodName}Async{returnTemplate}({string.Join(", ", method.Parameters.Select(p => p.Name))}).GetAwaiter().GetResult();"
                        );
                    }

                    builder.AppendLine();
                }
            }

            // Render a constructor if the class requires it
            switch (@class.ClassType)
            {
                case ClassModelType.MethodArguments:
                case ClassModelType.MethodArgumentsWithAttachments:
                case ClassModelType.ModelWithConstructor:
                    // Get required properties
                    var requiredProperties = @class.Properties.Where(p =>
                        p.IsRequired && string.IsNullOrEmpty(p.Value)
                    );
                    if (requiredProperties.Any())
                    {
                        // Create parameters for the constructor
                        var parametersCombinations = requiredProperties
                            .Select(p =>
                                p.Types.Select(t => new ClassMethodParameterDefinition(
                                    p.Name.Camelize(),
                                    p.Description,
                                    t,
                                    true
                                ))
                            )
                            .Aggregate(
                                (IEnumerable<IEnumerable<ClassMethodParameterDefinition>>)
                                    new[] { Enumerable.Empty<ClassMethodParameterDefinition>() },
                                (acc, cur) =>
                                    from a in acc
                                    from b in cur
                                    select a.Concat(new[] { b })
                            );

                        // Render the constructor
                        foreach (var parameters in parametersCombinations)
                        {
                            builder.AppendLine("\t/// <summary>");
                            builder.AppendLine(
                                $"\t/// Initializes a new instance of the <see cref=\"{@class.Name}\"/> class."
                            );
                            builder.AppendLine("\t/// </summary>");
                            foreach (var param in parameters)
                            {
                                builder.AppendLine(
                                    $"\t/// <param name=\"{param.Name}\">{string.Join(' ', param.Description)}</param>"
                                );
                            }
                            builder.AppendLine(
                                $"\tpublic {@class.Name}({string.Join(", ", parameters.Select(p => p.WriteParam()))})"
                            );
                            builder.AppendLine("\t{");
                            foreach (var param in parameters)
                            {
                                builder.Append($"\t\tthis.{param.Name.Pascalize()} = {param.Name}");
                                if (CanBeNull(param.Type))
                                {
                                    builder.Append(
                                        $" ?? throw new ArgumentNullException(nameof({param.Name}))"
                                    );
                                }
                                builder.AppendLine(";");
                            }
                            builder.AppendLine("\t}");
                            builder.AppendLine();
                        }
                    }
                    break;
            }

            // Render constants
            if (@class.ClassType == ClassModelType.Constants)
            {
                builder.AppendLine(
                    "#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member"
                );
                // Render constants
                foreach (var item in @class.Properties)
                {
                    builder.AppendLine($"\tpublic const string {item.Name} = \"{item.Value}\";");
                }
                builder.AppendLine(
                    "#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member"
                );
            }
            // or properties
            else if (@class.ClassType != ClassModelType.Converter)
            {
                foreach (var prop in @class.Properties)
                {
                    var baseProp = @class.BaseClass?.Properties.FirstOrDefault(p =>
                        p.Name == prop.Name
                    );
                    if (baseProp?.IsAbstract == false)
                    {
                        continue;
                    }
                    var typeName = prop.Types.Count() == 1 ? prop.Types.First() : "object";
                    if (!prop.IsRequired)
                    {
                        typeName += "?";
                    }
                    builder.AppendLine($"\t/// <summary>");
                    foreach (var docLine in prop.Description)
                    {
                        builder.AppendLine($"\t/// {docLine}");
                    }
                    builder.AppendLine($"\t/// </summary>");
                    builder.AppendLine($"\t[JsonPropertyName(PropertyNames.{prop.Name})]");
                    if (@class.ClassType == ClassModelType.BaseInterface)
                    {
                        // Interfaces don't support modifiers, null-forgiving operators nor default values.
                        builder.Append($"\t{typeName} {WritePropName(prop.Name, @class)} {{ get; ");
                        builder.AppendLine(prop.IsReadOnly ? $"}}" : $"set; }}");
                    }
                    else if (prop.IsAbstract)
                    {
                        builder.Append($"\tpublic abstract {typeName} {prop.Name} {{ get; ");
                        if (prop.IsReadOnly)
                        {
                            builder.AppendLine($"}}");
                        }
                        else
                        {
                            builder.AppendLine($"set; }}");
                        }
                    }
                    else
                    {
                        if (baseProp != null)
                        {
                            builder.Append($"\tpublic override {typeName} {prop.Name}");
                        }
                        else
                        {
                            builder.Append(
                                $"\tpublic {typeName} {WritePropName(prop.Name, @class)}"
                            );
                        }
                        if (string.IsNullOrEmpty(prop.Value))
                        {
                            builder.Append(@" { get; set; }");
                            if (
                                (
                                    @class.ClassType == ClassModelType.Model
                                    || @class.ClassType == ClassModelType.BaseModel
                                )
                                && prop.IsRequired
                                && CanBeNull(typeName)
                            )
                            {
                                builder.Append(" = null!;");
                            }
                            builder.AppendLine();
                        }
                        else
                        {
                            builder.AppendLine($" => {WriteValue(prop.Value)};");
                        }
                    }

                    builder.AppendLine();
                }
            }

            // Close the class
            if (@class.ClassType != ClassModelType.Converter)
            {
                builder.AppendLine("}");
            }
            // Build the final string
            var finalString = builder
                .ToString()
                // Remove empty lines at the end of the class
                .Replace(
                    $"{Environment.NewLine}{Environment.NewLine}}}",
                    $"{Environment.NewLine}}}"
                )
                // Replace tabs with 4 spaces
                .Replace("\t", "    ")
                // Replace CRLF with LF
                .Replace("\r\n", "\n");

            // Write the file
            var filePath = Path.Combine(outputPath, @class.FileName);
            var directoryPath = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directoryPath))
            {
                if (!Directory.Exists(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }
            }

            Console.Write("Writing file {0}...", filePath);
            File.WriteAllText(filePath, finalString);
            Console.WriteLine("Done!");
            writtenFiles.Add(@class.FileName);
        }

        RemoveStaleGeneratedFiles(outputPath, writtenFiles);
    }

    /// <summary>
    /// Returns the name of the JSON converter associated to a base model or interface.
    /// </summary>
    /// <param name="class">The base model or interface definition.</param>
    static string ConverterName(ClassDefinition @class)
    {
        // Interfaces are named with an "I" prefix but their converters are named after the group.
        var groupName =
            @class.ClassType == ClassModelType.BaseInterface && @class.Name.StartsWith('I')
                ? @class.Name.Substring(1)
                : @class.Name;
        return $"{groupName}Converter";
    }

    /// <summary>
    /// Writes the body of a JSON converter class.
    /// </summary>
    /// <param name="builder">The string builder used to render the class.</param>
    /// <param name="class">The converter class definition.</param>
    static void WriteConverter(StringBuilder builder, ClassDefinition @class)
    {
        var targetName = @class.BaseClass?.Name ?? @class.Name;
        var propertyName = @class.Properties.FirstOrDefault()?.Name ?? "Type";

        builder.AppendLine(
            $"public sealed class {@class.Name} : DiscriminatorJsonConverter<{targetName}>"
        );
        builder.AppendLine("{");
        builder.AppendLine("\t/// <inheritdoc />");
        builder.AppendLine($"\tpublic override string PropertyName => PropertyNames.{propertyName};");

        // RichText values can also be plain strings or arrays of RichText.
        if (targetName == "RichText")
        {
            builder.AppendLine();
            builder.AppendLine("\t/// <inheritdoc/>");
            builder.AppendLine(
                "\tpublic override RichText? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>"
            );
            builder.AppendLine("\t\treader.TokenType switch");
            builder.AppendLine("\t\t{");
            builder.AppendLine(
                "\t\t\tJsonTokenType.StartArray => new RichTextArray(JsonSerializer.Deserialize<RichText[]>(ref reader, options)!),"
            );
            builder.AppendLine(
                "\t\t\tJsonTokenType.String => new RichTextPlainText(reader.GetString()!),"
            );
            builder.AppendLine(
                "\t\t\tJsonTokenType.StartObject => base.Read(ref reader, typeToConvert, options),"
            );
            builder.AppendLine(
                "\t\t\t_ => throw new JsonException($\"Failed to deserialize RichText. Unexpected token {reader.TokenType}\")"
            );
            builder.AppendLine("\t\t};");
            builder.AppendLine();
            builder.AppendLine("\t/// <inheritdoc/>");
            builder.AppendLine(
                "\tpublic override void Write(Utf8JsonWriter writer, RichText value, JsonSerializerOptions options)"
            );
            builder.AppendLine("\t{");
            builder.AppendLine("\t\tif (value is RichTextArray array)");
            builder.AppendLine("\t\t{");
            builder.AppendLine(
                "\t\t\tJsonSerializer.Serialize(writer, (IEnumerable<RichText>)array, options);"
            );
            builder.AppendLine("\t\t}");
            builder.AppendLine("\t\telse if (value is RichTextPlainText plainText)");
            builder.AppendLine("\t\t{");
            builder.AppendLine("\t\t\tJsonSerializer.Serialize(writer, (string)plainText, options);");
            builder.AppendLine("\t\t}");
            builder.AppendLine("\t\telse");
            builder.AppendLine("\t\t{");
            builder.AppendLine("\t\t\tbase.Write(writer, value, options);");
            builder.AppendLine("\t\t}");
            builder.AppendLine("\t}");
        }

        builder.AppendLine("}");
    }

    /// <summary>
    /// Deletes the generated files that weren't regenerated in this run.
    /// </summary>
    /// <param name="outputPath">The output folder.</param>
    /// <param name="writtenFiles">The list of generated file names, relative to the output folder.</param>
    static void RemoveStaleGeneratedFiles(string outputPath, IEnumerable<string> writtenFiles)
    {
        if (!Directory.Exists(outputPath))
        {
            return;
        }
        var expectedFiles = writtenFiles
            .Select(f => f.Replace('\\', '/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var filePath in Directory.EnumerateFiles(
            outputPath,
            "*.cs",
            SearchOption.AllDirectories
        ))
        {
            string content;
            try
            {
                content = File.ReadAllText(filePath);
            }
            catch (IOException)
            {
                continue;
            }
            // Only files that were generated in a previous run can be removed.
            if (!content.Contains(AUTO_GENERATED_MARKER))
            {
                continue;
            }
            var relativePath = Path
                .GetRelativePath(outputPath, filePath)
                .Replace('\\', '/');
            if (expectedFiles.Contains(relativePath))
            {
                continue;
            }
            Console.WriteLine("Removing stale file {0}", filePath);
            File.Delete(filePath);
        }

        // Remove the folders left empty after the cleanup.
        foreach (var directory in Directory
            .GetDirectories(outputPath, "*", SearchOption.AllDirectories)
            .OrderByDescending(d => d.Length)
        )
        {
            if (!Directory.EnumerateFileSystemEntries(directory).Any())
            {
                Directory.Delete(directory);
            }
        }
    }

    /// <summary>
    /// Formats a property name.
    /// </summary>
    /// <param name="propName">The property name to format.</param>
    /// <param name="class">The class that contains the property.</param>
    static string WritePropName(string propName, ClassDefinition @class)
    {
        if (@class.Name == propName)
        {
            return @class.Name switch
            {
                "ForceReply" => "ForceReplyFlag",
                "MessageId" => "Id",
                "Gifts" => "GiftList",
                _ => throw new Exception($"Invalid property name: {propName}"),
            };
        }
        return propName;
    }

    /// <summary>
    /// Formats a parameter for a method.
    /// </summary>
    /// <param name="param">The parameter to format.</param>
    static string WriteParam(this ClassMethodParameterDefinition param)
    {
        var builder = new StringBuilder();
        var isFiles = param.Name == "files";
        builder.Append(param.Type);
        if (!isFiles && !param.IsRequired && param.Name != "cancellationToken")
        {
            builder.Append("?");
        }
        builder.Append(' ');
        builder.Append(param.Name);
        if (!param.IsRequired)
        {
            builder.Append(" = null");
        }

        return builder.ToString();
    }

    /// <summary>
    /// Formats a value for a property.
    /// </summary>
    /// <param name="value">The value to format.</param>
    static string WriteValue(string value)
    {
        if (value == "true")
        {
            return value;
        }
        else
        {
            return $"\"{value}\"";
        }
    }

    /// <summary>
    /// Checks if a type can be null.
    /// </summary>
    static bool CanBeNull(string typeName)
    {
        return typeName == "string" || typeName == "object" || char.IsUpper(typeName[0]);
    }
}
