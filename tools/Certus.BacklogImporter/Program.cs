using System.Text;
using Certus.BacklogImporter.Import;

namespace Certus.BacklogImporter;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (args.Length == 0)
        {
            Console.Error.WriteLine("Usage: Certus.BacklogImporter preview|apply [--backlog <path>] [--repository <owner/name>] [--project <name>]");
            return 1;
        }

        return args[0].ToLowerInvariant() switch
        {
            "preview" => await PreviewCommand.RunAsync(args.Skip(1).ToArray()),
            "apply" => await ApplyCommand.RunAsync(args.Skip(1).ToArray()),
            _ => WriteUnknownCommand(args[0])
        };
    }

    private static int WriteUnknownCommand(string command)
    {
        Console.Error.WriteLine($"Unknown command: {command}");
        Console.Error.WriteLine("Usage: Certus.BacklogImporter preview|apply");
        return 1;
    }
}
