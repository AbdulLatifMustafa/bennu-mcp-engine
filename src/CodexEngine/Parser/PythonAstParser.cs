using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodexEngine.Parser;

public static class PythonAstParser
{
    public static RichAstNode Parse(string rawCode, string filePath = "")
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return new RichAstNode(RichAstNodeKind.Module, "module", "", 1, 0, 1, 0, Array.Empty<RichAstNode>());
        }

        var lines = rawCode.Split('\n');
        // Parse into a flat list of annotated lines, then build nested tree
        var flatNodes = BuildFlatNodes(lines);
        var nested = NestByIndentation(flatNodes, 0, flatNodes.Count);
        return new RichAstNode(RichAstNodeKind.Module, "module", rawCode, 1, 0, lines.Length, lines[^1].Length, nested);
    }

    private record FlatNode(
        RichAstNodeKind Kind,
        string Name,
        string RawText,
        int StartLine,
        int StartColumn,
        int EndLine,
        int EndColumn,
        int Indent,
        string? TypeAnnotation,
        string? ExtraDetail,
        List<RichAstNode> InlineChildren
    );

    private static List<FlatNode> BuildFlatNodes(string[] lines)
    {
        var result = new List<FlatNode>();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string trimmed = line.Trim();
            int lineNum = i + 1;
            int indent = line.Length - line.TrimStart().Length;

            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith("#"))
                continue;

            // Decorators
            if (trimmed.StartsWith("@"))
            {
                string decName = trimmed[1..].Split('(')[0].Trim();
                result.Add(new FlatNode(RichAstNodeKind.Decorator, decName, trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Function Definition
            var fnMatch = Regex.Match(trimmed, @"^(async\s+)?def\s+([a-zA-Z_][a-zA-Z0-9_]*)\s*\((.*?)\)(\s*->\s*([^:]+))?:");
            if (fnMatch.Success)
            {
                bool isAsync = fnMatch.Groups[1].Success;
                string fnName = fnMatch.Groups[2].Value;
                string paramsStr = fnMatch.Groups[3].Value;
                string returnType = fnMatch.Groups[5].Success ? fnMatch.Groups[5].Value.Trim() : "Any";

                var paramNodes = ParseParameters(paramsStr, lineNum, indent);
                result.Add(new FlatNode(
                    isAsync ? RichAstNodeKind.AsyncFunctionDef : RichAstNodeKind.FunctionDef,
                    fnName, trimmed, lineNum, indent, lineNum, line.Length, indent,
                    returnType, null, paramNodes
                ));
                continue;
            }

            // Class Definition
            var classMatch = Regex.Match(trimmed, @"^class\s+([a-zA-Z_][a-zA-Z0-9_]*)(\s*\((.*?)\))?:");
            if (classMatch.Success)
            {
                string className = classMatch.Groups[1].Value;
                string baseClasses = classMatch.Groups[3].Success ? classMatch.Groups[3].Value : "";
                result.Add(new FlatNode(RichAstNodeKind.ClassDef, className, trimmed, lineNum, indent, lineNum, line.Length, indent, null, baseClasses, new List<RichAstNode>()));
                continue;
            }

            // Import statements
            if (trimmed.StartsWith("import ") || trimmed.StartsWith("from "))
            {
                result.Add(new FlatNode(RichAstNodeKind.ImportStatement, trimmed, trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Assignments: x: int = 10 or x = y + 1 (excluding ==, !=, <=, >=)
            var assignMatch = Regex.Match(trimmed, @"^([a-zA-Z_][a-zA-Z0-9_]*)(\s*:\s*([a-zA-Z0-9_\[\], ]+))?\s*(?<![!<>=])=(?!=)\s*(.+)");
            if (assignMatch.Success)
            {
                string varName = assignMatch.Groups[1].Value;
                string? typeAnnot = assignMatch.Groups[3].Success ? assignMatch.Groups[3].Value.Trim() : null;
                string rhsExpr = assignMatch.Groups[4].Value.Trim();
                var rhsChildren = ExtractRhsIdentifiersAndCalls(rhsExpr, lineNum, indent);
                result.Add(new FlatNode(RichAstNodeKind.Assignment, varName, trimmed, lineNum, indent, lineNum, line.Length, indent, typeAnnot, rhsExpr, rhsChildren));
                continue;
            }

            // Control flow
            if (trimmed.StartsWith("if ") || trimmed.StartsWith("elif "))
            {
                result.Add(new FlatNode(RichAstNodeKind.IfStatement, "if", trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }
            if (trimmed.StartsWith("else:"))
            {
                result.Add(new FlatNode(RichAstNodeKind.ElseClause, "else", trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }
            if (trimmed.StartsWith("for ") || trimmed.StartsWith("while "))
            {
                result.Add(new FlatNode(RichAstNodeKind.ForStatement, "loop", trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Return statement
            if (trimmed.StartsWith("return "))
            {
                string retExpr = trimmed["return ".Length..].Trim();
                var rhsChildren = ExtractRhsIdentifiersAndCalls(retExpr, lineNum, indent);
                result.Add(new FlatNode(RichAstNodeKind.ReturnStatement, "return", trimmed, lineNum, indent, lineNum, line.Length, indent, null, retExpr, rhsChildren));
                continue;
            }

            // Standalone function calls e.g. exec(cleaned)
            var callMatch = Regex.Match(trimmed, @"^([a-zA-Z_][a-zA-Z0-9_\.]*)(\s*\((.*?)\))");
            if (callMatch.Success)
            {
                string callee = callMatch.Groups[1].Value;
                string args = callMatch.Groups[3].Value;
                var argNodes = ExtractRhsIdentifiersAndCalls(args, lineNum, indent);
                result.Add(new FlatNode(RichAstNodeKind.Call, callee, trimmed, lineNum, indent, lineNum, line.Length, indent, null, args, argNodes));
                continue;
            }
        }

        return result;
    }

    /// <summary>
    /// Builds a nested AST from a flat list of indentation-annotated nodes.
    /// Nodes at indent > parentIndent are treated as children of the most recent
    /// FunctionDef/ClassDef/IfStatement at a lower indent level.
    /// </summary>
    private static List<RichAstNode> NestByIndentation(List<FlatNode> nodes, int start, int end)
    {
        var result = new List<RichAstNode>();
        int i = start;

        while (i < end)
        {
            var current = nodes[i];

            // Find the extent of this node's children: all subsequent nodes with strictly greater indent
            int childStart = i + 1;
            int childEnd = childStart;
            while (childEnd < end && nodes[childEnd].Indent > current.Indent)
                childEnd++;

            // Build children recursively (only for scope-creating nodes)
            List<RichAstNode> children;
            if (current.Kind is RichAstNodeKind.FunctionDef or RichAstNodeKind.AsyncFunctionDef or RichAstNodeKind.ClassDef)
            {
                // Inline children (parameters) + nested body children
                children = new List<RichAstNode>(current.InlineChildren);
                children.AddRange(NestByIndentation(nodes, childStart, childEnd));
            }
            else if (current.Kind is RichAstNodeKind.Assignment or RichAstNodeKind.ReturnStatement or RichAstNodeKind.Call)
            {
                children = current.InlineChildren;
            }
            else
            {
                children = new List<RichAstNode>(current.InlineChildren);
                children.AddRange(NestByIndentation(nodes, childStart, childEnd));
            }

            result.Add(new RichAstNode(
                current.Kind,
                current.Name,
                current.RawText,
                current.StartLine,
                current.StartColumn,
                current.EndLine,
                current.EndColumn,
                children,
                TypeAnnotation: current.TypeAnnotation,
                ExtraDetail: current.ExtraDetail
            ));

            i = childEnd;
        }

        return result;
    }

    private static List<RichAstNode> ParseParameters(string paramsStr, int line, int col)
    {
        var list = new List<RichAstNode>();
        if (string.IsNullOrWhiteSpace(paramsStr)) return list;

        var parts = paramsStr.Split(',');
        foreach (var p in parts)
        {
            string trimmed = p.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed == "self" || trimmed == "cls") continue;

            var paramMatch = Regex.Match(trimmed, @"^([a-zA-Z_][a-zA-Z0-9_]*)(\s*:\s*([a-zA-Z0-9_\[\], ]+))?");
            if (paramMatch.Success)
            {
                string pName = paramMatch.Groups[1].Value;
                string typeAnnot = paramMatch.Groups[3].Success ? paramMatch.Groups[3].Value.Trim() : "Any";
                list.Add(new RichAstNode(RichAstNodeKind.Parameter, pName, trimmed, line, col, line, col + trimmed.Length, Array.Empty<RichAstNode>(), TypeAnnotation: typeAnnot));
            }
        }
        return list;
    }

    private static List<RichAstNode> ExtractRhsIdentifiersAndCalls(string expr, int line, int col)
    {
        var list = new List<RichAstNode>();
        var callMatches = Regex.Matches(expr, @"([a-zA-Z_][a-zA-Z0-9_\.]*)(\s*\((.*?)\))");
        foreach (Match m in callMatches)
        {
            list.Add(new RichAstNode(RichAstNodeKind.Call, m.Groups[1].Value, m.Value, line, col, line, col + m.Length, Array.Empty<RichAstNode>(), ExtraDetail: m.Groups[3].Value));
        }

        var idMatches = Regex.Matches(expr, @"\b([a-zA-Z_][a-zA-Z0-9_]*)\b");
        foreach (Match m in idMatches)
        {
            string name = m.Value;
            if (name is "def" or "class" or "return" or "if" or "else" or "for" or "while" or "import" or "from" or "as" or "True" or "False" or "None" or "and" or "or" or "not" or "in" or "is" or "str" or "int" or "float" or "bool" or "list" or "dict" or "Any")
                continue;

            list.Add(new RichAstNode(RichAstNodeKind.Identifier, name, name, line, col, line, col + name.Length, Array.Empty<RichAstNode>()));
        }

        return list;
    }
}
