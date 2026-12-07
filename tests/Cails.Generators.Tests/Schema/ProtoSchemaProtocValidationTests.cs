using System.Diagnostics;
using System.Text;
using Cails.Generators.Emission;
using Cails.Generators.Tests.Helpers;
using Xunit;

namespace Cails.Generators.Tests.Schema;

public sealed class ProtoSchemaProtocValidationTests
{
    [Fact]
    public async Task GeneratedSchemaProtoWithCollectionsMapsAndEnumsCompilesCleanlyWithProtoc()
    {
        const string source = """
            using System.Collections.Generic;
            using Cails.Core.Attributes;

            namespace ProtoValidApp;

            public enum Priority { Low = 0, High = 1 }

            public sealed record TaskItem(int Id, string Title, Priority Priority, List<string> Tags, Dictionary<string, int> Counts);

            [CailsService]
            public sealed class TaskService
            {
                public List<TaskItem> ListTasks(Dictionary<string, string> filters) => [];
                public Dictionary<string, TaskItem> IndexTasks(List<int> ids) => new();
            }
            """;

        var compilation = RoslynTestHost.CreateCompilation(source, "ProtoValidApp");
        var files = TypeScriptBundleBuilder.GenerateFromCompilation(compilation);
        var protoFile = Assert.Single(files, f => f.RelativePath == "schema.proto");

        Assert.Contains("repeated ", protoFile.Content, StringComparison.Ordinal);
        Assert.Contains("map<string, ", protoFile.Content, StringComparison.Ordinal);
        Assert.Contains("sint32 ", protoFile.Content, StringComparison.Ordinal);

        var protocPath = File.Exists("/usr/bin/protoc") ? "/usr/bin/protoc" : null;
        if (protocPath is null) { return; }

        var tempDir = Path.Combine(Path.GetTempPath(), $"cails-protoc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var schemaPath = Path.Combine(tempDir, "schema.proto");
            var descPath = Path.Combine(tempDir, "schema.pb");
            await File.WriteAllTextAsync(schemaPath, protoFile.Content, new UTF8Encoding(false));

            var psi = new ProcessStartInfo(protocPath)
            {
                WorkingDirectory = tempDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            psi.ArgumentList.Add($"-I{tempDir}");
            psi.ArgumentList.Add($"--descriptor_set_out={descPath}");
            psi.ArgumentList.Add(schemaPath);

            using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to start protoc.");
            var stdOut = await proc.StandardOutput.ReadToEndAsync();
            var stdErr = await proc.StandardError.ReadToEndAsync();
            await proc.WaitForExitAsync();

            Assert.True(proc.ExitCode == 0, $"protoc rejected generated schema.proto:\n{stdOut}\n{stdErr}\n--- schema.proto ---\n{protoFile.Content}");
            Assert.True(File.Exists(descPath) && new FileInfo(descPath).Length > 0);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
