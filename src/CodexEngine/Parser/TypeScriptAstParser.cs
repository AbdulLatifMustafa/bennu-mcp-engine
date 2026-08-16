using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodexEngine.Parser;

public static class TypeScriptAstParser
{
    public static RichAstNode Parse(string rawCode, string filePath = "")
    {
        if (string.IsNullOrWhiteSpace(rawCode))
            return new RichAstNode(RichAstNodeKind.Module, "program", "", 1, 0, 1, 0, Array.Empty<RichAstNode>());

        var lines = rawCode.Split('\n');
        var flatNodes = BuildFlatNodes(lines);
        var nested = NestByIndentation(flatNodes, 0, flatNodes.Count);
        return new RichAstNode(RichAstNodeKind.Module, "program", rawCode, 1, 0, lines.Length, lines[^1].Length, nested);
    }

    private record FlatNode(
        RichAstNodeKind Kind, string Name, string RawText, int StartLine, int StartColumn,
        int EndLine, int EndColumn, int Indent, string? TypeAnnotation, string? ExtraDetail,
        List<RichAstNode> InlineChildren);

    private static List<FlatNode> BuildFlatNodes(string[] lines)
    {
        var result = new List<FlatNode>();
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string trimmed = line.Trim();
            int lineNum = i + 1;
            int indent = line.Length - line.TrimStart().Length;

            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith("//") ||
                trimmed.StartsWith("/*") || trimmed.StartsWith("*") ||
                trimmed == "}" || trimmed == "};" || trimmed == "{")
                continue;

            // Interface
            var ifaceMatch = Regex.Match(trimmed, @"^(export\s+)?interface\s+([a-zA-Z_][a-zA-Z0-9_]*)");
            if (ifaceMatch.Success)
            {
                result.Add(new FlatNode(RichAstNodeKind.InterfaceDef, ifaceMatch.Groups[2].Value,
                    trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Type Alias
            var typeAliasMatch = Regex.Match(trimmed, @"^(export\s+)?type\s+([a-zA-Z_][a-zA-Z0-9_]*)\s*=\s*(.+)");
            if (typeAliasMatch.Success)
            {
                result.Add(new FlatNode(RichAstNodeKind.ClassDef, typeAliasMatch.Groups[2].Value,
                    trimmed, lineNum, indent, lineNum, line.Length, indent,
                    typeAliasMatch.Groups[3].Value.Trim(';'), null, new List<RichAstNode>()));
                continue;
            }

            // Class
            var classMatch = Regex.Match(trimmed, @"^(export\s+)?class\s+([a-zA-Z_][a-zA-Z0-9_]*)");
            if (classMatch.Success)
            {
                result.Add(new FlatNode(RichAstNodeKind.ClassDef, classMatch.Groups[2].Value,
                    trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Function Declaration
            var fnMatch = Regex.Match(trimmed, @"^(export\s+)?(async\s+)?function\s+([a-zA-Z_][a-zA-Z0-9_]*)\s*\((.*?)\)(\s*:\s*([^\{]+))?");
            if (fnMatch.Success)
            {
                bool isAsync = fnMatch.Groups[2].Success;
                string name = fnMatch.Groups[3].Value;
                string paramsStr = fnMatch.Groups[4].Value;
                string returnType = fnMatch.Groups[6].Success ? fnMatch.Groups[6].Value.Trim() : "any";
                var paramNodes = ParseParameters(paramsStr, lineNum, indent);
                result.Add(new FlatNode(
                    isAsync ? RichAstNodeKind.AsyncFunctionDef : RichAstNodeKind.FunctionDef,
                    name, trimmed, lineNum, indent, lineNum, line.Length, indent, returnType, null, paramNodes));
                continue;
            }

            // Arrow function: const fn = (params): type =>
            var arrowFnMatch = Regex.Match(trimmed, @"^(export\s+)?(const|let|var)\s+([a-zA-Z_][a-zA-Z0-9_]*)\s*=\s*(async\s+)?\((.*?)\)(\s*:\s*([a-zA-Z0-9_<>[\]|, ]+))?\s*=>");
            if (arrowFnMatch.Success)
            {
                string name = arrowFnMatch.Groups[3].Value;
                string paramsStr = arrowFnMatch.Groups[5].Value;
                bool isAsync = arrowFnMatch.Groups[4].Success;
                string returnType = arrowFnMatch.Groups[7].Success ? arrowFnMatch.Groups[7].Value.Trim() : "any";
                var paramNodes = ParseParameters(paramsStr, lineNum, indent);
                result.Add(new FlatNode(
                    isAsync ? RichAstNodeKind.AsyncFunctionDef : RichAstNodeKind.FunctionDef,
                    name, trimmed, lineNum, indent, lineNum, line.Length, indent, returnType, null, paramNodes));
                continue;
            }

            // Variable Declaration (const/let/var)
            var varMatch = Regex.Match(trimmed, @"^(export\s+)?(const|let|var)\s+([a-zA-Z_][a-zA-Z0-9_]*)(\s*:\s*([a-zA-Z0-9_\[\]|&<>, ]+))?\s*=\s*(.+)");
            if (varMatch.Success)
            {
                string varName = varMatch.Groups[3].Value;
                string? typeAnnot = varMatch.Groups[5].Success ? varMatch.Groups[5].Value.Trim() : null;
                string rhsExpr = varMatch.Groups[6].Value.Trim(';', ' ', '{');
                var rhsChildren = ExtractRhsIdentifiersAndCalls(rhsExpr, lineNum, indent);
                result.Add(new FlatNode(RichAstNodeKind.Assignment, varName, trimmed,
                    lineNum, indent, lineNum, line.Length, indent, typeAnnot, rhsExpr, rhsChildren));
                continue;
            }

            // Imports / Exports
            if (trimmed.StartsWith("import ") || (trimmed.StartsWith("export ") && !trimmed.StartsWith("export class") && !trimmed.StartsWith("export function")))
            {
                var kind = trimmed.StartsWith("import ") ? RichAstNodeKind.ImportStatement : RichAstNodeKind.ExportStatement;
                result.Add(new FlatNode(kind, trimmed, trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Control flow
            if (trimmed.StartsWith("if (") || trimmed.StartsWith("else if"))
            {
                result.Add(new FlatNode(RichAstNodeKind.IfStatement, "if", trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }
            if (trimmed.StartsWith("for (") || trimmed.StartsWith("while ("))
            {
                result.Add(new FlatNode(RichAstNodeKind.ForStatement, "loop", trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Return statement
            if (trimmed.StartsWith("return "))
            {
                string retExpr = trimmed["return ".Length..].Trim(';');
                var rhsChildren = ExtractRhsIdentifiersAndCalls(retExpr, lineNum, indent);
                result.Add(new FlatNode(RichAstNodeKind.ReturnStatement, "return", trimmed,
                    lineNum, indent, lineNum, line.Length, indent, null, retExpr, rhsChildren));
                continue;
            }

            // Standalone call: eval(rawVal); or someFunc(arg1, arg2)
            var callMatch = Regex.Match(trimmed, @"^([a-zA-Z_][a-zA-Z0-9_\.]*)\s*\((.*?)\)");
            if (callMatch.Success)
            {
                string callee = callMatch.Groups[1].Value;
                string args = callMatch.Groups[2].Value;
                var argNodes = ExtractRhsIdentifiersAndCalls(args, lineNum, indent);
                result.Add(new FlatNode(RichAstNodeKind.Call, callee, trimmed,
                    lineNum, indent, lineNum, line.Length, indent, null, args, argNodes));
                continue;
            }
        }

        return result;
    }

    private static List<RichAstNode> NestByIndentation(List<FlatNode> nodes, int start, int end)
    {
        var result = new List<RichAstNode>();
        int i = start;
        while (i < end)
        {
            var current = nodes[i];
            int childStart = i + 1;
            int childEnd = childStart;
            while (childEnd < end && nodes[childEnd].Indent > current.Indent)
                childEnd++;

            List<RichAstNode> children;
            if (current.Kind is RichAstNodeKind.FunctionDef or RichAstNodeKind.AsyncFunctionDef or
                RichAstNodeKind.ClassDef or RichAstNodeKind.InterfaceDef)
            {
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

            result.Add(new RichAstNode(current.Kind, current.Name, current.RawText,
                current.StartLine, current.StartColumn, current.EndLine, current.EndColumn,
                children, TypeAnnotation: current.TypeAnnotation, ExtraDetail: current.ExtraDetail));
            i = childEnd;
        }
        return result;
    }

    private static List<RichAstNode> ParseParameters(string paramsStr, int line, int col)
    {
        var list = new List<RichAstNode>();
        if (string.IsNullOrWhiteSpace(paramsStr)) return list;

        foreach (var p in paramsStr.Split(','))
        {
            string trimmed = p.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;

            var paramMatch = Regex.Match(trimmed, @"^([a-zA-Z_][a-zA-Z0-9_]*)(\s*:\s*([a-zA-Z0-9_\[\]|&<>, ]+))?");
            if (paramMatch.Success)
            {
                string pName = paramMatch.Groups[1].Value;
                string typeAnnot = paramMatch.Groups[3].Success ? paramMatch.Groups[3].Value.Trim() : "any";
                list.Add(new RichAstNode(RichAstNodeKind.Parameter, pName, trimmed, line, col, line, col + trimmed.Length, Array.Empty<RichAstNode>(), TypeAnnotation: typeAnnot));
            }
        }
        return list;
    }

    private static List<RichAstNode> ExtractRhsIdentifiersAndCalls(string expr, int line, int col)
    {
        var list = new List<RichAstNode>();
        var callMatches = Regex.Matches(expr, @"([a-zA-Z_][a-zA-Z0-9_\.]*)\s*\((.*?)\)");
        foreach (Match m in callMatches)
            list.Add(new RichAstNode(RichAstNodeKind.Call, m.Groups[1].Value, m.Value, line, col, line, col + m.Length, Array.Empty<RichAstNode>(), ExtraDetail: m.Groups[2].Value));

        var idMatches = Regex.Matches(expr, @"\b([a-zA-Z_][a-zA-Z0-9_]*)\b");
        foreach (Match m in idMatches)
        {
            string name = m.Value;
            if (name is "function" or "const" or "let" or "var" or "return" or "if" or "else" or
                "for" or "while" or "import" or "export" or "from" or "as" or "true" or "false" or
                "null" or "undefined" or "async" or "await" or "new" or "typeof" or "void" or
                "string" or "number" or "boolean" or "any" or "void" or "never" or "object")
                continue;
            list.Add(new RichAstNode(RichAstNodeKind.Identifier, name, name, line, col, line, col + name.Length, Array.Empty<RichAstNode>()));
        }
        return list;
    }
}
