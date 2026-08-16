using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodexEngine.Parser;

public static class RustAstParser
{
    public static RichAstNode Parse(string rawCode, string filePath = "")
    {
        if (string.IsNullOrWhiteSpace(rawCode))
            return new RichAstNode(RichAstNodeKind.Module, "source_file", "", 1, 0, 1, 0, Array.Empty<RichAstNode>());

        var lines = rawCode.Split('\n');
        var flatNodes = BuildFlatNodes(lines);
        var nested = NestByIndentation(flatNodes, 0, flatNodes.Count);
        return new RichAstNode(RichAstNodeKind.Module, "source_file", rawCode, 1, 0, lines.Length, lines[^1].Length, nested);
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

            // Struct
            var structMatch = Regex.Match(trimmed, @"^(pub(\(.*?\))?\s+)?struct\s+([a-zA-Z_][a-zA-Z0-9_]*)");
            if (structMatch.Success)
            {
                result.Add(new FlatNode(RichAstNodeKind.StructDef, structMatch.Groups[3].Value, trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Enum
            var enumMatch = Regex.Match(trimmed, @"^(pub(\(.*?\))?\s+)?enum\s+([a-zA-Z_][a-zA-Z0-9_]*)");
            if (enumMatch.Success)
            {
                result.Add(new FlatNode(RichAstNodeKind.EnumDef, enumMatch.Groups[3].Value, trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Trait
            var traitMatch = Regex.Match(trimmed, @"^(pub(\(.*?\))?\s+)?trait\s+([a-zA-Z_][a-zA-Z0-9_]*)");
            if (traitMatch.Success)
            {
                result.Add(new FlatNode(RichAstNodeKind.TraitDef, traitMatch.Groups[3].Value, trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Function
            var fnMatch = Regex.Match(trimmed, @"^(pub(\(.*?\))?\s+)?(async\s+)?(unsafe\s+)?fn\s+([a-zA-Z_][a-zA-Z0-9_]*)(\s*<.*?>)?\s*\((.*?)\)(\s*->\s*([^{]+))?");
            if (fnMatch.Success)
            {
                bool isAsync = fnMatch.Groups[3].Success;
                string name = fnMatch.Groups[5].Value;
                string paramsStr = fnMatch.Groups[7].Value;
                string returnType = fnMatch.Groups[9].Success ? fnMatch.Groups[9].Value.Trim() : "()";
                var paramNodes = ParseParameters(paramsStr, lineNum, indent);
                result.Add(new FlatNode(isAsync ? RichAstNodeKind.AsyncFunctionDef : RichAstNodeKind.FunctionDef,
                    name, trimmed, lineNum, indent, lineNum, line.Length, indent, returnType, null, paramNodes));
                continue;
            }

            // Let binding
            var letMatch = Regex.Match(trimmed, @"^let\s+(mut\s+)?([a-zA-Z_][a-zA-Z0-9_]*)(\s*:\s*([a-zA-Z0-9_&<>:\*, ]+))?\s*=\s*(.+)");
            if (letMatch.Success)
            {
                string name = letMatch.Groups[2].Value;
                string? typeAnnot = letMatch.Groups[4].Success ? letMatch.Groups[4].Value.Trim() : null;
                string rhsExpr = letMatch.Groups[5].Value.Trim(';');
                var rhsChildren = ExtractRhsIdentifiersAndCalls(rhsExpr, lineNum, indent);
                result.Add(new FlatNode(RichAstNodeKind.Assignment, name, trimmed, lineNum, indent, lineNum, line.Length, indent, typeAnnot, rhsExpr, rhsChildren));
                continue;
            }

            // Use statement
            if (trimmed.StartsWith("use "))
            {
                result.Add(new FlatNode(RichAstNodeKind.ImportStatement, trimmed, trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Unsafe block
            if (trimmed.StartsWith("unsafe") && trimmed.Contains("{"))
            {
                result.Add(new FlatNode(RichAstNodeKind.UnsafeBlock, "unsafe", trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Control flow
            if (trimmed.StartsWith("if "))
            {
                result.Add(new FlatNode(RichAstNodeKind.IfStatement, "if", trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }
            if (trimmed.StartsWith("for ") || trimmed.StartsWith("while ") || trimmed.StartsWith("loop {"))
            {
                result.Add(new FlatNode(RichAstNodeKind.ForStatement, "loop", trimmed, lineNum, indent, lineNum, line.Length, indent, null, null, new List<RichAstNode>()));
                continue;
            }

            // Return statement
            if (trimmed.StartsWith("return "))
            {
                string retExpr = trimmed["return ".Length..].Trim(';');
                var rhsChildren = ExtractRhsIdentifiersAndCalls(retExpr, lineNum, indent);
                result.Add(new FlatNode(RichAstNodeKind.ReturnStatement, "return", trimmed, lineNum, indent, lineNum, line.Length, indent, null, retExpr, rhsChildren));
                continue;
            }

            // Standalone call: some_fn(args)
            var callMatch = Regex.Match(trimmed, @"^([a-zA-Z_][a-zA-Z0-9_:]*)\s*\((.*?)\)");
            if (callMatch.Success)
            {
                string callee = callMatch.Groups[1].Value;
                string args = callMatch.Groups[2].Value;
                var argNodes = ExtractRhsIdentifiersAndCalls(args, lineNum, indent);
                result.Add(new FlatNode(RichAstNodeKind.Call, callee, trimmed, lineNum, indent, lineNum, line.Length, indent, null, args, argNodes));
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
                RichAstNodeKind.StructDef or RichAstNodeKind.TraitDef or RichAstNodeKind.EnumDef)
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
            if (string.IsNullOrEmpty(trimmed) || trimmed is "&self" or "&mut self" or "self") continue;

            var paramMatch = Regex.Match(trimmed, @"^([a-zA-Z_][a-zA-Z0-9_]*)(\s*:\s*([a-zA-Z0-9_&<>:\*, ]+))?");
            if (paramMatch.Success)
            {
                string pName = paramMatch.Groups[1].Value;
                string typeAnnot = paramMatch.Groups[3].Success ? paramMatch.Groups[3].Value.Trim() : "Self";
                list.Add(new RichAstNode(RichAstNodeKind.Parameter, pName, trimmed, line, col, line, col + trimmed.Length, Array.Empty<RichAstNode>(), TypeAnnotation: typeAnnot));
            }
        }
        return list;
    }

    private static List<RichAstNode> ExtractRhsIdentifiersAndCalls(string expr, int line, int col)
    {
        var list = new List<RichAstNode>();
        var callMatches = Regex.Matches(expr, @"([a-zA-Z_][a-zA-Z0-9_:]*)\s*\((.*?)\)");
        foreach (Match m in callMatches)
            list.Add(new RichAstNode(RichAstNodeKind.Call, m.Groups[1].Value, m.Value, line, col, line, col + m.Length, Array.Empty<RichAstNode>(), ExtraDetail: m.Groups[2].Value));

        var idMatches = Regex.Matches(expr, @"\b([a-zA-Z_][a-zA-Z0-9_]*)\b");
        foreach (Match m in idMatches)
        {
            string name = m.Value;
            if (name is "fn" or "let" or "mut" or "struct" or "enum" or "trait" or "impl" or "pub"
                or "use" or "unsafe" or "match" or "if" or "else" or "return" or "async" or "await"
                or "true" or "false" or "self" or "Self" or "String" or "str" or "i32" or "i64"
                or "u32" or "u64" or "f64" or "bool" or "usize")
                continue;
            list.Add(new RichAstNode(RichAstNodeKind.Identifier, name, name, line, col, line, col + name.Length, Array.Empty<RichAstNode>()));
        }
        return list;
    }
}
