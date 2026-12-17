#!/usr/bin/env dotnet
#:include constants.cs
#:include scrapper.cs
#:include mapper.cs
#:include generator.cs

// Resolves the folder that contains this script, no matter the current working directory.
static string? FindScriptDirectoryFrom(string path)
{
    var directory = new DirectoryInfo(path);
    while (directory is not null)
    {
        // The script is inside the "tools" folder of the repository.
        var toolsCandidate = Path.Combine(directory.FullName, "tools", "main.cs");
        if (File.Exists(toolsCandidate))
        {
            return Path.GetDirectoryName(toolsCandidate);
        }
        // The script runs from an "obj" folder inside "tools"; the source files are copied next to the binaries.
        if (
            File.Exists(Path.Combine(directory.FullName, "main.cs"))
            && File.Exists(Path.Combine(directory.FullName, "scrapper.cs"))
        )
        {
            return directory.FullName;
        }
        directory = directory.Parent;
    }
    return null;
}

var scriptDirectory =
    FindScriptDirectoryFrom(AppContext.BaseDirectory)
    ?? FindScriptDirectoryFrom(Directory.GetCurrentDirectory())
    ?? Directory.GetCurrentDirectory();
var outputPath = Path.Combine(scriptDirectory, ScriptConstants.DEFAULT_OUTPUT_PATH);
var clean = true;

foreach (var arg in args)
{
    switch (arg)
    {
        case "--src":
            // Write the files directly into the library project.
            // Stale generated files are removed during the process.
            outputPath = Path.Combine(
                scriptDirectory,
                "..",
                "src",
                "library",
                ScriptConstants.PROJECT_NAME
            );
            clean = false;
            break;
        case "--no-clean":
            clean = false;
            break;
        default:
            outputPath = arg;
            clean = false;
            break;
    }
}

Console.WriteLine("Scraping Telegram Bot API Definitions...");
// The definitions are mapped (v3) into class definitions and then written as C# files.
var definitions = await Scrapper.ScrapBotApiDefinitions();
Console.WriteLine();

Console.WriteLine("Mapping models...");
var modelClasses = definitions.MapTypesIntoClasses().ToList();
Console.WriteLine("Mapping extension methods...");

try
{
    var methodClasses = definitions.MapMethodsIntoClasses().ToList();
    Console.WriteLine("Mapping constants...");
    var constants = definitions.MapConstantsIntoClasses().ToList();
    Console.WriteLine();
    var classFiles = modelClasses.Concat(methodClasses).Concat(constants);
    Console.WriteLine("Generating classes into {0}...", Path.GetFullPath(outputPath));
    Generator.GenerateClasses(classFiles, Path.GetFullPath(outputPath), clean);
    Console.WriteLine("Done!");
}
catch (Exception exp)
{
    Console.WriteLine(exp.Message);
    throw;
}

