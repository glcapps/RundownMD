using RundownMD;

namespace RundownMD.Tests;

public class RealVersoOutputParsingTests
{
    [Fact]
    public void Parse_VersoRuntimeOutputShape_MapsMimeTypeAndContent()
    {
        const string json = """
        {
          "verso": "1.0",
          "metadata": {},
          "cells": [
            {
              "id": "cell-1",
              "type": "code",
              "language": "javascript",
              "source": "console.log(16);",
              "outputs": [
                {
                  "mimeType": "text/plain",
                  "content": "16"
                }
              ]
            }
          ]
        }
        """;

        var result = VersoNotebookJsonAdapter.Parse(json);

        Assert.True(result.Success);
        var code = Assert.IsType<CodeBlock>(Assert.Single(result.Value!.Blocks));
        var output = Assert.Single(code.Outputs);
        Assert.Equal("value", output.Kind);
        Assert.Equal("text", output.FormatRaw);
        Assert.Equal("16", output.Source);
        Assert.Equal("text/plain", output.ExtraSettings["mimeType"]);
    }
}
