using System;
using System.Reflection;
using Xunit;
using Xunit.Abstractions;

namespace CodexEngine.Tests;

public class TypeInspector
{
    private readonly ITestOutputHelper _output;

    public TypeInspector(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void InspectMcpAssembly()
    {
        var asm = Assembly.Load("ModelContextProtocol");
        foreach (var type in asm.GetExportedTypes())
        {
            _output.WriteLine(type.FullName ?? "");
        }
    }
}
