using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

public record CfgBlock(
    int Id,
    string Label,
    int StartLine,
    int EndLine,
    List<string> Statements,
    List<int> Predecessors,
    List<int> Successors
);

public record CfgCallSite(
    int BlockId,
    string CalleeName,
    int Line,
    int Column
);

public record CfgGraph(
    List<CfgBlock> Blocks,
    List<CfgCallSite> CallSites,
    int EntryBlockId
);

public static class AstToCfg
{
    public static CfgGraph Build(TreeSitterNode root)
    {
        var blocks = new List<CfgBlock>();
        var callSites = new List<CfgCallSite>();
        int blockId = 0;
        var predecessors = new Stack<int>();

        var entry = new CfgBlock(blockId++, "entry", root.StartLine, root.EndLine, new(), new(), new());
        blocks.Add(entry);
        predecessors.Push(entry.Id);

        WalkCfg(root, blocks, callSites, ref blockId, predecessors, entry);

        return new CfgGraph(blocks, callSites, 0);
    }

    private static void WalkCfg(
        TreeSitterNode node,
        List<CfgBlock> blocks,
        List<CfgCallSite> callSites,
        ref int blockId,
        Stack<int> predecessors,
        CfgBlock current)
    {
        string type = node.Type;

        if (IsBranchType(type))
        {
            var branch = new CfgBlock(blockId++, "branch_" + type, node.StartLine, node.EndLine, new(), new(), new());
            branch.Predecessors.Add(current.Id);
            current.Successors.Add(branch.Id);
            blocks.Add(branch);
            predecessors.Push(branch.Id);
            foreach (var c in node.Children)
                WalkCfg(c, blocks, callSites, ref blockId, predecessors, branch);
            predecessors.Pop();
            return;
        }

        if (IsLoopType(type))
        {
            var loop = new CfgBlock(blockId++, "loop_" + type, node.StartLine, node.EndLine, new(), new(), new());
            loop.Predecessors.Add(current.Id);
            current.Successors.Add(loop.Id);
            loop.Successors.Add(loop.Id);
            blocks.Add(loop);
            predecessors.Push(loop.Id);
            foreach (var c in node.Children)
                WalkCfg(c, blocks, callSites, ref blockId, predecessors, loop);
            predecessors.Pop();
            return;
        }

        if (IsCallType(type))
        {
            string callee = ExtractCallee(node);
            if (!string.IsNullOrEmpty(callee))
            {
                callSites.Add(new CfgCallSite(current.Id, callee, node.StartLine, node.StartColumn));
            }
        }

        current.Statements.Add($"{type}:{node.Text?.Trim() ?? ""}");

        foreach (var child in node.Children)
        {
            WalkCfg(child, blocks, callSites, ref blockId, predecessors, current);
        }
    }

    private static readonly HashSet<string> ExactBranchTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "if_statement", "if_expression", "if_clause", "elif_clause", "else_if_clause", "elseif_statement", "else_clause",
        "switch_statement", "switch_expression", "switch_section", "case_statement", "case_clause",
        "match_expression", "match_arm", "match_statement",
        "conditional_expression", "ternary_expression",
        "IfStatement", "SwitchStatement", "SwitchExpression", "ConditionalExpression", "IfExpression"
    };

    private static readonly HashSet<string> ExactLoopTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "for_statement", "for_in_statement", "for_of_statement", "foreach_statement", "for_each_statement",
        "enhanced_for_statement", "for_range_statement", "while_statement", "while_expression",
        "do_statement", "do_while_statement", "loop_expression", "repeat_statement", "until_statement",
        "ForStatement", "ForEachStatement", "WhileStatement", "DoStatement", "LoopStatement"
    };

    private static readonly HashSet<string> ExactCallTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "call_expression", "call", "function_call", "method_invocation", "invocation_expression",
        "macro_invocation", "send_expression", "apply_expression", "Call", "InvocationExpression"
    };

    private static bool IsBranchType(string type)
    {
        return ExactBranchTypes.Contains(type) ||
               type.EndsWith("_if_statement", StringComparison.OrdinalIgnoreCase) ||
               type.EndsWith("_switch_statement", StringComparison.OrdinalIgnoreCase) ||
               type.Equals("Branch", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsLoopType(string type)
    {
        return ExactLoopTypes.Contains(type) ||
               type.EndsWith("_for_statement", StringComparison.OrdinalIgnoreCase) ||
               type.EndsWith("_while_statement", StringComparison.OrdinalIgnoreCase) ||
               type.Equals("Loop", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsCallType(string type)
    {
        return ExactCallTypes.Contains(type) ||
               type.EndsWith("_call", StringComparison.OrdinalIgnoreCase) ||
               type.EndsWith("_invocation", StringComparison.OrdinalIgnoreCase);
    }

    private static string ExtractCallee(TreeSitterNode node)
    {
        return ExtractCalleeRecursive(node, 0);
    }

    private static string ExtractCalleeRecursive(TreeSitterNode node, int depth)
    {
        if (depth > 5) return "";

        string ct = node.Type;
        string ctText = node.Text?.Trim() ?? "";
        if ((ct == "identifier" || ct == "property_identifier" || ct == "name" ||
             ct == "method_name" || ct == "function_name" || ct == "directly_identified" ||
             ct == "member_access") &&
            !string.IsNullOrEmpty(ctText) && ctText.Length < 80 && !ctText.Contains('"'))
            return ctText;

        foreach (var c in node.Children)
        {
            string result = ExtractCalleeRecursive(c, depth + 1);
            if (!string.IsNullOrEmpty(result))
                return result;
        }
        return "";
    }
}
